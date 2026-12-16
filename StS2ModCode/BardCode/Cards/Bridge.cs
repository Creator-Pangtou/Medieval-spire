using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Nodes.Cards;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 桥段（Bridge）——1 费技能（罕见）。
/// （乐曲）。回声。获得 2 点格挡。获得等同于这张牌耗能的能量。**每次打出后，它在本回合的耗能增加 1。**
///
/// 定位是**调音器**：它净 0 费（付多少还多少），而且靠回声回手，所以能把
/// 「上一张牌的实付费用」这个量顶到任意不超过当前能量的值 —— 之后下一张牌
/// 打便宜的必定降调、打贵的必定升调。名字取的就是音乐里"连接前后两段的过门"。
///
/// ⚠️ 加费曾经挂在「升调」上（费用比上一张高才 +1），那是个**闭环漏洞**：
/// 不先打一张 0 费牌的话，第一张桥段就不构成升调（1 不大于上一张的实付），
/// 费用于是永远停在 1 —— 而它又净 0，就能无限以 1 费反复打出。
/// 现在改成**只要打出就 +1**：每打一次费用涨一点，能打几次被当前能量卡死
/// （付完立刻返还，所以顶到"付不起"为止），循环自然终止。
///
/// 升级后拿到乐曲：抽到时自动打出，实付 0 而 EnergyValue 仍是牌面费用 → 白赚 1 点能量，
/// 然后回到手牌。这是这张牌唯一的"正收益"。
/// </summary>
public sealed class Bridge : BardCard
{
    /// <summary>每次打出给自己加的费用。</summary>
    private const int CostBump = 1;

    /// <summary>
    /// 声明了 <see cref="GainsBlock"/>（2 点格挡），所以**会武装韵律**——这是加格挡的连带效果。
    ///
    /// 只有回声。**乐曲在 OnUpgrade 里加**（设计稿的 `（乐曲）`）；
    /// **升调已移除**——加费改成无条件的，见类注释里的漏洞说明。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Echo];

    /// <summary>格挡固定 2 点，不随升级变化（升级只加"乐曲"；2026-11-11 由 3 削弱 1 点）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(2m, ValueProp.Move)
    ];

    public override bool GainsBlock => true;

    public Bridge()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //格挡在最前，与设计稿的行文顺序一致。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        //① 先返还。
        //
        //返还量取 cardPlay 的 EnergyValue（= **这次打出的耗能**），而不是读 EnergyCost，
        //也不是牌面原始费用。这样即使被变调/拨弦减过费，返还也跟着降，不会出现"减费反而净赚"；
        //而自动打出（升级后的乐曲）时实付为 0、EnergyValue 仍是牌面费用 —— 那就是白赚的那 1 点。
        //EnergyValue 在扣费那一刻就固定了，所以后面的加费不会回头影响这次返还。
        await PlayerCmd.GainEnergy(PlayedCost(cardPlay), Owner);

        //② 后加费：**无条件**在本回合费用 +1（可累加，回合结束清）。
        //
        //注意这里不再是升调效果——升调要求"费用比上一张高"，而第一张桥段往往不满足，
        //那样费用会卡在 1，配上净 0 的返还就成了无限循环（见类注释）。
        //
        //用 AddThisTurn（Expiration = EndOfTurn，**不带** WhenPlayed 标志）是这里唯一对的选择：
        //  · AddThisTurnOrUntilPlayed 会被这次打出立刻清掉 → 费用永远涨不上去；
        //  · SetThisCombat 跨回合不清 → 回合结束了还涨着。
        //游戏本体对这个方法有专门标注："should only be used for the few effects that
        //should last for multiple plays in the same turn" —— 桥段正是这种。
        EnergyCost.AddThisTurn(CostBump);

        //AddThisTurn 只写数据、不发事件，卡面数字得手动刷（与变调/拨弦同一套做法）。
        //此刻这张牌在结算堆（Play），NCard.FindOnTable 对 Play 堆也是查得到的。
        NCard.FindOnTable(this)?.PlayRandomizeCostAnim();
    }

    /// <summary>升级：获得乐曲（设计稿的 `（乐曲）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(BardKeywords.Melody);
    }
}
