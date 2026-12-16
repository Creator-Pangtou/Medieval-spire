using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 金色徽章（Golden Emblem）——圣骑士专属稀有遗物（Rare）。
/// 战斗开始时，获得并打出一张随机光环牌。
///
/// 时机用 <c>BeforeHandDraw</c>（第一回合抽牌前，**带 choiceContext**）：
/// 战斗前的 `BeforeCombatStart` 没有出牌上下文、ActionExecutor 处于暂停，
/// 在那里 AutoPlay 会软锁开局——项目纪律见 sts2mod-combat-start-choice。
/// `TurnNumber == 1` 保证每场战斗只触发一次。
///
/// 随机池与援军 / 增援光环同一口径：`RandomGenerationCandidates`（排除初阶光环、
/// Ancient / Event / Token）；随机走 `Rng.CombatCardGeneration`，多人两端一致。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class GoldenEmblem : PaladinRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    public override async Task BeforeHandDraw(
        Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner is not { } owner || player != owner) return;
        if (player.PlayerCombatState is not { TurnNumber: 1 }) return;

        List<CardModel> pool = PaladinAuraCard.RandomGenerationCandidates(
            owner, excludeBasic: true);
        if (pool.Count == 0) return;

        Rng rng = owner.RunState.Rng.CombatCardGeneration;
        CardModel canonical = pool[rng.NextInt(pool.Count)];
        CardModel generated = combatState.CreateCard(canonical, owner);

        Flash();
        await CardCmd.AutoPlay(choiceContext, generated, null);
    }
}
