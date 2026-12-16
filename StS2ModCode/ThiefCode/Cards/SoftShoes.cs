using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Modifiers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 软底鞋（Soft Shoes）—— **稀有**工具 token：1（0）费技能，**选择一张手牌中的技能牌，
/// 使其获得：获得 e**。消耗。
///
/// 三张稀有工具是同一套"**贴效果给手牌**"的模板（软底鞋 = 技能牌 +能量 / 万能钥匙 = 能力牌 +重放 /
/// 爪钩 = 攻击牌 +抽牌），机制说明见 <see cref="ToolGiftModifier"/>。
///
/// ## 选牌用 `CardSelectCmd.FromHand` + 类型过滤
/// `filter: c =&gt; c.Type == CardType.Skill` —— 与 `FromCombatPile` 不同，手牌选择器
/// 在"可选张数 ≤ MinSelect"时会**直接选中不弹窗**，而手牌里一张技能牌都没有时返回**空列表**
/// （不会卡住，也不抛异常）。
/// ⚠️ `SelectionScreenPrompt` 在 key 缺失时会**抛异常**（本体 `CardModel` 里就是 `throw`），
/// 所以 `STS2MOD-SOFT_SHOES.selectionScreenPrompt` 是必需的本地化条目。
///
/// ## 升级只减费
/// 设计稿是 `1（0）费`，效果不变（2026-10-14 作者把基础费从 2 调到 1）。
/// </summary>
public sealed class SoftShoes : ThiefTool
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    /// <summary>
    /// ⚠️ **必须有这个变量**：卡面文案里的 `{Energy:energyIcons()}` 只认**类型为 `EnergyVar` 的
    /// "Energy" 变量**；一个都取不到时，引擎会把**整条描述**的格式化整体放弃 →
    /// 卡面上原样显示 `[gold]工具[/gold]。…{Energy:energyIcons()}。` 这种"代码"
    /// （2026-10-06 用户实测就是这个症状）。
    ///
    /// 值（1）只为了渲染 1 个能量图标；**真正发多少能量在 <see cref="Modifiers.SoftShoesGift"/> 里**
    /// —— 那边也是读同一个 `{Energy}` 值，别两处各写一个数字。本体「变形」`Transfigure` 同理
    /// （它也有 `new EnergyVar(1)`）。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public SoftShoes()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>卡面出现能量图标 → 挂上本体的能量悬停（本体 `HoverTipFactory.ForEnergy(CardModel)`）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            card => card.Type == CardType.Skill,
            this)).FirstOrDefault();

        //手牌里没有技能牌（或玩家没选）——什么都不发生，本牌的"消耗"照常生效。
        if (chosen is null) return;

        CardModifier.AddModifier<SoftShoesGift>(chosen, 1);   // 1 = 贴一次；再贴会并进同一件、Amount +1
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
