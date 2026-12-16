using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ThiefCode.Keywords;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 偷梁换柱（Bait and Switch）—— 罕见技能：1 费，**抽 3（4）张牌，再从这几次抽到的牌里选一张，
/// 把它变成一张随机其他颜色的牌**。
///
/// ## "从中选择"= 只在那几张里选
/// 用 `CardPileCmd.Draw` 的**返回值**当候选（契约就是"这一抽实际进手的那几张"，
/// 见巧手/CadencePower 的注释：别用"抽牌前后的手牌差集"，那会把连锁抽出的牌也算进来）。
/// 抽到的牌可能被"抽到即打出"之类的效果当场挪走，所以候选要**重查牌堆**过滤一次。
///
/// ## 变身走 `CardCmd.Transform`
/// 候选是被选中的那张手牌，它在**手牌堆**里（不是 Play 堆），所以这里直接变身是安全的
/// ——「闪身」那种必须等归位的麻烦只出现在"打出途中变身"，见 <see cref="ThiefSidestep"/> 的类注释。
/// 替换牌是"随机其他颜色"（候选 = 别的角色的角色池 ∩ 可在战斗内生成），本卡升级只加抽牌数，
/// 与"加入的牌是否已升级"无关。
/// </summary>
public sealed class BaitAndSwitch : ThiefCard
{
    public BaitAndSwitch()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>抽牌张数：基础 3，升级 4（设计稿的 `3（4）`）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //先快照再遍历（别抱着实时视图改牌堆）。
        List<CardModel> drawn = [.. await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)];

        //只保留"确实还在手牌里"的那几张（连锁抽牌/抽到即打出会挪走一部分）。
        List<CardModel> options = [.. drawn.Where(card => card.Pile?.Type == PileType.Hand)];
        if (options.Count == 0) return;

        //⚠️ 这里**不能**用 `CardSelectCmd.FromChooseACardScreen`（2026-10-10 实机踩到：
        //   抽完牌之后那张牌一直挂在屏幕中间、选择界面不出现）。
        //   那个 API 第一行就是 `if (cards.Count > 3) throw new ArgumentException("Only works with
        //   less than 3 cards")` —— 它是给"2~3 张里挑一张"的专用小界面用的，而这张牌**升级后抽 4 张**
        //   → 直接抛异常 → 出牌流程中断，卡就卡在屏幕中间，战斗继续但它再也不落地。
        //   改用本模组其他牌（万能钥匙/软底鞋）验证过的通用选牌：`FromHand` + 过滤器只放这几张。
        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            options.Contains,
            this)).FirstOrDefault();
        if (chosen is null) return;

        //候选 = 其他颜色（别的角色的角色池，不含无色）里**能在战斗内生成**的牌。
        List<CardModel> candidates =
        [
            .. Owner.UnlockState.CharacterCardPools
                .Where(pool => pool != Owner.Character.CardPool)
                .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
                .Where(card => card.CanBeGeneratedInCombat)
                .WhereUsable(Owner).WhereRewardable().Distinct()
        ];

        if (candidates.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 偷梁换柱找不到候选卡（其他颜色的牌池为空？），只有抽牌生效。");
            return;
        }

        CardModel replacement = combatState.CreateCard(
            candidates.TakeRandom(1, Owner.RunState.Rng.CombatCardSelection).First(), Owner);

        //CardPreviewStyle.None：变身发生在出牌流程中段，别弹变换预览窗打断节奏。
        await CardCmd.Transform(chosen, replacement, CardPreviewStyle.None);
    }

    /// <summary>升级：抽 3 → 4 张（设计稿的 `3（4）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
