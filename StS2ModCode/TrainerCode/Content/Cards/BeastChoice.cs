using MegaCrit.Sts2.Core.HoverTips;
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

namespace TrainerMod.Content.Cards;

// 只用于同步选项，永远不进牌组或战斗随机生成池。
public abstract class BeastChoice(int index) : TrainerCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, false)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            yield return TrainerHoverTips.Command;
            yield return this is LionChoice
                ? TrainerHoverTips.InstinctFor(LionCommandPower.ActionCost)
                : TrainerHoverTips.Instinct;
            yield return TrainerHoverTips.Beasts;
            if (this is StitchedChoice) yield return HoverTipFactory.Static(StaticHoverTip.Transform);
            if (this is HawkChoice)
            {
                yield return HoverTipFactory.Static(StaticHoverTip.ReplayStatic);
                yield return HoverTipFactory.FromKeyword(CardKeyword.Exhaust);
            }
        }
    }

    internal bool Enhanced { get; set; }
    internal int DraftRank { get; set; } = -1;
    public int Bit => 1 << index;
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Task.CompletedTask;
    public abstract Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner);
}

public sealed class WolfChoice() : BeastChoice(0)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<WolfModel>(ctx, owner);
}
public sealed class VultureChoice() : BeastChoice(12)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<VultureModel>(ctx, owner);
}

public sealed class BoarChoice() : BeastChoice(11)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<BoarModel>(ctx, owner);
}

public sealed class RatChoice() : BeastChoice(1)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<RatModel>(ctx, owner);
}
public sealed class TurtleChoice() : BeastChoice(2)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<TurtleModel>(ctx, owner);
}
public sealed class RabbitChoice() : BeastChoice(3)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<RabbitModel>(ctx, owner);
}
public sealed class HawkChoice() : BeastChoice(4)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<HawkModel>(ctx, owner);
}
public sealed class StitchedChoice() : BeastChoice(5)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<StitchedModel>(ctx, owner);
}
public sealed class FoxChoice() : BeastChoice(6)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<FoxModel>(ctx, owner);
}
public sealed class BearChoice() : BeastChoice(7)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<BearModel>(ctx, owner);
}
public sealed class LionChoice() : BeastChoice(8)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<LionModel>(ctx, owner);
}
public sealed class ExperimentChoice() : BeastChoice(10)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<ExperimentModel>(ctx, owner);
}
public sealed class ElephantChoice() : BeastChoice(9)
{
    public override Task<Creature?> Summon(PlayerChoiceContext ctx, Player owner) => BeastCommands.Awaken<ElephantModel>(ctx, owner);
}
