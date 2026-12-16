using System.Collections.Generic;
using System.Linq;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Character;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 信念（Faith）——誓言牌。能在休息处被祷告（参考本体「多尼斯异鸟蛋」）：
/// 牌组里有这张牌时，休息处追加「祷告」选项；祷告后变化为「突破自我」。
///
/// 只由牌组本体卡添加选项；同一休息处不会重复添加。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class Faith : PaladinVowCard
{
    /// <summary>衍生牌 hover：祷告后的「突破自我」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RestSiteTip,
        HoverTipFactory.FromCard<SelfTranscendence>()
    ];

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || !IsInDeck) return false;
        if (options.Any(o => o is PrayRestSiteOption)) return false;

        options.Add(new PrayRestSiteOption(player, this));
        return true;
    }
}
