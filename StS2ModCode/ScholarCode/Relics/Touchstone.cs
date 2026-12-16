using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 试金石（Touchstone）——学者专属 **商店** 遗物：
/// **每当你在休息处锻造（升级卡牌）时，额外随机升级一张牌。**
///
/// · 时机：`AbstractModel.AfterRestSiteSmith(player)` —— 本体的 `SmithRestSiteOption.OnSelect`
///   在玩家升级完自选牌之后、敲牌特效播放之前调用这个钩子；
/// · 随机：`RunState.Rng.Niche`（跑图期的一次性随机流，锁步两端一致），
///   候选 = 牌组里**剩下**的可升级牌（自选那张已经升好，自然不在列）；
/// · 升级用 `CardCmd.Upgrade(card, CardPreviewStyle.None)`（与铁匠一致，不额外弹特效）；
/// · 升好的牌暂时存在 <see cref="PendingExtraUpgrade"/>，供
///   `Patches/TouchstoneSmithVfxPatch` 追加进敲牌特效——作者要求特效里
///   同时出现「自选的一张」和「另外一张随机选中的」。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class Touchstone : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    /// <summary>本次锻造"额外升级"的那张牌（供 VFX 补丁读取；读后即清）。</summary>
    private static readonly SpireField<Player, CardModel?> PendingExtraUpgrade = new(_ => null);

    /// <summary>取出并清空本次锻造额外升级的牌（没有则 null）。</summary>
    public static CardModel? TakePendingExtraUpgrade(Player player)
    {
        CardModel? card = PendingExtraUpgrade[player];
        PendingExtraUpgrade[player] = null;
        return card;
    }

    public override Task AfterRestSiteSmith(Player player)
    {
        if (player != Owner) return Task.CompletedTask;

        List<CardModel> candidates = player.Deck.Cards
            .Where(c => c.IsUpgradable)
            .ToList();
        if (candidates.Count == 0) return Task.CompletedTask;

        CardModel? card = player.RunState.Rng.Niche.NextItem(candidates);
        if (card is null) return Task.CompletedTask;

        Flash();
        CardCmd.Upgrade(card, CardPreviewStyle.None);
        PendingExtraUpgrade[player] = card;

        return Task.CompletedTask;
    }
}
