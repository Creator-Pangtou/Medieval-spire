using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 史诗（Epic）——2 费**能力**（先古 / Ancient）。
/// 升调：获得 1（2）层**仪式**。降调：获得 1（2）层**缓冲**。落幕：立刻进行一个额外回合。
///
/// 只能由先古之民「达弗」的先古遗物**尘封魔典**给出——那件遗物是**动态扫职业池**里
/// 稀有度为 Ancient 的卡来抽的（并排除古老牙齿的产物），所以这张卡一行补丁都不用写就自动接上了。
/// 拿到时魔典会给**升级版**，实际见到的多半是史诗+。
/// （对照：琶音也同为先古，但它在古老牙齿的变形表里，因此被排除在魔典之外。）
///
/// 三个效果分别挂在三条旋律上，都是现成力量：
///   仪式 <c>RitualPower</c> —— 回合结束时涨力量；缓冲 <c>BufferPower</c> —— 挡下若干次掉血。
/// 两者都是本体 power，两个游戏版本里都有，所以直接施加即可，不需要自己实现。
/// 额外回合落在 <see cref="BardExtraTurnPower"/>（写成隐藏 power，做法照本体）。
///
/// 与合奏形态的乘法关系是天然的：三个效果各按触发次数结算一次，
/// 落幕每多触发一次就多堆一层额外回合 —— 也就是多打一个回合。
/// </summary>
public sealed class Epic : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat, BardKeywords.Finale];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RitualPower>(),
        HoverTipFactory.FromPower<BufferPower>()
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RitualPower>(1m),
        new PowerVar<BufferPower>(1m)
    ];

    public Epic()
        : base(2, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //升调：费用比上一张牌更高 → 获得仪式。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<RitualPower>(choiceContext, Owner.Creature,
                DynamicVars["RitualPower"].BaseValue, Owner.Creature, this);
        });

        //降调：费用比上一张牌更低 → 获得缓冲。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<BufferPower>(choiceContext, Owner.Creature,
                DynamicVars["BufferPower"].BaseValue, Owner.Creature, this);
        });

        //落幕：本回合能量恰好花光 → 本回合结束时立刻再打一个回合。
        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<BardExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：升调 = 仪式；降调 = 缓冲；落幕 = 额外回合。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword == BardKeywords.Upbeat)
        {
            await PowerCmd.Apply<RitualPower>(choiceContext, Owner.Creature,
                DynamicVars["RitualPower"].BaseValue, Owner.Creature, this);
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            await PowerCmd.Apply<BufferPower>(choiceContext, Owner.Creature,
                DynamicVars["BufferPower"].BaseValue, Owner.Creature, this);
        }
        else if (keyword == BardKeywords.Finale)
        {
            await PowerCmd.Apply<BardExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    /// <summary>升级：仪式 / 缓冲各 +1（设计稿里的 `1（2）`）。落幕那一条没有数值。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars["RitualPower"].UpgradeValueBy(1m);
        DynamicVars["BufferPower"].UpgradeValueBy(1m);
    }
}
