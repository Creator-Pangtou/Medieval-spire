using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 舞步（DanceStep）——1 费技能（普通）。升级后获得保留。
/// 获得 6 点格挡。选择手牌中的一张牌，在本场战斗中与此牌交换能耗。
///
/// 费用交换的三个坑（都从本体 CardEnergyCost / CardModel 源码确认过）：
///  1. **正在打出的这张牌必须用 SetThisCombat**：`*UntilPlayed` 系列会被 OnPlay 之后的
///     `AfterCardPlayedCleanup()` 立刻清掉（它 RemoveAll 带 WhenPlayed 标记的修饰符），
///     而 `EndOfCombat` 不带任何 flag，永不误清。
///  2. **读费用用 CostModifiers.Local 而不是 All**：All 会把全局修饰符也算进来，
///     写回时再叠一遍会造成双重计入。用 Local 交换"局部费用"，两张牌各自的全局修饰保留。
///  3. **必须补 PlayRandomizeCostAnim()**：只调 InvokeEnergyCostChanged() 不会刷新卡面数字——
///     NCard 根本不订阅 EnergyCostChanged 事件（订阅的只有 CombatStateTracker 和手牌高亮闪烁）。
/// </summary>
public sealed class DanceStep : BardCard
{
    private const decimal BlockAmount = 6m;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BlockAmount, ValueProp.Move)
    ];

    public DanceStep()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    /// <summary>
    /// 该牌能否与舞步交换费用。三种情况排除在外：
    ///  - **费用锁定的牌**（完美谢幕）：它靠 Late 钩子把自己的费用钉死，换给它的值会在读取时被覆盖回去，
    ///    而舞步自己的费用**已经改成对方的了**——纯亏。查 HasFixedCost 提前排除，两边都不动。
    ///  - **X 费牌**与**不可打出的牌**（`Canonical &lt; 0`）：`SetThisCombat` 对它们不生效
    ///    （`GetWithModifiers` 会提前 return）。
    /// （picked 的静态类型是 CardModel，所以 HasFixedCost 要先模式匹配成 BardCard；
    ///  游戏本体没有费用锁定的牌，只需要认本模组的标记。）
    /// </summary>
    private bool CanSwapWith(CardModel card)
    {
        if (card == this) return false;
        if (card is BardCard bard && bard.HasFixedCost) return false;
        if (card.EnergyCost.CostsX) return false;
        if (card.EnergyCost.Canonical < 0) return false;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        //自己的费用若被锁定，换费对自己也无效（当前没有这种牌，留作防御）。
        if (HasFixedCost) return;

        //⚠️ 必须先确认**确实存在**可换的牌，再开选牌界面。
        // CardSelectorPrefs 的 Cancelable 默认 false，且 (prompt, 1) 意味着 MinSelect=MaxSelect=1，
        // 所以「打开界面但一个可选项都没有」会把玩家卡死在一个无法退出的选牌屏里。
        // 有了这道前置检查，下面的过滤器就保证不会把池子清空。
        if (!PileType.Hand.GetPile(Owner).Cards.Any(CanSwapWith)) return;

        CardModel? picked = (await CardSelectCmd.FromHand(choiceContext, Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1), CanSwapWith, this)).FirstOrDefault();

        if (picked is null) return;

        //两次读取都必须在写入之前。
        int costPicked = picked.EnergyCost.GetWithModifiers(CostModifiers.Local);
        int costSelf = EnergyCost.GetWithModifiers(CostModifiers.Local);

        picked.EnergyCost.SetThisCombat(costSelf);
        EnergyCost.SetThisCombat(costPicked);

        NCard.FindOnTable(picked)?.PlayRandomizeCostAnim();
        NCard.FindOnTable(this)?.PlayRandomizeCostAnim();
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
