using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;

namespace TrainerMod.Content.Cards;

/// <summary>
/// 全体进攻：1 费技能（稀有，指令）。驯兽师获得 1 点能量；所有友方单位本回合获得 2(3) 点力量。
///
/// 设计稿里「获得 e」= 获得 1 点能量 [E]（作者确认）。
/// 「本回合力量」用 <see cref="AllOutAttackStrengthPower"/>（它修正了宠物不参与回合结束判定导致永不过期的问题）。
/// </summary>
public sealed class AllOutAttack : TrainerCommandCard
{
    /// <summary>卡面提到「力量」（原版能力），要能 hover 查说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    /// <summary>描述里的 `{Energy:energyIcons()}` 必须配一个名叫 `Energy` 的 `EnergyVar`，否则卡面会把源码原样印出来。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m),
        new EnergyVar(1),
    ];

    public AllOutAttack() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllAllies) { }

    protected override string FallbackPortraitPath => ImageHelper.GetImagePath("atlases/card_atlas.sprites/necrobinder/legion_of_bone.tres");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (BeastCommands.IsOwnedBeast(cardPlay.Target, Owner))
        {
            await BeastCommands.Deliver(choiceContext, Owner, cardPlay.Target!, this);
            return;
        }

        await StrikeAll(choiceContext, Owner.Creature);
    }

    public override async Task<bool> ExecuteAsBeast(PlayerChoiceContext choiceContext, Creature beast, CardPlay execution)
    {
        if (!beast.IsAlive) return false;
        await StrikeAll(choiceContext, beast);
        return true;
    }

    private async Task StrikeAll(PlayerChoiceContext choiceContext, Creature source)
    {
        await PlayerCmd.GainEnergy(1m, Owner);

        var combatState = Owner.Creature.CombatState;
        if (combatState == null) return;

        var allies = combatState.GetTeammatesOf(Owner.Creature).Where(c => c != null && c.IsAlive).ToList();
        foreach (var ally in allies)
        {
            await PowerCmd.Apply<AllOutAttackStrengthPower>(choiceContext, ally, DynamicVars.Strength.BaseValue, source, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}
