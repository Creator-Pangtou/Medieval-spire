using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Patches;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 润滑（Lubricate）：效果与原版滑溜（SlipperyPower）几乎一致，
/// 唯一区别：每次受到攻击时至多损失 **3** 点生命（滑溜为 1 点），随后消耗 1 层。
/// </summary>
public sealed class LubricatePower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => true;

    /// <summary>受到的生命损失改为固定 3 点（伤害 &lt; 3 时同样按 3 计——与滑溜固定 1 的语义一致）。</summary>
    public override decimal ModifyHpLostAfterOsty(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner)
        {
            return amount;
        }
        return ApplyToHpLoss(amount);
    }

    /// <summary>
    /// 「HP 损失固定 3 点」的唯一计算点。0.111–0.114 走上面的覆写；0.115+ 钩子签名变化导致覆写失配，
    /// 由 <see cref="StS2Mod.StS2ModCode.Patches.HpLossAfterOstyCompatPatch"/> 调同一方法。
    /// </summary>
    internal decimal ApplyToHpLoss(decimal amount) => amount < 1m ? amount : 3m;

    /// <summary>受到未格挡伤害后消耗 1 层（同滑溜）。</summary>
    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target == Owner && result.UnblockedDamage >= 1)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }

    /// <summary>
    /// 多人缩放：层数 × 玩家数（同滑溜）。这条开关的**本意**是"敌人给自己挂这类状态时按人数放大"
    /// （原版滑溜就是 Inklet 这类怪 `AfterAddedToRoom` 自己挂的）—— 所以照抄保留。
    /// ⚠️ 但本模组的卡（抹油针）**一律按卡面值给**：施加期间由 <see cref="PowerMultiplayerScaling"/> 挂起，
    /// 这里必须**自己问一句**（补丁挂在 `PowerModel` 基类上，虚调用进到本覆写体就不会经过它）。
    /// </summary>
    public override decimal GetScaledAmountForMultiplayer(ICombatState combatState, Creature? applier, decimal amount, Creature target, CardModel? cardSource)
    {
        if (PowerMultiplayerScaling.IsSuppressed(this)) return amount;
        return amount * (decimal)combatState.Players.Count;
    }
}
