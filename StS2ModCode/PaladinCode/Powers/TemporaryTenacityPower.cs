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
using StS2Mod.PaladinCode.Cards;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 「本回合获得 N 点韧性」的借条（「坚定打击」用）。
///
/// 形制照抄本体 <c>TemporaryStrengthPower</c> / 本工程的
/// <c>TemporaryFinessePower</c>：
///   · 真数值加在 <see cref="TenacityPower"/> 上（`silent: true`），预览/结算都读真数值；
///   · 本 power 只是可见的借条，回合结束（自己的 side）时自灭并把真数值扣回；
///   · 实现 <see cref="ITemporaryPower"/>，让别的牌把临时效果排除在统计之外。
///
/// 三个时点：BeforeApplied（首次）、AfterPowerAmountChanged（补差，跳过 amount==Amount）、
/// AfterSideTurnEnd（撤退）。
/// </summary>
public class TemporaryTenacityPower : PaladinPower, ITemporaryPower
{
    private bool _shouldIgnoreNextInstance;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>来源牌（本体的规矩：图标标题取来源牌）。</summary>
    public virtual AbstractModel OriginModel => ModelDb.Card<SteadfastStrike>();

    /// <summary>真正加在身上的常驻 power。</summary>
    public PowerModel InternallyAppliedPower => ModelDb.Power<TenacityPower>();

    /// <summary>buff 栏显示来源牌名（「坚定打击」）。</summary>
    public override LocString Title
        => OriginModel is CardModel card ? card.TitleLocString : base.Title;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SteadfastStrike>(),
        HoverTipFactory.FromPower<TenacityPower>()
    ];

    public void IgnoreNextInstance() => _shouldIgnoreNextInstance = true;

    public override async Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<TenacityPower>(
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

        await PowerCmd.Apply<TenacityPower>(choiceContext, Owner, amount, applier, cardSource, silent: true);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;
        await ReturnBorrowedTenacityAsync(choiceContext);
    }

    /// <summary>
    /// 借条到期：闪一下、移除自己、把真韧性扣回。
    /// 「1 回合内」的子类（<see cref="OneTurnTenacityPower"/>）会在自己下回合开始时调用它。
    /// </summary>
    protected async Task ReturnBorrowedTenacityAsync(PlayerChoiceContext choiceContext)
    {
        Flash();

        decimal owed = Amount;
        await PowerCmd.Remove(this);

        if (owed <= 0m) return;
        await PowerCmd.Apply<TenacityPower>(choiceContext, Owner, -owed, Owner, null);
    }
}
