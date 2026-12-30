using MedievalSpire.CardEffects.Trainer;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

/// <summary>
/// 护主：1 费技能（指令）。驯兽师获得 4(6) 点格挡。
///
/// 直接打出获得格挡，拖到己方指令栏才交付。
/// </summary>
public sealed class GuardMaster : TrainerCommandCard
{
    public override Task BeforeCombatStart()
    {
        ArsenalCue.Warm(this);
        return base.BeforeCombatStart();
    }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CommandBlockVar(4m)];

    protected override string FallbackPortraitPath => ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/defend_necrobinder.tres");

    public GuardMaster() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    private Task RaiseWard()
    {
        ArsenalCue.Guard(this);
        // Same game clock on both command paths, independent of local rendering.
        return Cmd.CustomScaledWait(.30f, .46f);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await RaiseWard();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    /// <summary>野兽执行时：按野兽敏捷结算，最终格挡转给主人。</summary>
    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext choiceContext, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive) return false;
        await RaiseWard();
        await CreatureCmd.GainBlock(beast, CommandBlockVar.Enchanted(this, DynamicVars.Block.BaseValue), ValueProp.Move, null, fast: true);
        return true;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
