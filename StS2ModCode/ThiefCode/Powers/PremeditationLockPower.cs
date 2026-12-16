using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「精心谋划」的载体：**本回合内，预谋值不会发生变化**（既加不上也清不掉）。
///
/// ## 为什么它必须存在（这张牌的设计价值）
/// 预谋的核心节奏是"攒 → 打一发 → 清空"。锁住它一回合，就变成"这一回合里我的攻击**每一下**都带着满额倍率"，
/// 代价是这一回合**也产不出预谋**（寻找线索/谋划/藏匿那些加值全被吃掉）。
/// 于是一次"爆回合"的赌注：要么把攒好的预谋变成多段高倍率输出，要么白锁一回合。
///
/// ## 它是怎么锁的（两个闸，缺一不可）
///  · **增加**：<see cref="Utils.Premeditation.GainAsync"/> 开头判 <see cref="IsActive"/>；
///  · **清空**：<see cref="PremeditationPower.AfterCardPlayed"/>（打出攻击牌的整叠清空）同样早退。
/// 两处都调同一个 `IsActive`，口径只有一份 —— 将来加第三条改动预谋的来源时，记得也挂上这道闸。
/// ⚠️ **不锁上限**：设计稿写的是"预谋**值**"，上限（`Premeditation.Max`）与"已揭示"标记都不受影响。
///
/// ## 生命周期：照 DisguisePower（"本回合内"的标准写法）
/// `AfterSideTurnEnd` 里判 `participants.Contains(Owner)` 后自灭 —— 该钩子对双方回合都会广播，
/// 不判就会在敌人回合结束时就提前解锁。`PowerCmd.Remove` 不走 `ModifyAmount`、不需要先清零。
///
/// ## 为什么是**可见**的（不隐藏）
/// 「精心谋划」本身带**消耗**，打完就从手牌消失了 —— 如果这个 power 再是隐藏的，
/// 玩家就再也看不到"本回合预谋被冻结"的任何痕迹，只会觉得"我打的牌怎么不产预谋了"。
/// 对照：<see cref="PremeditationPower"/> 能隐藏是因为头顶那条分段槽取代了它，这里没有替代品。
/// </summary>
public sealed class PremeditationLockPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>纯标记，不叠层（打第二张没有额外意义）。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>描述里提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    /// <summary>
    /// 该生物头上的预谋值此刻是否被冻结 —— **加值与清空两处共用的唯一判据**。
    /// 取 `Creature` 而不是 `Player`：加值那侧手里是 Player，清空那侧手里是 power 的 Owner（Creature），
    /// 两个调用点都拿得到 creature，写成 Creature 只有一处转换。
    /// </summary>
    public static bool IsActive(Creature? creature)
        => creature is not null && creature.GetPower<PremeditationLockPower>() is not null;

    /// <summary>自己的回合结束时解锁（这个钩子对双方回合都会广播，必须判 participants）。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        await PowerCmd.Remove(this);
    }
}
