using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 赋格（Fugue）——1 费技能（罕见）。
/// 选择抽牌堆中的 2 张牌，把它们**变化**为随机的**乐曲**牌（升级后变化出来的是升级过的）。
///
/// 音乐里的赋格就是"一个主题被各声部依次接过、改头换面地重复"，
/// 正对应这张牌把牌堆里不要的牌换成乐曲牌再唱一遍。
///
/// 整套流程照**本体「冲锋」（Charge，储君那张）**：
///  1. 走 <c>CardSelectCmd.FromCombatPile</c> 打开抽牌堆；
///  2. 提示语用本体现成的 <c>CardSelectorPrefs.TransformSelectionPrompt</c>（"变化"），
///     不自造词条——界面文案与本体所有变化效果保持一字不差；
///  3. 张数存 <c>CardsVar</c>（冲锋也是），不是写死的常量；
///  4. 先播 <c>"Cast"</c> 动画，再逐张变化；
///  5. **升级的是 <c>CardCmd.Transform</c> 返回的那个"被加进去的牌"**
///     （<c>CardPileAddResult.cardAdded</c>），而不是我们事先造好的那张替换品——
///     引擎内部若换过实例，升级前者才是对的（冲锋就是这么写的）。
///
/// 与冲锋的两处不同，都是本牌特有的：
///  · 替换品是**随机乐曲牌**（冲锋是固定的「俯冲轰炸」），所以先按角色池摇一张再变化；
///  · 选牌池筛了 <c>IsTransformable</c>（本体「压缩」同款），并且**可选数为 0 时不开界面**、
///    张数按实际可选数夹一下——2 参数版 <c>CardSelectorPrefs</c> 的 MinSelect == MaxSelect，
///    可选项不够时玩家确认不了，会卡在一个退不出去的界面里（本工程踩过）。
/// </summary>
public sealed class Fugue : BardCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    /// <summary>描述里提到的关键词的 hover 说明（2026-09-25 全面审查补齐）。
    /// 描述里提到「乐曲」，但本牌**自己不拥有**该词条（它只是把牌变化成乐曲牌），
    /// 所以引擎不会自动补这条 hover。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    public Fugue()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        CardPile drawPile = PileType.Draw.GetPile(owner);

        //可选数不足就按实际数量来（1 张就只变 1 张），一张都没有则干脆不开界面。
        int available = drawPile.Cards.Count(card => card.IsTransformable);
        if (available == 0) return;

        int count = System.Math.Min(DynamicVars.Cards.IntValue, available);

        List<CardModel> selection =
        [
            .. await CardSelectCmd.FromCombatPile(choiceContext, drawPile, owner,
                new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, count))
        ];

        if (selection.Count == 0) return;

        //随机乐曲牌池：**吟游的卡池**（不是使用者自己的，理由同「加花」）；
        //FilterForCombat 会挡掉 Token，所以琴音不会出现。
        List<CardModel> pool = MelodyHelper.BardCardsFor(owner, BardKeywords.Melody);

        if (pool.Count == 0) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        Rng rng = owner.RunState.Rng.CombatCardSelection;

        foreach (CardModel target in selection)
        {
            CardModel replacement = combatState.CreateCard(pool[rng.NextInt(pool.Count)], owner);

            CardPileAddResult? result = await CardCmd.Transform(target, replacement);

            //升级：改的是**被加进去的那张**（冲锋同款写法）。
            if (IsUpgraded && result.HasValue)
            {
                CardCmd.Upgrade(result.Value.cardAdded, CardPreviewStyle.None);
            }
        }
    }

    /// <summary>升级只改变化出来的乐曲牌的品质（普通 → 升级过的），费用与张数不变。</summary>
    protected override void OnUpgrade()
    {
    }
}
