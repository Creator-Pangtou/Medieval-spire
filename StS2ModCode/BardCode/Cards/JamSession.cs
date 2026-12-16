using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 共创（Jam Session）—— 1 费稀有技能，**多人模式专属**。消耗。
/// 把 1 张创作（本卡升级后是创作+）加入**所有玩家**的手牌，并让它获得[保留]。
///
/// ## 与「狂潮」同一套塞牌写法
/// 照本体「彼岸一瞥」（GlimpseBeyond）：`CombatState.GetTeammatesOf(自己)`（**含自己** ✓）
/// → 逐个 `combatState.CreateCard(ModelDb.Card&lt;Composition&gt;(), 那一名玩家)`
/// → `CardPileCmd.AddGeneratedCardsToCombat([卡], PileType.Hand, creator: 我)`
/// → **只在本地玩家那一份上**预览（`LocalContext.IsMe`）。
/// pile 是按 `card.Owner` 找的，所以造卡时 Owner 必须就是收牌的那个人。
///
/// ## 「并使其获得保留」加在哪张上
/// 加在**发出去的那张创作**上，不是本卡自己 —— 写法照「即兴表演」给选中的那张贴消耗：
/// `composition.AddKeyword(CardKeyword.Retain)`，且**在进手牌之前**贴（与升级同一时点）。
/// 创作本身带消耗，有了保留就能攥在手里等最合适的那一张牌再打。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/jam_session.png` + `big/jam_session.png`。
/// </summary>
public sealed class JamSession : BardCard
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>
    /// 描述里提到「创作」与「保留」→ 两条 hover 都挂。
    /// ⚠️ 创作那条必须传 <see cref="CardModel.IsUpgraded"/> —— 本卡升级后发出去的是**创作+**，
    /// hover 预览也要跟着变（同「狂潮」与瘟疫「调制」的写法）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Composition>(IsUpgraded),
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public JamSession()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllAllies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //所有玩家（含自己）各发一张创作。
        foreach (Creature teammate in combatState.GetTeammatesOf(owner.Creature)
                     .Where(c => c is { IsAlive: true, IsPlayer: true }))
        {
            if (teammate.Player is not { } ally) continue;

            CardModel composition = combatState.CreateCard(ModelDb.Card<Composition>(), ally);

            //保留与升级都在**进手牌之前**贴上（贴上的是"他手里那一张"，不是本卡自己）。
            composition.AddKeyword(CardKeyword.Retain);
            if (IsUpgraded) CardCmd.Upgrade(composition, CardPreviewStyle.None);

            IReadOnlyList<CardPileAddResult> results = await CardPileCmd.AddGeneratedCardsToCombat(
                [composition], PileType.Hand, owner);

            if (LocalContext.IsMe(teammate)) CardCmd.PreviewCardPileAdd(results);
        }
    }
}
