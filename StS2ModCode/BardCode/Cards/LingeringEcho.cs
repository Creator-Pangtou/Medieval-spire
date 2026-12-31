using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>余音绕梁：每回合首次落幕获得 1（2）点能量，落幕抽 1 张牌。</summary>
public sealed class LingeringEcho : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    public LingeringEcho()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        // 先叠加回能量，再结算自己的落幕，让本次广播也能触发刚施加的能力。
        await PowerCmd.Apply<LingeringEchoPower>(choiceContext, Owner.Creature,
            DynamicVars.Energy.BaseValue, Owner.Creature, this);
        await TriggerFinale(choiceContext, cardPlay,
            _ => TriggerMelodyEffect(choiceContext, BardKeywords.Finale, cardPlay));
    }

    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword == BardKeywords.Finale)
            await CardPileCmd.Draw(choiceContext, 1, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}
