using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;

using MedievalSpire.CardEffects;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 九面骰（Nine-Sided Die）—— 稀有攻击：0 费，**对随机敌人造成 1 到 9 点伤害**，
/// 并把一张随机工具置入手牌（**升级后**那张工具是升级版）。**每打出 9 张牌，无论它在哪里都会被自动打出**。
///
/// ## 触发靠"卡自己就是 hook 监听者"
/// 引擎遍历 hook 监听者时**会把所有牌堆里的每一张牌都算进去**（本工程的老结论，见
/// <see cref="ThiefCard.AfterCardPlayed"/> 的注释）—— 所以这张牌就算躺在抽牌堆/弃牌堆/消耗堆里，
/// 也照样能收到 `AfterCardPlayed` 广播。于是"每打出 9 张牌"的计数**不需要任何 power 或全局钩子**，
/// 一张卡自己的字段就够了（按副本各数各的：带两张就是两条独立的 9 张）。
///
/// ## 四条守卫（少一条都会出问题）
///  1. **只数自己打出的牌**：`cardPlay.Card.Owner != Owner` 直接早退 —— 不然队友（多人）打牌也算数；
///  2. **只数"非九面骰"的牌**（2026-10-14 作者要求）：九面骰自己被（手动、或另一张骰子触发出来的）
///     打出时**不推进计数** —— 否则骰子滚出来的自己会回头喂给计数、甚至喂给另一张骰子，越滚越快。
///     判定用类型 `is NineSidedDie`（所有副本一视同仁）；
///  3. **绝不动牌组原牌**：非战斗牌堆（主要就是 `Deck`）里的那张是**存档牌组的实例**，
///     在它身上攒计数/自动打出都是错的（本工程的老坑：改牌组原牌 = 永久改）；
///  4. **正在被打出的那一次不触发**：它自己刚被打出时住在 `PileType.Play`（Limbo）堆里，
///     这时再 `AutoPlay` 自己会与正在进行的出牌流程打架。
///     ⓘ 有了守卫 ② 之后，被"数进来"的牌必然不是九面骰 —— 而九面骰自己的 play 不会与别的牌重叠，
///     所以这一条现在是**保险**（留着不亏，万一将来又有别的自动打出路径）。
///     （设计稿的"无论何处打出"指的是**四个常规战斗牌堆**：手牌/抽牌堆/弃牌堆/消耗堆）。
///
/// ## 自动打出用 `CardCmd.AutoPlay`
/// 与本体「轰击」（Bombardment：在消耗堆里每回合自动打出自己）同一入口 ——
/// 它会走完整的出牌流程（含目标选择；本卡是 `TargetType.RandomEnemy`，引擎自己随机选敌人）。
/// </summary>
public sealed class NineSidedDie : ThiefCard
{
    /// <summary>每打出几张牌自动滚一次（设计稿写死 9）。</summary>
    private const int PlaysPerRoll = 9;

    /// <summary>骰面（1 到 9）。</summary>
    private const int Faces = 9;

    /// <summary>距离下一次自动打出还差几张（随战斗副本走，每场战斗从 0 开始）。</summary>
    private int _playsSinceRoll;

    public NineSidedDie()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
    {
    }

    /// <summary>卡面提到「工具」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //骰面 1~9：走本局的随机流（多人 lockstep 下两端必须同结果）。
        int roll = Owner.RunState.Rng.CombatCardSelection.NextInt(Faces) + 1;

        //⚠️ `TargetType.RandomEnemy` 的牌**不能读 `cardPlay.Target`**（随机敌人是"执行时才挑"的，
        //   那里永远是 null —— 2026-10-10 实机就是栽在这：加了 `Target is not {} → return` 之后
        //   整张牌直接什么都不做）。本体同类卡的写法是 `.TargetingRandomOpponents(CombatState)`，
        //   一次命中选一个随机敌人（多段才会命中不同敌人）。
        Godot.Vector2? impact = null;
        await Attack(roll, cardPlay).TargetingRandomOpponents(combatState)
            .Volley(Motif.Die, roll, cardPlay.IsAutoPlay, p => impact = p)
            .Execute(choiceContext);

        //「随机（已升级的）工具」= 括号口径（升级后才给升级版），复用工具那条统一入口。
        var tool = await ThiefTool.CreateRandomToolInHand(Owner, combatState, null, IsUpgraded);
        CombatFlourish.TrailToTool(impact, tool);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //基类负责"预谋牌标记"（本卡没有该关键词，但覆写时必须照调，见基类注释）。
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (cardPlay?.Card?.Owner != Owner) return;                  //守卫①：只数自己的牌

        //守卫②（2026-10-14 作者要求）：**只数"非九面骰"的牌** —— 九面骰自己被（手动、或另一张骰子
        //   触发出来的）打出时**不推进计数**。否则骰子滚出来的自己会回头喂给计数、甚至喂给另一张骰子，
        //   越滚越快。判定用**类型**（`is NineSidedDie`）：所有副本一视同仁，不看具体哪一张。
        if (cardPlay.Card is NineSidedDie) return;

        if (Pile is not { } pile) return;
        if (!pile.IsCombatPile) return;                              //守卫③：牌组原牌不参与
        //ⓘ **消耗堆不算例外**：设计稿写的是"无论何处"（手牌/抽牌堆/弃牌堆/消耗堆四个都列了）——
        //   从消耗堆里被自动打出正是反例最漂亮的那种（本体「轰击」就是每回合从消耗堆里打出自己），
        //   而且本卡不带「消耗」，打出去之后会正常回到弃牌堆，能再来一轮。

        if (++_playsSinceRoll < PlaysPerRoll) return;

        //守卫④：自己正在被打出（Limbo）时推迟触发。ⓘ 有了守卫②，被数进来的牌必然不是九面骰，
        //   而九面骰自己的出牌不会与别的牌重叠 —— 所以这一条现在基本走不到，留着当保险。
        if (pile.Type == PileType.Play) return;
        _playsSinceRoll = 0;

        await CardCmd.AutoPlay(choiceContext, this, null);
    }
}
