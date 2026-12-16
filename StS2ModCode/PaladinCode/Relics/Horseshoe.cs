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
using StS2Mod.PaladinCode.Character;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 马蹄铁（Horseshoe）——圣骑士专属商店遗物（Shop）。
/// 拾起时，从牌组中选择至多 2 张牌附魔「稳定」<see cref="Steady"/>（效果：获得保留）。
///
/// 机制照吟游诗人的「蛇笛」（SnakeFlute）与本体的「扭曲锤子」「木札」逐条对应：
/// `HasUponPickupEffect => true`（缺了引擎不会调 AfterObtained）+ `AfterObtained` 开选牌界面 +
/// `CardSelectCmd.FromDeckForEnchantment`（内部按 `CanEnchant` 过滤，界面可选项天然合法）+
/// `CardCmd.Enchant(...)` + `CardCmd.Preview(...)`。
///
/// 选牌参数 `(EnchantSelectionPrompt, 0, 2)` + `Cancelable = false` + `RequireManualConfirmation = true`：
/// **min = 0 是刻意的**——牌组里可附魔的牌不足 2 张时不会把玩家卡住；
/// 一张可附魔的牌都没有时引擎直接不开界面（`cards.Count > 0` 才开）。
/// 「稳定」没有数值参数，`Enchant` 的 amount 传 1（照本体给稳定附魔的事件）。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class Horseshoe : PaladinRelic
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

    /// <summary>描述里提到附魔「稳定」，挂它的说明（稳定无参，用无参重载）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromEnchantment<Steady>();

    /// <summary>仅商店出售：不进战利品/宝箱桶，图鉴自动归"商店遗物"栏（默认售价 200 金）。</summary>
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override async Task AfterObtained()
    {
        CardSelectorPrefs prefs = new(CardSelectorPrefs.EnchantSelectionPrompt, 0, MaxCards)
        {
            Cancelable = false,
            RequireManualConfirmation = true,
        };

        Steady steady = ModelDb.Enchantment<Steady>();

        foreach (CardModel card in await CardSelectCmd.FromDeckForEnchantment(Owner, steady, 1, prefs))
        {
            CardCmd.Enchant(steady.ToMutable(), card, 1);
            CardCmd.Preview(card);
        }
    }
}
