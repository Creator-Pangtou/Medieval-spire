using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;

using MedievalSpire.CardEffects;

namespace StS2Mod.StS2ModCode.Utils;

/// <summary>
/// 「把一个生物身上的减益搬到另一个生物身上」的唯一实现 —— 瘟疫医生的两张卡共用它，方向相反：
///  · **转嫁**（ShiftBlame）：自身 → 敌人；
///  · **承担**（BearTheBurden，多人专属）：另一名玩家 → 自身。
///
/// 抽成公共助手是因为那份"不可转嫁"名单与循环细节（临时型减益的防重复施加、从源头移除）
/// 只应该有一处实现 —— 两份副本迟早会走散。
///
/// ## ⚠️ 两棵树的临时减益处理**不一样**（`#if BETA`）
///  · **0.107.1（stable）**：`ITemporaryPower` 有 `IgnoreNextInstance()` ——
///    克隆体调一下它，就不会重复施加"镜像出来的内层力量"，而内层力量作为**独立一项**照常转移；
///  · **0.111（beta）**：那个接口方法**没了** → 改照原版 `Misery` 的做法：把 wrapper 的层数
///    **并进它内层力量那一项**（`-N + N = 0` → 内层不再单独转移），wrapper 克隆落到目标身上时
///    会自己重新镜像出等量惩罚。
/// 两条路的净效果一致（临时减益连同它镜像的负力敏一起过去），只是记账方式不同。
/// </summary>
public static class DebuffTransfer
{
    /// <summary>
    /// **不可转嫁**的减益名单：这类"减益"要么是玩家专属机制（搬到敌人身上只会留下一个
    /// 永不生效的图标），要么层数根本不是状态语义（机制型：层数是 HP 阈值参数）。
    /// 命中的一律**不转移也不清除**，留在原主身上。
    ///
    /// 名单逐条理由（前身是转嫁里的注释，原样搬过来）：
    ///  · <see cref="HexPower"/>（女巫「诅咒」）、<see cref="TangledPower"/>（缠绕）、
    ///    <see cref="DampenPower"/>（压制）：机制只在玩家抽牌/出牌流程里成立，转到敌人身上永不生效；
    ///  · <see cref="RingingPower"/>（铁环，折磨卡片）、<see cref="ConfusedPower"/>（混乱）、
    ///    <see cref="SmoggyPower"/>（烟霾）：同上，机制只在玩家的牌上成立；
    ///  · <see cref="SurroundedPower"/>（转身）、<see cref="ChainsOfBindingPower"/>（束缚）、
    ///    <see cref="TenderPower"/>（触痛）：层数是机制参数（阈值 / 卡牌数），不是状态层数。
    ///
    /// 注：玩家自己的卡/诅咒带来的负面（无法抽牌 NoDraw / 无法获得能量 NoEnergyGain /
    /// 心智腐坏 MindRot / 怠惰 Sloth / 凋零 WasteAway）**不在名单内** —— 把自伤甩给敌人
    /// 正是转嫁的正当用途；反过来（承担）也同理，接住队友的自伤是该卡的正义。
    /// 注意：**净化类效果（净除 Purify / 净水 / 口罩）不受此清单影响**，仍可正常清除它。
    ///
    /// 2026-12-02 追加：**孤注一掷（TheGambitPower）**——本体愚者的「孤注一掷」power
    /// 转给敌人会**秒杀对方**（实测：转嫁把这张 power 甩出去即可直接杀敌），
    /// 属于数值作弊而非正当用途，排除（不转移也不清除，留在自身）。
    /// </summary>
    private static readonly HashSet<Type> NonTransferableDebuffs =
    [
        typeof(HexPower), typeof(TangledPower), typeof(DampenPower), typeof(RingingPower),
        typeof(ConfusedPower), typeof(SmoggyPower),
        typeof(SurroundedPower), typeof(ChainsOfBindingPower), typeof(TenderPower),
        typeof(TheGambitPower)
    ];

    /// <summary>
    /// 把 <paramref name="from"/> 身上的**所有可转嫁减益**搬到 <paramref name="to"/> 身上
    /// （含临时型与负数力量/敏捷：判据走 <c>IsDebuff()</c> 的"当前层数"口径）。
    ///
    /// 先按"原对象 / 克隆 / 层数"排一份计划表：原实例不能直接复用（它还挂在原主身上），
    /// 所以落点永远用克隆；临时减益的防重复施加在计划阶段解决（见类注释的两条分支）。
    /// </summary>
    public static async Task TransferAllAsync(
        PlayerChoiceContext choiceContext, Creature from, Creature to, CardModel? cardSource)
    {
        List<(PowerModel Original, PowerModel Clone, int Amount)> plan =
            from.Powers.Where(p => p.IsDebuff())
                .Select(p => (Original: p, Clone: (PowerModel)p.ClonePreservingMutability(), Amount: p.Amount))
                .ToList();

#if BETA
        //0.111：ITemporaryPower 没有 IgnoreNextInstance → 把 wrapper 的层数并进它内层力量那一项
        //（-N + N = 0 → 内层不再单独转移）；wrapper 克隆落到目标身上时会重新镜像出等量惩罚。
        for (int i = 0; i < plan.Count; i++)
        {
            if (plan[i].Clone is not ITemporaryPower temporary) continue;

            int index = plan.FindIndex(e => e.Original.Id == temporary.InternallyAppliedPower.Id);
            if (index < 0) continue;

            plan[index] = (plan[index].Original, plan[index].Clone, plan[index].Amount + plan[i].Amount);
        }
#else
        //0.107.1：克隆体走 IgnoreNextInstance（不重复施加内层），
        //内层力量本来就作为同一批减益里的另一项单独转移。
        foreach ((PowerModel _, PowerModel clone, int _) in plan)
        {
            if (clone is ITemporaryPower temporary) temporary.IgnoreNextInstance();
        }
#endif

        if (cardSource is StS2Mod.StS2ModCode.Cards.ShiftBlame)
        {
            int moved = plan.Count(e => e.Amount != 0 && !NonTransferableDebuffs.Contains(e.Original.GetType()));
            if (moved > 0) await CombatFlourish.Cast(Motif.Transfer, from, to, moved);
        }

        foreach ((PowerModel original, PowerModel clone, int amount) in plan)
        {
            //不可转嫁的（玩家专属 → 目标身上 NRE；机制型 → 剥掉机制）→ 不转移也不清除。
            if (NonTransferableDebuffs.Contains(original.GetType()))
            {
                continue;
            }

            //并完账后归零的内层力量：由 wrapper 克隆自行镜像，跳过以免重复施加（beta 那条路用）。
            if (amount == 0) continue;

            //优先叠到目标已有的同型 power，否则把克隆挂上去。
            PowerModel? existing = PowerCmd.FindExistingInstanceForStacking(clone, to, clone.Applier);
            if (existing != null)
            {
                await PowerCmd.ModifyAmount(choiceContext, existing, amount, clone.Applier, cardSource);
            }
            else
            {
                await PowerCmd.Apply(choiceContext, clone, to, amount, clone.Applier, cardSource);
            }

            //从原主身上移除该减益。
            await PowerCmd.Remove(original);
        }
    }
}
