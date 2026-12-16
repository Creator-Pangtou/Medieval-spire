using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;   // Player（BeforeHandDraw 的第 1 参）
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 望远镜（Telescope）—— 盗贼专属**稀有**遗物。
/// 每场战斗开始时，从 3 张随机**非黑色稀有牌**中选 1 张加入手牌。
///
/// ## 骨架照本体工具箱（Toolbox）
///  · 钩子用 **`BeforeHandDraw` + `PlayerCombatState.TurnNumber == 1`**（"每场战斗开始时"）——
///    **不能用 `BeforeCombatStart`**：那个时点没有 choiceContext、ActionExecutor 也在 pause，
///    `await` 玩家选牌会**软锁开局**（工程老坑）；工具箱本身就是这么绕的。
///  · 候选用 `CardFactory.GetDistinctForCombat(Owner, 池, 3, Owner.RunState.Rng.CombatCardGeneration)`
///    —— 走**战斗卡牌生成随机流**（多人两端一致 ✓）。
///  · 选牌 `CardSelectCmd.FromChooseACardScreen`、入**手牌**走 `AddGeneratedCardToCombat(…, Hand)` ✓
///    （手牌有入场动画，不需要抽牌堆那套 Add+Preview 三件套）。
///  · 与工具箱不同：**不做 SetToFreeThisTurn**（描述里没写"本回合免费"，照设计稿字面来）。
///
/// ## 候选池 = 「非黑色」+ 稀有
/// 判据**只调** <see cref="CardUsability.IsNonBlack"/>（含无色；「夜之化身」会把全部牌变成非黑色）——
/// 工程里"非黑色"的唯一出口，自写 `card.Pool == 盗贼池` 的等价写法漏过两次（幸运币/千面）✗。
/// 其余三道照工程惯例：`CanBeGeneratedInCombat`（战斗内造牌只认它）、`WhereUsable(Owner)`
/// （打不出来的牌不给，如辉星费/奥斯提/奇巧）、`!StealFilter.IsCardBlocked`（玩家在模组配置里屏蔽的角色）✓。
///
/// ⚠️ 图标按 entry 推导（`telescope.png` / `_outline.png` / `big/`），目前没有图 → 回退原版占位图。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class Telescope : ThiefRelic
{
    /// <summary>候选张数（设计稿写死 3）。</summary>
    private const int OfferCount = 3;

    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>描述里的 `{Cards}`。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(OfferCount)
    ];

    /// <summary>卡面提到「非黑色」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner) return;

        //"每场战斗开始时"：只有每个战斗的第一回合（工具箱同款判据）。
        if (Owner.PlayerCombatState?.TurnNumber != 1) return;

        List<CardModel> pool = Candidates();
        if (pool.Count == 0) return;   //别弹空界面

        Flash();

        List<CardModel> offered = CardFactory
            .GetDistinctForCombat(Owner, pool, OfferCount, Owner.RunState.Rng.CombatCardGeneration)
            .ToList();

        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, offered, Owner);
        if (chosen is null) return;

        await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, player);
    }

    /// <summary>非黑色稀有候选（含无色；过滤见类注释）。</summary>
    private List<CardModel> Candidates()
    {
        IEnumerable<CardPoolModel> pools = Owner.UnlockState.CharacterCardPools
            .Append(ModelDb.CardPool<ColorlessCardPool>());

        return pools
            .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.Rarity == CardRarity.Rare)
            .Where(card => card.CanBeGeneratedInCombat)
            .Where(card => CardUsability.IsNonBlack(card, Owner.Creature))
            .Where(card => !StealFilter.IsCardBlocked(card, Owner))
            .WhereUsable(Owner)
            .Distinct()
            .ToList();
    }
}
