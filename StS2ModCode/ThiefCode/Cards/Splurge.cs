using MedievalSpire.CardEffects;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 一掷千金（Splurge）——稀有技能，**X 费**：把 **X（升级后 X+1）**张**其他颜色的稀有牌**加入手牌，
/// 这些牌**本回合内可以免费打出**。**消耗**。
///
/// ## 升级口径（2026-10-06 用户改）
/// 旧版是"牌数固定 X 张、升级后加入的牌**已升级**"；现在反过来了 ——
/// **升级只加一张牌（X → X+1）**，加入的牌**不再预升级**（设计稿里"（已升级的）"那句已删）。
/// 这两种收益的体感差别很大：预升级是"质量更高"，+1 张是"数量更多"，后者在 X 大时更值。
///
/// ## X 费写法（同 <see cref="Stakeout"/>）
/// `HasEnergyCostX => true` + 构造传 0 + `ResolveEnergyXValue()`；
/// 升级改不了费用（引擎对 `CostsX` 直接分流），所以升级的收益只能靠运行时 `IsUpgraded` 加在**张数**上 ——
/// 不需要写 `OnUpgrade`。
/// ⚠️ **`X=0` 且已升级时会白给 1 张**（0 费换 1 张免费稀有牌）：这是"X（+1）"的字面结果，
/// 与「回声 + X 费牌」那条同源（X 费在引擎里走独立通道）。作者知情接受；若哪天要收紧，
/// 在 `count` 上改成"X 为 0 时不加那 1 张"即可。
///
/// ## 三段拼装（与「顺手牵羊」「豪赌」同源）
///  1. 候选 = 其他颜色池 ∩ `CardRarity.Rare` ∩ `CanBeGeneratedInCombat`；
///  2. 抽 count 张：`TakeRandom(count, RunState.Rng.CombatCardSelection)` —— 每次抽的都是**不同**的牌
///     （内部是洗牌后取前 count 张），count 超过池子大小就只给那么多；
///  3. 逐张 `CreateCard` 克隆 → `SetToFreeThisTurn()` →
///     `CardPileCmd.AddGeneratedCardToCombat(..., PileType.Hand, Owner)`。
///
/// count ≤ 0 时 `TakeRandom(0, …)` 返回空、什么都不做 ✓（不会白给牌）。
/// </summary>
public sealed class Splurge : ThiefCard
{
    /// <summary>升级时额外塞的那一张牌（设计稿的 `X（+1）`）。</summary>
    private const int UpgradedBonusCard = 1;

    /// <summary>
    /// 消耗（2026-10-05 用户追加）。"消耗"由引擎按内置关键词自动追加到卡面，**不要**写进描述文本。
    /// 与加入手牌的那几张牌无关：它们是在 `OnPlay` 里造出来的独立克隆，本卡自己消耗不影响它们。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>X 费声明（构造仍传 0）。</summary>
    protected override bool HasEnergyCostX => true;

    public Splurge()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //张数 = X + 升级加成（设计稿的 `X（+1）`）。X=0 且未升级时为 0 → 下面直接返回。
        int count = ResolveEnergyXValue() + (IsUpgraded ? UpgradedBonusCard : 0);
        if (count <= 0) return;

        if (Owner.Creature.CombatState is not { } combatState) return;

        List<CardModel> options = Owner.UnlockState.CharacterCardPools
            .Where(pool => pool != Owner.Character.CardPool)
            .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.Rarity == CardRarity.Rare && card.CanBeGeneratedInCombat)
            .WhereUsable(Owner).Distinct()
            .ToList();

        if (options.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 一掷千金找不到候选卡（其他颜色的稀有牌池为空？），这张牌只花能量不生效。");
            return;
        }

        Rng rng = Owner.RunState.Rng.CombatCardSelection;

        int spawned = 0;
        foreach (CardModel canonical in options.TakeRandom(count, rng))
        {
            //加入的牌**不预升级**（升级收益已挪到"多一张"上，见类注释）。
            CardModel card = combatState.CreateCard(canonical, Owner);

            card.SetToFreeThisTurn();
            var added = await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
            if (added.success) CombatFlourish.SpendCoin(card, spawned++);
        }
    }
}
