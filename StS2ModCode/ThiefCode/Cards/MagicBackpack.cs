using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 神奇背包（Magic Backpack）—— 罕见技能：1 费，将随机**罕见**和**稀有**工具各一张置入手牌。消耗。
/// 升级后那两张工具是**已升级的**（设计稿的 `（已升级的）`）。
///
/// ## 它是"开箱"型工具来源，与其它三张的分工
///  · <see cref="SpareTools"/>（备用工具）：随机**一件**工具（按稀有度加权，任何档次）；
///  · <see cref="HaveItAll"/>（应有尽有）：每次打出非黑色非工具牌给一张**普通**工具；
///  · <see cref="FullKit"/>（一应俱全）：把**每一种**稀有工具都拿到手（保留）；
///  · 本牌：罕见 + 稀有**各一张**，一次给两件好货，且升级后直接给升级版。
///
/// ## 实现要点
/// 两次调用 <see cref="ThiefTool.CreateRandomToolInHand"/>，档次筛的是 `ToolRarity`
/// （工具在引擎眼里恒为 `CardRarity.Token`，见 <see cref="ThiefTool"/> 的注释），
/// 随机走 `RunState.Rng.CombatCardGeneration`（多人确定性由那条流保证）。
/// 两次调用各掷一次骰、各插一张——"各一张"是设计稿写死的，重复抽到同名工具是允许的。
/// </summary>
public sealed class MagicBackpack : ThiefCard
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public MagicBackpack()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「工具」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //"罕见和稀有各一张"：两次独立抽取（同档次有多件工具，等概率）。
        //升级后给的是**已升级的**工具（设计稿的 `（已升级的）`）——CardCmd.Upgrade 对
        //"还没进任何牌堆"的牌是安全的（升级预览只在牌位于牌组时才跑，见吟游 Slide 的注释）。
        await ThiefTool.CreateRandomToolInHand(Owner, combatState, CardRarity.Uncommon, IsUpgraded);
        await ThiefTool.CreateRandomToolInHand(Owner, combatState, CardRarity.Rare, IsUpgraded);
    }
}
