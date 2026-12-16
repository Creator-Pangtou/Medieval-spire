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
using StS2Mod.ScholarCode.Cards;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「本回合获得 N 点智慧」的借条（知识打击 / 魔法石 用）。
///
/// 形制照抄本体 <c>TemporaryStrengthPower</c> 与本工程的 <c>TemporaryTenacityPower</c>：
///   · 真数值加在 <see cref="WisdomPower"/> 上（`silent: true`），法术牌预览/结算读真数值；
///   · 本 power 只是可见的借条，**下回合开始时**自灭并把真智慧扣回
///     （照圣骑士 `OneTurnTenacityPower` 的口径：用 `BeforeSideTurnStart` 而不是
///     `AfterSideTurnEnd`——借条撑过敌方回合，在下次自己回合开始前才撤退）；
///   · 实现 <see cref="ITemporaryPower"/>，让别的牌把临时效果排除在统计之外。
/// </summary>
public class TemporaryWisdomPower : ScholarPower, ITemporaryPower
{
    private bool _shouldIgnoreNextInstance;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>来源牌（buff 栏标题取它）。</summary>
    public virtual AbstractModel OriginModel => ModelDb.Card<KnowledgeStrike>();

    /// <summary>真正加在身上的常驻 power。</summary>
    public PowerModel InternallyAppliedPower => ModelDb.Power<WisdomPower>();

    public override LocString Title
        => OriginModel is CardModel card ? card.TitleLocString : base.Title;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WisdomPower>()
    ];

    public void IgnoreNextInstance() => _shouldIgnoreNextInstance = true;

    public override async Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<WisdomPower>(
            new ThrowingPlayerChoiceContext(), target, amount, applier, cardSource, silent: true);
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power != this) return;
        // 首次施加那一发也会走到这里（amount == 最终层数），已在 BeforeApplied 加过。
        if (amount == Amount) return;

        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<WisdomPower>(choiceContext, Owner, amount, applier, cardSource, silent: true);
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;

        Flash();
        decimal owed = Amount;
        await PowerCmd.Remove(this);

        if (owed <= 0m) return;
        await PowerCmd.Apply<WisdomPower>(choiceContext, Owner, -owed, Owner, null);
    }
}
