using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 不绝（Unceasing）：Amount 回合内，活力和韵律不会被消耗。
///
/// 它自己**不做任何拦截**，只是一个"在场标记"——消耗点各自来查它，
/// 判据统一收在 <see cref="ProtectsConsumption"/>。目前**四处**：
///  1. <see cref="CadencePower.AfterCardPlayed"/>（韵律，我们自己的 power）：查到了就跳过整叠扣除；
///  2. <c>VigorPower.AfterAttack</c>（活力，**本体的** power）：我们改不动它的源码，
///     由 <see cref="Patches.VigorNoConsumeWhileUnceasingPatch"/> 挂 Harmony 前缀拦下；
///  3. <see cref="Cards.Unison.OnPlay"/>（同频）：**手写** <c>PowerCmd.Remove</c> 扣活力，
///     不经过第 2 条那个钩子，得自己查；
///  4. <see cref="Cards.Harmonics.OnPlay"/>（共振）：同上，手写扣韵律，同样要自己查。
///
/// ⚠️ 3、4 是"绕过引擎钩子的手写消耗"，最容易漏——2026-09-24 玩家报的
/// "打出不绝后同频仍然消耗活力"就是漏了第 3 条。**新增任何活力/韵律消耗点，
/// 先来这里查一次 <see cref="ProtectsConsumption"/>。**
///
/// 层数 = 剩余回合数（施加时 3），每次**自己回合结束**减 1；减到 0 时引擎会移除这个 power
/// （PowerCmd.ModifyAmount 到 0 即消失），于是保护自然到期。
/// 也就是说"3 回合内"= 打出它的那一回合 + 之后两回合。
///
/// 到期时**不会**清掉已有的活力和韵律——它们留在身上，只是重新开始被消耗。
/// </summary>
public sealed class UnceasingPower : BardPower
{
    /// <summary>
    /// 该生物身上是否挂着「不绝」——活力 / 韵律"不被消耗"的**唯一判据**，四个消耗点全走这里。
    ///
    /// 收成一个方法是为了让"漏查"这件事有个显眼的落点：漏掉一处的表现很隐蔽，
    /// 牌照打、数值照给，只是活力 / 韵律悄悄少了一叠，光看卡面根本看不出来。
    /// </summary>
    public static bool ProtectsConsumption(Creature? creature)
        => creature?.GetPower<UnceasingPower>() is not null;

    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：层数即剩余回合数，重复施加会延长持续时间。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        //只在自己的回合结束时倒数（多人时对手回合不该扣）。
        if (side != CombatSide.Player) return;

        await PowerCmd.ModifyAmount(choiceContext, this, -1m, null, null);
    }
}
