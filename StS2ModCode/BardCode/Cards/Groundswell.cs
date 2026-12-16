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
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 狂潮（Groundswell）—— 1 费稀有能力，**多人模式专属**。
/// 在**所有玩家**的抽牌堆里各洗入 1 张狂想曲（永远是基础版；本卡升级只降费 2→1）；本场战斗「一同狂想」：
/// 任何一名玩家打出狂想曲，**所有玩家**的狂想曲段数一起提高（见 <see cref="TogetherRhapsodyPower"/>）。
///
/// ## 给所有人塞牌 —— 照抄本体「彼岸一瞥」（GlimpseBeyond，亡灵契约师的多人卡）
/// `CombatState.GetTeammatesOf(自己)`（**含自己** ✓）
/// → 逐个 `combatState.CreateCard(原型, 那一名玩家)` 造实例（pile 是按 `card.Owner` 找的，
///   所以 Owner 必须就是收牌的那个人）
/// → `CardPileCmd.AddGeneratedCardsToCombat([卡], PileType.Draw, creator: 我, CardPilePosition.Random)`
///   （Draw + Random = "洗入抽牌堆"）
/// → **只在本地玩家那一份上** `CardCmd.PreviewCardPileAdd(results)`（别人的屏幕不用弹预览）。
///
/// 「升调/降调」那套与这张牌无关：它不给自己上任何状态，只挂一条全队标记。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/groundswell.png` + `big/groundswell.png`。
/// </summary>
public sealed class Groundswell : BardCard
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    /// <summary>
    /// 描述里提到「狂想曲」与「一同狂想」→ 两条 hover 都挂。
    /// ⓘ 狂想曲那条**不传 IsUpgraded**：2026-10-14 作者改成"升级只降费、塞进去的永远是基础版狂想曲"，
    ///   所以 hover 预览也要显示基础版（传了的话会预览出一张本卡根本不会给的狂想曲+）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Rhapsody>(),
        HoverTipFactory.FromPower<TogetherRhapsodyPower>()
    ];

    /// <summary>
    /// 目标类型是 <see cref="TargetType.Self"/>（不需要选目标）—— 稳定版本体 **111 张能力牌清一色 Self**
    /// （跨玩家的那几张，如「彼岸一瞥」，因为自身是**技能**才用 `AllAllies`）。
    /// ⓘ beta(0.111) 已经出现能力牌 + `AllAllies` 的先例（「一心化万」OneForAll）——
    ///   本卡仍用 Self：效果作用于全队是在 <see cref="OnPlay"/> 里自己遍历玩家做到的，与目标类型无关。
    ///   另一种写法（照 OneForAll）是把 power **给每个玩家各挂一份**，钩子只认自己主人的牌 ——
    ///   见 <see cref="StS2Mod.StS2ModCode.Cards.LayeredDefenses"/>。
    /// </summary>
    public Groundswell()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //所有玩家（含自己）各洗入一张狂想曲。判据照「彼岸一瞥」：活着的玩家侧生物。
        foreach (Creature teammate in combatState.GetTeammatesOf(owner.Creature)
                     .Where(c => c is { IsAlive: true, IsPlayer: true }))
        {
            if (teammate.Player is not { } ally) continue;

            //ⓘ 永远是**基础版**狂想曲：2026-10-14 作者把升级改成"只降费（2→1）"，不再给升级版。
            CardModel rhapsody = combatState.CreateCard(ModelDb.Card<Rhapsody>(), ally);

            IReadOnlyList<CardPileAddResult> results = await CardPileCmd.AddGeneratedCardsToCombat(
                [rhapsody], PileType.Draw, owner, CardPilePosition.Random);

            //只在本地玩家那一份上弹"加入牌堆"的预览（多人的别人的屏幕不弹）。
            if (LocalContext.IsMe(teammate)) CardCmd.PreviewCardPileAdd(results);
        }

        //本场战斗：一同狂想（挂在打出者身上，判据是"任一玩家有"，所以谁打的都算全队）。
        await PowerCmd.Apply<TogetherRhapsodyPower>(choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    /// <summary>升级：费用 2 → 1（塞进去的仍是基础版狂想曲，见 <see cref="OnPlay"/>）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
