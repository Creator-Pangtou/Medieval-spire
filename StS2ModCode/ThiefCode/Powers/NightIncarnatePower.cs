using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「夜之化身」的载体：**所有牌都视为非黑色牌**（先古牌，1 费能力）。
///
/// ## 它自己什么都不做，改的是"非黑色"那条判据
/// 规则落在 <see cref="Utils.CardUsability.IsNonBlack"/>：持有者身上有这个 power 时，
/// 任何牌（**包括盗贼自己的黑色牌**）都算非黑色。于是所有"围着非黑色转"的效果一起变强：
/// 「技巧」的加成、「变装」的触发、「思索」的能量、「翻找」的候选、「黑夜使者」的伤害、
/// 「盗亦有道」的升级、「应有尽有」的发工具 —— 一条判据改一处，全体跟着走。
///
/// ⚠️ 所以**别**在各个效果里自己写 `card is not ThiefCard`（那是老写法，会漏掉本 power）；
/// 一律走 `CardUsability.IsNonBlack(card, owner)`。
///
/// ## 为什么是 Single 而不是 Counter
/// 它只有"开/关"两态，层数没有意义（技巧本身另算在 <see cref="FinessePower"/> 上）。
/// 可见：玩家必须知道这条规则正生效，否则会看不懂"为什么我的打击也吃技巧了"。
/// </summary>
public sealed class NightIncarnatePower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>开/关型标记，不叠层（打第二张没有额外意义）。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>描述里提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];
}
