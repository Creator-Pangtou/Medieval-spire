using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 光环普照（Aura Radiance）——多人专属稀有技能/能力：2（1）费。
/// 获得并打出一张增益型光环；你的增益型光环触发时会影响队友。
///
/// 「增益型光环」= 振奋 / 巨力 / 神圣 / 圣愈（设计稿括注的四种）。
/// 打出时从这四种里**随机**生成一张并免费打出（`Rng.CombatCardGeneration`，多人一致）。
/// 触发镜像见 <see cref="AuraRadiancePower"/>：只有真实触发才镜像给队友，打出结算那次不算。
/// </summary>
public sealed class AuraRadiance : PaladinCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint =>
        CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    public AuraRadiance()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<AuraRadiancePower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (Owner.Creature.CombatState is not { } combatState) return;

        List<CardModel> buffAuras =
        [
            ModelDb.Card<InvigoratingAura>(),
            ModelDb.Card<MightAura>(),
            ModelDb.Card<HolyAura>(),
            ModelDb.Card<HealingAura>()
        ];

        Rng rng = Owner.RunState.Rng.CombatCardGeneration;
        CardModel canonical = buffAuras[rng.NextInt(buffAuras.Count)];
        CardModel generated = combatState.CreateCard(canonical, Owner);

        await CardCmd.AutoPlay(choiceContext, generated, null);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
