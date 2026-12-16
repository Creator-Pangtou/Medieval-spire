using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Cards;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「本回合获得 N 点技巧」的载体（<see cref="FinesseStrike"/> 用）——
/// **照抄本体「临时属性」那一套的形制**：战士「预备打击」/ 猎手「预判」/ 故障机器人「集中打击」
/// 给的都是「临时力量 / 敏捷 / 集中」，实现上都是 <c>TemporaryStrengthPower</c> 这一类**可见的** power
/// （用户 2026-10-08 指定参照这三张）。
///
/// ## 它是"两层"结构（这是本体定的规矩，照做即可）
///  · **真属性**照常加在 <see cref="FinessePower"/> 上（`silent: true`，不重复播特效）——
///    所以卡面预览、伤害/格挡结算读到的都是真数值，不会出现"预览不算、打完才算"；
///  · 本 power 只是一张**借条**：自己的层数 = 这笔临时点数，图标让玩家看见"这份是要还的"，
///    回合结束时把自己和那笔点数一起撤掉。
///
/// ## 图标标题 = **来源牌的名字**（本体原话：`Title => OriginModel` 的标题）
/// 所以 buff 栏上显示的是「技巧打击」而不是「技巧」——本体的临时力量也是这样显示来源牌的。
/// ⚠️ 正因为标题被覆写，`powers.json` 里的 `.title` 只是**兜底**（来源解析不出来时才用），
/// **本体那份干脆没写 `.title` 这个键**。我们保留一份，免得解析异常时卡面印出裸键名。
///
/// ## 三个时点（与本体 `TemporaryStrengthPower` 一字不差）
///  1. `BeforeApplied`：**只在首次施加时**被调用（`PowerCmd.Apply` 里那一处；叠加走 `ModifyAmount`、
///     不会再调它）→ 这时把 amount 加到真属性上；
///  2. `AfterPowerAmountChanged`：层数变化时补差量。⚠️ 首次施加那一发也会触发本钩子
///     （amount == 当时的层数），本体用 `amount == Amount` 把它挑掉，免得加两遍 —— 这条判据不能省；
///  3. `AfterSideTurnEnd` + `participants.Contains(Owner)`：自己的回合结束时 `Flash()` + 自灭 +
///     把真属性扣回同样多。用 `participants` 而不是"敌方回合"：这张牌是"**本回合**"的语义。
///
/// ## 与本体一致的接口实现
/// 实现 `ITemporaryPower`（`OriginModel` / `InternallyAppliedPower` / `IgnoreNextInstance`）——
/// 本工程别的牌会按这个接口把临时效果**排除在统计之外**（瘟疫的「趁人之危」「落井下石」数减益种类时
/// `p is not ITemporaryPower`；「转嫁」复制减益时会调 `IgnoreNextInstance` 防止真属性被重复施加），
/// 不实现它就会在这些地方被当成普通 buff 误算。
/// </summary>
public abstract class TemporaryFinessePowerBase : ThiefPower, ITemporaryPower
{
    /// <summary>"下一次施加不真的生效"——照抄本体，供复制类效果（如「转嫁」）使用。</summary>
    private bool _shouldIgnoreNextInstance;

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 这笔临时技巧的点数（可见，玩家要盯着它）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>来源**牌**（本体的规矩：图标标题取它，悬停也挂它）。子类各自声明一张牌。</summary>
    protected abstract CardModel OriginCard { get; }

    /// <summary>来源（本体的规矩：图标标题取它）。</summary>
    public AbstractModel OriginModel => OriginCard;

    /// <summary>真正加在身上的那个 power（本体的规矩：这条也要报出来）。</summary>
    public PowerModel InternallyAppliedPower => ModelDb.Power<FinessePower>();

    /// <summary>
    /// 图标标题 = 来源牌的名字（照本体 `TemporaryStrengthPower`）→ buff 栏显示「技巧打击」。
    /// 来源不是牌/药水/遗物时退回本 power 自己的词条（本体的写法是直接抛异常，我们保守一点）。
    /// </summary>
    public override LocString Title
        => OriginModel is CardModel card ? card.TitleLocString : base.Title;

    /// <summary>悬停：来源牌 + 真属性（技巧）两条，照本体。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard(OriginCard),
        HoverTipFactory.FromPower<FinessePower>()
    ];

    /// <summary>照抄本体：把"下一次施加不生效"的开关打开（复制类效果用）。</summary>
    public void IgnoreNextInstance() => _shouldIgnoreNextInstance = true;

    /// <summary>首次施加：把这一笔临时点数加到真属性上（叠加不会再走这里，见类注释）。</summary>
    public override async Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        //⚠️ 这里拿不到 choiceContext（本钩子没有这个参数），照本体造一个 ThrowingPlayerChoiceContext。
        await PowerCmd.Apply<FinessePower>(
            new ThrowingPlayerChoiceContext(), target, amount, applier, cardSource, silent: true);
    }

    /// <summary>层数变化（叠加/被别的效果改动）→ 把差量同步到真属性上。</summary>
    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power != this) return;                 // 整场广播，只看自己

        //⚠️ **首次施加那一发也会走到这里**（那时 amount == 最终层数），而它已经在 BeforeApplied 里加过了
        //   —— 这条判据就是用来挑掉它的，省了会加两遍（本体原样照抄）。
        if (amount == Amount) return;

        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<FinessePower>(choiceContext, Owner, amount, applier, cardSource, silent: true);
    }

    /// <summary>自己的回合结束：闪一下、自灭、把真属性扣回同样多（"本回合"的语义）。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        Flash();

        decimal owed = Amount;
        await PowerCmd.Remove(this);

        if (owed <= 0m) return;
        await PowerCmd.Apply<FinessePower>(choiceContext, Owner, -owed, Owner, null);
    }
}

/// <summary>
/// 「技巧打击」给的临时技巧：来源牌 = <see cref=FinesseStrike/>（图标标题栏显示「技巧打击」）。
/// 逻辑全在 <see cref=TemporaryFinessePowerBase/>，这里只声明来源 —— 拆出来是因为**来源牌会显示在
/// buff 栏标题上**，而「同谋」给的是另一张牌（见 <see cref="ConspiracyFinessePower"/>）。
/// </summary>
public sealed class TemporaryFinessePower : TemporaryFinessePowerBase
{
    protected override CardModel OriginCard => ModelDb.Card<FinesseStrike>();
}

/// <summary>
/// 「同谋」给**另一名玩家**的临时技巧：来源牌 = <see cref="Conspiracy"/>（他的 buff 栏显示「同谋」）。
///
/// ⓘ 图标**复用** `temporary_finesse_power.png`：这个图标表达的是"临时技巧"这件事本身
///   （来源是谁由标题区分），与本体「临时力量」一族同一套用法。
/// </summary>
public sealed class ConspiracyFinessePower : TemporaryFinessePowerBase
{
    protected override CardModel OriginCard => ModelDb.Card<Conspiracy>();

    //图标复用临时技巧那枚（entry 按类名推导会去找 conspiracy_finesse_power.png，那张不存在）。
    public override string CustomPackedIconPath => "temporary_finesse_power.png".PowerImagePath();
    public override string CustomBigIconPath => "temporary_finesse_power.png".BigPowerImagePath();
}
