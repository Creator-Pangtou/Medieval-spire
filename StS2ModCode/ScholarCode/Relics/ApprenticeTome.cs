using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 学徒典籍（Apprentice Tome）——学者的**起始遗物**（Starter 稀有度，设计稿 2026-11-22）：
/// **每场战斗开始时，将 1 张「书签」加入你的手牌。**
///
/// 时机用 <c>BeforeHandDraw</c> + <c>TurnNumber == 1</c>（照金色徽章的口径）：
/// 每次战斗只触发一次，且赶在第一回合抽牌**之前**——手牌里先有书签，再补满 5 张。
/// 不用 `BeforeCombatStart`：那里没有 choiceContext、ActionExecutor 处于暂停，
/// 加牌动画与后续出牌容易出时序问题（见 sts2mod-combat-start-choice）。
///
/// 生成的牌必须是**战斗克隆**（`combatState.CreateCard`），且 `Pile == null`——
/// `AddGeneratedCardToCombat` 只接受"刚生成、还没进过任何牌堆"的牌。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class ApprenticeTome : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    /// <summary>
    /// 欧洛巴斯之触（TouchOfOrobas）的升级替换：学徒典籍 → **大师著作**
    /// （每场战斗开始给 3 张书签）。BaseLib 的 `GetUpgradedStarterRelic` 会读这个覆写。
    /// </summary>
    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<Masterwork>();

    /// <summary>悬停展示「书签」这张 token。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<BookmarkToken>()];

    public override async Task BeforeHandDraw(
        Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner is not { } owner || player != owner) return;
        if (player.PlayerCombatState is not { TurnNumber: 1 }) return;

        CardModel generated = combatState.CreateCard(ModelDb.Card<BookmarkToken>(), owner);

        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(
            generated, PileType.Hand, owner, CardPilePosition.Bottom);
    }
}
