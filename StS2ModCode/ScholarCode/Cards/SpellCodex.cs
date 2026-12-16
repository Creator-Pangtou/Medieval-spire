using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Character;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 法术典籍（Spell Codex）——罕见技能：1（0）费，
/// **将一张随机法术牌加入你的手牌。那张牌在本回合可以免费打出。** 消耗。
///
/// 随机候选 = **学者卡池**里带「法术」词条的 canonical 卡，走
/// `CardFactory.GetDistinctForCombat` + `Rng.CombatCardGeneration`（与白色噪音同一条流）。
/// 池固定用学者池、不读当前角色池——其他角色拿到这张牌时也能找到「法术牌」（跨角色兼容）。
/// 生成的牌先 `SetToFreeThisTurn()`（本回合费用 0 且不消耗能量）再入手。
/// </summary>
public sealed class SpellCodex : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Spell)]);

    public SpellCodex()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        List<CardModel> spells = ModelDb.CardPool<ScholarCardPool>()
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .Where(SpellRules.IsSpell)
            .ToList();

        CardModel? generated = CardFactory
            .GetDistinctForCombat(owner, spells, 1, owner.RunState.Rng.CombatCardGeneration)
            .FirstOrDefault();
        if (generated is null) return;

        generated.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, owner);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
