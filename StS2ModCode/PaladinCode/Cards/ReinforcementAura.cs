using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 增援光环（Reinforcement Aura）——稀有技能：2（1）费，光环，消耗。
/// 光环效果：获得并打出一张随机光环牌。
///
/// 候选池是圣骑士卡池里的全部光环牌，**排除增援光环自己**（否则回合开始会递归生成自己）、
/// 初始牌品质（初阶光环）与 Ancient/Event/Token 特殊稀有度（「高阶光环」是古老牙齿专属，
/// 不能随机生成）；口径见 <see cref="PaladinAuraCard.RandomGenerationCandidates"/>。
/// 随机数走 <c>RunState.Rng.CombatCardGeneration</c>，多人两端一致。
/// </summary>
public sealed class ReinforcementAura : PaladinAuraCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [PaladinKeywords.Aura, CardKeyword.Exhaust];

    public ReinforcementAura()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        // 初阶光环是初始牌品质（Basic），与 Ancient/Event/Token 一样不进随机池。
        List<CardModel> pool = PaladinAuraCard.RandomGenerationCandidates(
            owner, excludeBasic: true, exclude: this);

        if (pool.Count == 0) return;

        Rng rng = owner.RunState.Rng.CombatCardGeneration;
        CardModel canonical = pool[rng.NextInt(pool.Count)];
        CardModel generated = combatState.CreateCard(canonical, owner);

        await CardCmd.AutoPlay(choiceContext, generated, null);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
