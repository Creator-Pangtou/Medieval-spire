using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 哀鸿遍野（Wailing Fields）——1 费技能，罕见卡（2026-12-02 作者新增）。
/// 失去 2 点力量；给予所有敌人 12（15）层疫病。
/// </summary>
public sealed class WailingFields : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlaguePower>(12m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public WailingFields()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MedievalSpire.CardEffects.CyanPlague.Entry.Cast(this);
        if (Owner is not { } owner) return;
        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //失去 2 点力量（对本体 StrengthPower 应用负数，允许负力量）。
        await PowerCmd.Apply<StrengthPower>(choiceContext, owner.Creature, -2m, owner.Creature, this);

        if (CombatState is not { } combatState) return;
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<PlaguePower>(
                choiceContext, enemy, DynamicVars["PlaguePower"].BaseValue, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：疫病 12→15（失去力量固定 2 点）。
        DynamicVars["PlaguePower"].UpgradeValueBy(3m);
    }
}
