using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 顺手牵羊（Pilfer）——罕见技能：将**一张随机其他颜色的牌**加入手牌，
/// 那张牌**本回合内可以免费打出**。消耗。（升级 1 费 → 0 费）
///
/// 参考本体铁甲战士的「地狱之刃」（`InfernalBlade`：随机一张攻击牌加手牌 + 本回合免费 + 消耗），
/// 差别只在候选池 —— 我们用"其他颜色"而不是"自己的攻击牌"。
///
/// ## 三段拼装
///  1. **取池**：照本体 `Splash` —— `UnlockState.CharacterCardPools` 去掉自己那一池，
///     得到的天然是"其他颜色"（无色池不在角色池里，所以也不含无色）。⚠️ `Splash` 只在
///     `list.Count > 1` 时才 Remove，单人只有一个池时别把自己也删光。
///  2. **随机一张**：`CardFactory.GetDistinctForCombat(owner, 候选, 1, RunState.Rng.CombatCardGeneration)`
///     —— 它内部会过 `FilterForCombat`（`CanBeGeneratedInCombat` + 排除 Basic/先古/事件），
///     并**克隆成属于本玩家的战斗卡**。设计稿写的是"**随机**一张"，所以不弹三选一。
///  3. **入手 + 免费**：`SetToFreeThisTurn()`（= 本回合或直到打出，费用归 0）→
///     `CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner)`。
///
/// ⚠️ `AddGeneratedCardToCombat` 要求那张牌**还没进任何牌堆**（有 Pile 会抛异常）——
/// 第 2 步用 `CreateCard` 造出来的克隆正好满足。战斗外调用会静默返回空数组，但我们本来就在战斗内。
///
/// "消耗"由 `CanonicalKeywords` 声明，引擎自己处理落点，**不需要在 OnPlay 里手写**。
/// </summary>
public sealed class Pilfer : ThiefCard
{
    /// <summary>消耗（设计稿）。内置关键词由引擎自动处理落点。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Pilfer()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardPoolModel> pools = [.. Owner.UnlockState.CharacterCardPools];
        if (pools.Count > 1) pools.Remove(Owner.Character.CardPool);

        CardModel? card = CardFactory.GetDistinctForCombat(
            Owner,
            pools.SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)).WhereUsable(Owner).WhereRewardable(),
            1,
            Owner.RunState.Rng.CombatCardGeneration).FirstOrDefault();

        if (card is null)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 顺手牵羊找不到候选卡（其他颜色的卡池为空？），这张牌只消耗不生效。");
            return;
        }

        card.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
