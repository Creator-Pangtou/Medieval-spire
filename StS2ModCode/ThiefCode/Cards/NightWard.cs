using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 黑夜护佑（Night Ward）—— 罕见能力：1 费，**回合结束时，每拥有 1 点预谋值，获得 2 点格挡**。
/// 升级后打出时额外获得 **2 点预谋**（设计稿的 `（预谋2）` —— 按工程的括号口径，括号里是升级才有的）。
///
/// ## 它是"把预谋带进防守端"的牌
/// 盗贼的核心节奏是"攒 → 打一发 → 清空"，而这张牌把攒下来的预谋**按点数**换成格挡：
/// 一回合憋 4 点不打，回合结束就有 8 点格挡留给敌方回合。与「黑色斗篷」（预谋变化时给固定格挡）
/// 正好互补 —— 一个按次数、一个按点数，两张一起就是"预谋既是伤害也是护甲"。
///
/// 规则全在 <see cref="NightWardPower"/>（层数 = 每点预谋给多少格挡，卡把设计稿那个 2 传进去）。
/// 升级给的那 2 点预谋让它自己就能喂自己一点（打出的当回合先把预谋垫起来）。
/// </summary>
public sealed class NightWard : ThiefCard
{
    /// <summary>升级后打出时额外获得的预谋值（设计稿的 `（预谋2）`）。基础版没有这一句。</summary>
    private const int UpgradedPremeditation = 2;

    /// <summary>每 1 点预谋值给多少格挡：固定 2（设计稿里"2"没有括号 → 不随升级变化）。</summary>
    private const decimal BlockPerPoint = 2m;

    /// <summary>
    /// **本牌不"获得格挡"**：格挡是它挂上的 power 在回合结束时发的（`cardSource = null`）。
    /// BaseLib 的 `CustomCardModel` 会把"带 BlockVar 的卡"自动判成 `GainsBlock = true`，
    /// 而这里的 BlockVar 只是**每点预谋换多少格挡的倍率**。不覆写成 false 的话：
    ///  · 菲涅耳透镜会把「灵巧」附到它身上、卡面数字变大，但 power 发的格挡根本不经过附魔 ✗
    ///    （2026-10-22 玩家报"卡面变了、实际打出不变"）；
    ///  · 多重抵御的"可以格挡的牌获得熟练"也会误把它算进去。
    /// </summary>
    public override bool GainsBlock => false;

    public NightWard()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //格挡来自 power 而不是卡本身 → Unpowered（同「黑色斗篷」）。
        new BlockVar(BlockPerPoint, ValueProp.Unpowered)
    ];

    /// <summary>卡面提到「预谋」→ 挂关键词 hover；也提到本牌挂上的那个 power → 两条都手挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PremeditationTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //层数 = 每点预谋给多少格挡（打两张就各算一份）。
        await PowerCmd.Apply<NightWardPower>(choiceContext, Owner.Creature, DynamicVars.Block.BaseValue, Owner.Creature, this);

        //升级收益：打出时白得 2 点预谋（基础版没有这一句）。
        //⚠️ 升级做的事全在这个 `IsUpgraded` 分支里（同「烟雾弹」「看破」），**没有** OnUpgrade 可改的数值变量。
        if (IsUpgraded)
        {
            await Premeditation.GainAsync(choiceContext, Owner, UpgradedPremeditation);
        }
    }
}
