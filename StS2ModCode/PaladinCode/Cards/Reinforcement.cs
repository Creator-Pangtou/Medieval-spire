using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 援军（Reinforcement）——罕见技能：1 费。
/// 将一张随机光环牌加入你的手牌，那张牌本回合可以免费打出。消耗。
/// 升级后：**只有生成的牌变成已升级版**（设计稿的 `（已升级的）`）；自身费用不再降为 0
/// （2026-11-08 设计稿调整）。
///
/// 候选池是圣骑士卡池里的全部光环牌，**排除初始牌品质（初阶光环）与 Ancient/Event/Token
/// 特殊稀有度**（「高阶光环」是古老牙齿专属，不能随机生成）；口径见
/// <see cref="PaladinAuraCard.RandomGenerationCandidates"/>。
/// 随机走 <c>RunState.Rng.CombatCardGeneration</c>，多人两端一致。
/// </summary>
public sealed class Reinforcement : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    public Reinforcement()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        // 初阶光环是初始牌品质（Basic）、高阶光环是 Ancient，都不进随机池。
        List<CardModel> pool = PaladinAuraCard.RandomGenerationCandidates(
            owner, excludeBasic: true);

        if (pool.Count == 0) return;

        Rng rng = owner.RunState.Rng.CombatCardGeneration;
        CardModel canonical = pool[rng.NextInt(pool.Count)];
        CardModel generated = combatState.CreateCard(canonical, owner);

        // CardCmd.Upgrade 对"还没进任何牌堆"的牌是安全的（升级预览只在牌组里才跑）。
        if (IsUpgraded)
        {
            CardCmd.Upgrade(generated, CardPreviewStyle.None);
        }

        generated.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, Owner);
    }

}
