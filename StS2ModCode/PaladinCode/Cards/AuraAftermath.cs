using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 光环余波（Aura Aftermath）——稀有技能：1 费能力。
/// **每当你触发一个光环时**（不再是"打出时"），获得 2（3）点格挡，并对所有敌人造成 2（3）点伤害。
/// 可叠加：多次打出时层数累加，每次触发按累积值结算。
///
/// 效果挂在 <see cref="AuraAftermathPower"/>；触发通知由光环系统在
/// <see cref="Aura.PaladinAuraCard.TriggerAuraAndNotify"/> 与 <see cref="Aura.GenericAura"/> 的
/// Trigger 末尾统一发出（原生光环与「神授之术」通用光环都覆盖）。
/// "打出光环"本身**不再**算一次——只有真实触发才算。
/// </summary>
public sealed class AuraAftermath : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Value", 2m)
    ];

    public AuraAftermath()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<AuraAftermathPower>(
            choiceContext, Owner.Creature, DynamicVars["Value"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Value"].UpgradeValueBy(1m);
}
