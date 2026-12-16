using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 荒疫来袭的载体：**本回合内，每当其他玩家造成攻击伤害，就给予被打的那个敌人
/// 等同于本 power 层数的[疫病]**（层数 = 每次触发给几层，基础 4 / 升级 6）。
///
/// ## 触发体的判据照抄本体 `EnvenomPower`
/// 本体那张是"每当**你**造成攻击伤害 → 给目标上中毒"：
/// <code>
/// if (dealer == Owner &amp;&amp; props.IsPoweredAttack() &amp;&amp; result.UnblockedDamage &gt; 0)
///     PowerCmd.Apply&lt;PoisonPower&gt;(choiceContext, target, Amount, Owner, null);
/// </code>
/// 本卡只把它翻成**多人**版：`dealer` 必须是**别的玩家**（`IsPlayer` 且不是自己）。
/// 另加一道"目标必须在敌方"的闸 —— 队友的**自伤**（`dealer == target`）也是"别的玩家的攻击伤害"，
/// 不加这道闸会把疫病喂到队友身上。
///
/// ## "本回合"= 玩家侧回合结束为止（不是自己回合结束）
/// 多人里"其他玩家出手"都发生在**同一个玩家侧回合**内、且在自己之后 —— 所以窗口必须挂到
/// **玩家侧回合的结束**（`side == CombatSide.Player` + `participants.Contains(Owner)`），
/// 挂成"自己回合末"的话这张牌永远等不到任何人出手。这条判据的写法与盗贼「隐匿」同源。
///
/// ⚠️ 图标按 entry 推导：`images/powers/blightfall_power.png`（缺失时静默回退占位图）。
/// </summary>
public sealed class BlightfallPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：层数 = 每次触发给几层疫病（重复打出本卡会叠加）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「疫病」→ 挂 power hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        //只认"其他玩家"造成的攻击伤害（本体 EnvenomPower 的判据，dealer 换成"别人"）。
        if (dealer is not { IsPlayer: true } || dealer == Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (result.UnblockedDamage <= 0) return;

        //目标必须在敌方：队友自伤（dealer == target）不该把疫病喂到自己人身上。
        if (target.Side == Owner.Side) return;

        await PowerCmd.Apply<PlaguePower>(choiceContext, target, Amount, Owner, null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        //玩家侧回合结束 = 本轮"其他玩家"都打完了 → 窗口关闭（见类注释：不能挂在自己回合末）。
        if (side != CombatSide.Player) return;
        if (!participants.Contains(Owner)) return;

        await PowerCmd.Remove(this);
    }
}
