using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 看破（See Through）—— 罕见能力：1 费，**每消耗 4 点预谋值，给予所有敌人 1 层弱点**。
/// 升级后打出时额外获得 **2 点预谋**（设计稿的 `（预谋2）` —— 按工程的括号口径，括号里是升级才有的）。
///
/// ## 它是"预谋怎么花都不亏"的转化器
/// 盗贼的预谋本来只有"打一发攻击"这一种出口（清空 → 换一次高倍率）。这张能力把**每一次**消耗都留了痕迹：
/// 攒满 4 点打一发，顺便给全场挂 1 层弱点 —— 下一发因为弱点更疼，
/// 于是"打一发清一次"的节奏变成了连贯的滚雪球。它也和「黑色斗篷」（每次变化给格挡）互补：
/// 一个把变化换成格挡，一个把消耗换成减益。
///
/// 计数逻辑全在 <see cref="SeeThroughPower"/>（每个实例各数各的 4 点，打两张就是两本账）。
/// 升级给的那 2 点预谋让这张牌自己就能喂自己（打出的当回合就攒 2/4）。
/// </summary>
public sealed class SeeThrough : ThiefCard
{
    /// <summary>升级后打出时额外获得的预谋值（设计稿的 `（预谋2）`）。基础版没有这一句。</summary>
    private const int UpgradedPremeditation = 2;

    public SeeThrough()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「预谋」与「弱点」→ 两条 hover 都挂（自定义关键词与自定义 power 都不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PremeditationTip,
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //每次打出挂一个独立的计数实例（1 层 = 这个实例的"存在标记"，真正的计数在它的内部 Data 里）。
        await PowerCmd.Apply<SeeThroughPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        //升级收益：打出时白得 2 点预谋（基础版没有这一句）。
        //⚠️ 升级做的事全在这个 `IsUpgraded` 分支里（同「烟雾弹」的写法），**没有** OnUpgrade 可改的数值变量。
        if (IsUpgraded)
        {
            await Premeditation.GainAsync(choiceContext, Owner, UpgradedPremeditation);
        }
    }
}
