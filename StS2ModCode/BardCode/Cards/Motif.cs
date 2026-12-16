using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 创意（Motif）——0 费技能（稀有）。
/// 选择手牌中的 2 张牌，在本场战斗中**交换它们的耗能**。
///
/// 与「舞步」是同一套换费机制的变体：舞步是"这张牌 ↔ 你选的 1 张"，创意是"你选的 2 张之间"。
/// 三处写法照抄舞步（那里的注释解释得更细）：
///  1. **读费用用 <c>CostModifiers.Local</c> 而不是 All**——All 会把全局修饰算进来，写回时再叠一遍；
///  2. **写回用 <c>SetThisCombat</c>**——<c>*UntilPlayed</c> 系列会被出牌后的
///     <c>AfterCardPlayedCleanup()</c> 立刻清掉，<c>EndOfCombat</c> 不带 flag、永不误清；
///  3. **必须补 <c>PlayRandomizeCostAnim()</c>**——只调 <c>InvokeEnergyCostChanged()</c> 不会刷新卡面数字
///     （NCard 不订阅那个事件）。
///
/// 两张牌的"费用能否被改"沿用舞步那道筛子：费用锁定的牌（完美谢幕）、X 费牌、
/// 不可打出的牌都不参与。**可换的牌不足 2 张就不开界面**——2 参数版
/// <c>CardSelectorPrefs</c> 是"必须选满 2 张才能确认"，可选项不够会把玩家卡死。
///
/// 升级获得**保留**（设计稿里的 `（保留）`）。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.113/0.114 本体新增 Models.Cards.Motif）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-MOTIF
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-MOTIF")]
public sealed class BardMotif : BardCard
{
    /// <summary>选几张（固定 2）。</summary>
    private const int PickCount = 2;

    public BardMotif()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>该牌能否参与换费。判据与「舞步」完全一致（那里解释了三种排除原因）。</summary>
    private bool CanSwap(CardModel card)
    {
        if (card == this) return false;
        if (card is BardCard bard && bard.HasFixedCost) return false;
        if (card.EnergyCost.CostsX) return false;
        if (card.EnergyCost.Canonical < 0) return false;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //先确认确实有 2 张可换的牌，再开界面（见类注释里的卡死说明）。
        if (PileType.Hand.GetPile(Owner).Cards.Count(CanSwap) < PickCount) return;

        CardModel[] picked =
        [
            .. await CardSelectCmd.FromHand(choiceContext, Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, PickCount), CanSwap, this)
        ];

        if (picked.Length < PickCount) return;

        //两次读取都必须在写入之前。
        int firstCost = picked[0].EnergyCost.GetWithModifiers(CostModifiers.Local);
        int secondCost = picked[1].EnergyCost.GetWithModifiers(CostModifiers.Local);

        picked[0].EnergyCost.SetThisCombat(secondCost);
        picked[1].EnergyCost.SetThisCombat(firstCost);

        NCard.FindOnTable(picked[0])?.PlayRandomizeCostAnim();
        NCard.FindOnTable(picked[1])?.PlayRandomizeCostAnim();
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
