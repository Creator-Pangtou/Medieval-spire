using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using StS2Mod.BardCode.Character;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 蛇笛（Snake Flute）——吟游诗人的商店遗物（Shop）。
/// 拾起时，从牌组中选择至多 2 张牌，附魔「蛇行」（Slither：抽到时费用在 0~3 之间随机）。
///
/// **机制照原版商店遗物「扭曲锤子」（GnarledHammer：拾起时给至多 3 张攻击牌附魔「锋利」）与
/// 「木札」（Kifuda：至多 N 张附魔「伶俐」）**，逐条对应：
/// `HasUponPickupEffect => true`（缺了它引擎不会调 AfterObtained）+
/// `AfterObtained` 里开选牌界面 + `CardSelectCmd.FromDeckForEnchantment` +
/// `CardCmd.Enchant(...)` + `CardCmd.Preview(...)`。
///
/// 【为什么不用自己过滤可附魔的牌】`FromDeckForEnchantment` 内部已经按
/// `enchantment.CanEnchant(card)` 过滤 —— 蛇行自己声明了"不能附魔 Unplayable 与 X 费牌"，
/// 所以那些牌不会出现在选项里，界面的可选项与最终能附魔的牌天然一致。
///
/// 【选牌参数】`(prompt, 0, 2)` + `Cancelable = false` + `RequireManualConfirmation = true`，
/// 与扭曲锤子逐字一致。**min=0 是刻意的**：牌组里可附魔的牌不足 2 张时不会把玩家卡住
/// （本工程踩过"选牌界面一个可选项都没有"的坑，见 Fill / BardMotif 的注释）；
/// 而**一张可附魔的牌都没有**时，`FromDeckForEnchantment` 会直接返回空表、界面根本不开
/// （已核对引擎源码：`if (cards.Count > 0)` 才开界面）。
///
/// 【与吟游机制的联动（刻意保留）】蛇行改的是这张牌的**实际费用**，而升调/降调判定看的就是
/// 「上一张牌实际支付的费用」（<see cref="Utils.MelodyHelper.GetPreviousCost"/> 读
/// <c>Resources.EnergyValue</c>）—— 所以被蛇行附魔的牌抽到后，它当回合的费用会**直接影响
/// 下一张牌的升/降调是否成立**。这是自然的正向联动，不是 bug。
///
/// 附魔是**原版既有的** <see cref="Slither"/>（蛇行），无需自定义附魔；数值参数对蛇行无意义
/// （它的描述里没有占位符，取值范围写死 0~3），所以按本体「木刻」事件传 1。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class SnakeFlute : BardRelic
{
    /// <summary>最多附魔几张（描述里的 {Cards} 也取这个数）。</summary>
    private const int MaxCards = 2;

    /// <summary>描述里的 {Cards} 取自这里。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(MaxCards)
    ];

    /// <summary>拾起时触发一次（引擎只在它为 true 时才调 <see cref="AfterObtained"/>）。</summary>
    public override bool HasUponPickupEffect => true;

    /// <summary>
    /// 描述里提到附魔「蛇行」，挂它的说明。
    /// 蛇行没有数值参数，用无参重载（与本体「木刻」事件一致；扭曲锤子那种带参的是因为锋利有层数）。
    /// 注意 <c>FromEnchantment</c> 返回的就是 <c>IEnumerable&lt;IHoverTip&gt;</c>（可含多条），
    /// **直接返回**、不要再套一层集合——扭曲锤子/木札都是这么写的。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromEnchantment<Slither>();

    /// <summary>仅商店出售：不进战利品/宝箱桶，图鉴自动归"商店遗物"栏（默认售价 200 金）。</summary>
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override async Task AfterObtained()
    {
        CardSelectorPrefs prefs = new(CardSelectorPrefs.EnchantSelectionPrompt, 0, MaxCards)
        {
            Cancelable = false,
            RequireManualConfirmation = true,
        };

        Slither slither = ModelDb.Enchantment<Slither>();

        foreach (CardModel card in await CardSelectCmd.FromDeckForEnchantment(Owner, slither, 1, prefs))
        {
            CardCmd.Enchant(slither.ToMutable(), card, 1);
            CardCmd.Preview(card);
        }
    }
}
