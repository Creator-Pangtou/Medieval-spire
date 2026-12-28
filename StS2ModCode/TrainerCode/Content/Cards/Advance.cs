using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using MegaCrit.Sts2.Core.HoverTips;

namespace TrainerMod.Content.Cards;

public sealed class Advance() : TrainerCard(0,CardType.Attack,CardRarity.Uncommon,TargetType.AnyEnemy)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [TrainerHoverTips.Instinct, TrainerHoverTips.Beasts];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];
    protected override bool HasEnergyCostX => true;
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        int amount = ResolveEnergyXValue();
        if (amount <= 0 || play.Target is not { } target) return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(target).WithHitCount(amount).Execute(ctx);
        await InstinctEngine.Grant(ctx, Owner, _ => amount);
    }
}
