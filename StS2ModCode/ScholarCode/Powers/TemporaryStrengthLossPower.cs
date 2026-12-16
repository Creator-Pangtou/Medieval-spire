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
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「所有敌人在本回合失去 N 点力量」的借条（摄念夺识 用），挂在**敌人**身上。
///
/// 形制照抄本体 <c>TemporaryStrengthPower</c>（暗影枷锁同款）：
///   · 真减益加在 <see cref="StrengthPower"/> 上（-N，`silent: true`）；
///   · 本 power 是可见的借条，**该敌人行动回合结束时**自灭并把 N 点力量还回去——
///     所以它撑过敌人的攻击，真正削弱这一轮输出；
///   · 实现 <see cref="ITemporaryPower"/>，让复制/统计类效果正确识别。
/// </summary>
public sealed class TemporaryStrengthLossPower : ScholarPower, ITemporaryPower
{
    private bool _shouldIgnoreNextInstance;

    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 显示用的来源卡（决定 power 的标题）。默认是摄念夺识；别的卡复用这个借条时
    /// 在施加后把这里设成自己的卡（训诫，2026-11-29）。
    /// </summary>
    public CardModel? OriginCard { get; set; }

    public AbstractModel OriginModel => OriginCard ?? (AbstractModel)ModelDb.Card<MindTheft>();

    public PowerModel InternallyAppliedPower => ModelDb.Power<StrengthPower>();

    public override LocString Title
        => OriginModel is CardModel card ? card.TitleLocString : base.Title;

    /// <summary>
    /// 图标也按来源切换（2026-11-30 美术接入）：默认用「摄念夺识」的图标，
    /// 由<see cref="Admonition"/>（训诫）复用借条时换成训诫自己的图标
    /// （`arts/训诫-power.PNG` → `temporary_strength_loss_power_admonition.png`）。
    /// 图标按**实例**的 OriginCard 现取；典范模型 OriginCard 为 null → 默认图。
    /// </summary>
    public override string CustomPackedIconPath =>
        OriginCard is Admonition
            ? "temporary_strength_loss_power_admonition.png".PowerImagePath()
            : base.CustomPackedIconPath;

    /// <inheritdoc cref="CustomPackedIconPath"/>
    public override string CustomBigIconPath =>
        OriginCard is Admonition
            ? "temporary_strength_loss_power_admonition.png".BigPowerImagePath()
            : base.CustomBigIconPath;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    public void IgnoreNextInstance() => _shouldIgnoreNextInstance = true;

    public override async Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), target, -amount, applier, cardSource, silent: true);
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this) return;
        // 首次施加那一发也会走到这里（amount == 最终层数），已在 BeforeApplied 加过。
        if (amount == Amount) return;

        if (_shouldIgnoreNextInstance)
        {
            _shouldIgnoreNextInstance = false;
            return;
        }

        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, -amount, applier, cardSource, silent: true);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        Flash();
        decimal owed = Amount;
        await PowerCmd.Remove(this);

        if (owed <= 0m) return;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, owed, Owner, null);
    }
}
