using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 踏影（Sly Step）—— 稀有技能：将**弃牌堆中的一张牌**放入手牌，那张牌在**下一次打出前耗能减少 e**。
/// 消耗（**升级后去掉消耗**）。
///
/// ## 减费口径与巧手共用一套
/// `EnergyCost.AddUntilPlayed(-1, reduceOnly: true)`：过期点是 `WhenPlayed`（打完自动清），
/// `reduceOnly` 保证不会把已经被别的效果降到 0 的牌抬回来 —— 完整论证见
/// <see cref="SleightOfHand"/> 的类注释。改完必须 `InvokeEnergyCostChanged()` 刷新卡面，
/// 否则那张牌到手后还显示旧费用。
///
/// ## 选牌走本体的 `CardSelectCmd.FromCombatPile`
/// 与本体「预知药剂」`DropletOfPrecognition`（从抽牌堆选一张进手）同一套：
/// `new CardSelectorPrefs(SelectionScreenPrompt, 1)` + `CardPileCmd.Add(card, PileType.Hand)`。
/// ⚠️ `SelectionScreenPrompt` 在 key 缺失时**会抛异常**（本体 `CardModel` 里就是 `throw`），
/// 所以 `STS2MOD-SLY_STEP.selectionScreenPrompt` 是**必需**的本地化条目，不是可选润色。
///
/// ## ⚠️ 名字改过
/// 设计稿原名「暗影步」，与本体静默者的卡牌 `SHADOW_STEP` **中英文全撞**
/// （本体中文也叫「暗影步」、英文 "Shadow Step"，连 power 都叫 `SHADOW_STEP_POWER`）
/// → 2026-10-05 用户拍板改叫**踏影**，英文 `Sly Step`，类名 `SlyStep`，卡图 `sly_step.png`。
///
/// ## 升级去掉消耗的写法
/// `RemoveKeyword(CardKeyword.Exhaust)`（与本体重击那类"升级不再消耗"的写法一致）。
/// 「消耗」的落点由引擎在打出时读取，所以这里删掉关键字就真的不再消耗，不需要动别的地方。
/// </summary>
public sealed class SlyStep : ThiefCard
{
    /// <summary>本牌从弃牌堆里捡回来的牌减免的费用（固定 1）。</summary>
    private const int CostReduction = 1;

    /// <summary>消耗（升级后移除）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>
    /// 只为描述服务：卡面里的 `{Energy:energyIcons()}` 必须挂在一个**类型为 EnergyVar** 的
    /// "Energy" 变量上才能渲染成能量图标（`EnergyIconsFormatter` 会检查类型，普通 DynamicVar 不行）。
    /// 值就是本牌每次减的费用 1（照巧手/思索/伺机待发的写法）。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public SlyStep()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel? card = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            PileType.Discard.GetPile(Owner),
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1))).FirstOrDefault();

        //弃牌堆是空的（或玩家没选）——什么都不发生，本牌的"消耗"照常生效。
        if (card is null) return;

        var trail = CombatFlourish.ShadowFromDiscard(card);
        await CardPileCmd.Add(card, PileType.Hand);
        trail?.Invoke();

        //X 费牌与不可打出的牌（费用为负）不参与减费，对它们写费用修饰符没有意义。
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0) return;

        card.EnergyCost.AddUntilPlayed(-CostReduction, reduceOnly: true);
        card.InvokeEnergyCostChanged();
    }

    /// <summary>升级：去掉消耗（设计稿的 `（升级后去掉消耗）`）。减费量不变。</summary>
    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
