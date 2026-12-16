using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 灌铅骰子（Loaded Dice）—— 普通工具 token：0 费技能，**获得 2（3）点格挡，共 2 次**。消耗。
/// 由「一应俱全」放入手牌。
///
/// ## 为什么是"两次"而不是"一次 4 点"
/// 设计稿写的是「获得2（3）点格挡2次」，两次**是两次独立的格挡结算**——
/// 于是任何"每次获得格挡时"的钩子（本体的 <c>AfterModifyingBlockAmount</c>、「技巧」的加算等）
/// 都会**各走两遍**，这是刻意的差异。所以实现是 `GainBlock` 调两次，**不是**把数值乘 2。
/// 卡面显示的 `{Block:diff()}` 是**单次**的数值（2 / 3），与设计稿一致。
/// </summary>
public sealed class LoadedDie : ThiefTool
{
    /// <summary>结算次数（固定 2，不随升级变化）。</summary>
    private const int BlockTimes = 2;

    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    /// <summary>本牌会产生格挡（本体对"防御行为"的标记，别漏）。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(2m, ValueProp.Move)
    ];

    public LoadedDie()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        for (int i = 0; i < BlockTimes; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    /// <summary>升级：单次格挡 2 → 3（设计稿的 `2（3）`）。次数不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
