using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

using MedievalSpire.CardEffects;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 狂想曲（Rhapsody）——7 费攻击（稀有）。**乐曲**。
/// 对随机敌人造成 5 点伤害，共 {CalculatedHits} 次。
/// **每打出一张狂想曲，本场战斗中你的狂想曲都永久多一段**（基础 1 段，升级 2 段）。
///
/// 自增长的循环：它是乐曲（抽到就自动打出），每打出一次，**你自己**手里与牌库里的
/// 每一张狂想曲就多一段——越唱越长，正是"狂想曲"这种自由奔放、结构随时膨胀的体裁。
/// （多人局里别人的狂想曲不会被你喂大；想让全队共享段数，靠吟游的多人卡「狂潮」。）
///
/// 【段数从哪来】不再存在卡牌实例上，而是**数本场战斗已完成的打出**：
///   <c>CombatManager.Instance.History.CardPlaysFinished</c> 里属于自己玩家的狂想曲条目数
///   （「一同狂想」生效后改成"我的旧账 + 狂潮之后全场的出牌"，见 <see cref="CountRhapsodyPlays"/>）。
/// 这样做同时解决三件事：
///  ① **同一名玩家的所有副本共享**——每个副本各存一份 DynamicVars，存在实例上就只能各长各的；
///  ② **不用重置**——<c>History</c> 在战斗结束时由引擎 <c>Clear()</c>，
///     所以"本场战斗"的边界天生正确（原先要在 <c>BeforeCombatStart</c> 里手工还原）；
///  ③ **不会重复计数自己**——<c>CardPlaysFinished</c> 是**打出完成**才写的，
///     本张自己的 OnPlay 跑的时候还没写进去，于是读到的天然是"打出前"的段数
///     （这正是设计要的：这一次仍用打出前的段数，打完才 +1）。
///
/// 【卡面实时显示】走本体的 <see cref="CalculatedVar"/> 机制（照 <c>Barrage</c> 的
/// <c>CalculatedHits</c> 写法）：卡面每次重绘都会**重新调用**那个乘数函数现算，
/// 所以段数一变、卡面立刻跟着变，不用自己维护任何预览字段。
/// 注意 <c>WithMultiplier</c> 传的函数**必须是静态的**（引擎会检查委托的 Target），
/// 所以要用引擎传进来的 <c>card</c> 参数，不能在 lambda 里捕获 this。
///
/// 每一段**各自随机**选敌人（走 <c>Rng.CombatTargets</c>，与原版随机选敌同一条流），
/// 所以多段不会全砸在同一个倒霉蛋身上。
///
/// 早先的版本是"打出后洗回抽牌堆"来反复抽到，已废弃：抽牌堆小的时候，
/// 一次抽多张会在**同一批抽牌**里把它反复抽到，段数会瞬间失控。
/// </summary>
public sealed class Rhapsody : BardCard
{
    /// <summary>段数的 DynamicVar 键（卡面 `{CalculatedHits}` 取的就是它）。</summary>
    private const string CalculatedHitsKey = "CalculatedHits";

    /// <summary>基础段数（设计稿里的 `（2次）`：括号内是升级值，所以基础 1 段）。</summary>
    private const decimal BaseHits = 1m;

    /// <summary>升级追加的段数。</summary>
    private const decimal UpgradeHits = 1m;

    /// <summary>每段的基础伤害（5 点，不随升级变化——升级加的是段数）。</summary>
    private const decimal DamagePerHit = 5m;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Melody];

    /// <summary>
    /// 段数 = <c>CalculationBase</c>（基础 1 段，升级 2 段）+ 本场战斗已打完的狂想曲次数。
    /// 计数口径见 <see cref="CountRhapsodyPlays"/>（平时只数自己的；「一同狂想」生效时数全场的）。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(DamagePerHit, ValueProp.Move),
        new CalculationBaseVar(BaseHits),
        new CalculationExtraVar(1m),
        new CalculatedVar(CalculatedHitsKey).WithMultiplier((card, _) => CountRhapsodyPlays(card))
    ];

    /// <summary>
    /// 本场战斗"已打完的狂想曲"计数 —— 段数的唯一来源。
    ///
    /// * **平时**：只数**自己**的（`Card.Owner == card.Owner`）—— 各长各的；多人局里
    ///   队友的狂想曲不会被我打出狂想曲喂大。
    /// * **「一同狂想」生效后**（场上任一玩家身上有 <see cref="TogetherRhapsodyPower"/>，
    ///   由吟游的多人专属卡「狂潮」挂上）：**只共享狂潮之后的出牌**（2026-10-14 作者拍板）——
    ///
    ///       段数 = 我自己在狂潮**之前**打完的 + 从狂潮那一刻起**全场所有玩家**打完的
    ///
    ///   各人的旧账本互不干扰，狂潮之后大家一同狂想、一起涨。
    ///   ⚠️ 我自己在狂潮之后的出牌**只算进共同账本那一份**，不会被两边各算一次
    ///     （"我自己的"那半段被 `i &lt; anchor` 限死在锚点之前）。
    ///
    /// 锚点 = **第一次**打出「狂潮」的那条历史记录的下标（power 是 Single，之后再打狂潮不改变窗口）；
    /// 理论上找不到锚点时按 0 处理（整场都算共同账本 —— 判据本来就是"power 在，窗口就在"）。
    ///
    /// ⚠️ 必须是 **static**（调用它的 lambda 也不能捕获 this）：引擎会检查委托的 `Target`，
    ///    捕获实例的委托会被拒（卡面预览会崩）。所以只用引擎传进来的 `card` 参数。
    /// ⚠️ 多人安全：读的是 `CombatManager.Instance.History`（两端一致的战斗历史）与战斗状态里的 power，
    ///    不引入任何新随机 → 两端的卡面数字一致。
    /// </summary>
    private static int CountRhapsodyPlays(CardModel card)
    {
        //历史是按时间顺序的，物化一份好按下标切开"狂潮之前 / 之后"。
        var plays = CombatManager.Instance.History.CardPlaysFinished.ToList();

        if (!TogetherRhapsodyPower.IsActiveIn(card.CombatState))
        {
            return plays.Count(entry => entry.CardPlay.Card is Rhapsody && entry.CardPlay.Card.Owner == card.Owner);
        }

        //锚点 = 第一次「狂潮」那条记录的下标（找不到就用 0）。
        int anchor = 0;
        for (int i = 0; i < plays.Count; i++)
        {
            if (plays[i].CardPlay.Card is Groundswell)
            {
                anchor = i;
                break;
            }
        }

        int ownBeforeAnchor = plays
            .Where((entry, i) => i < anchor
                                 && entry.CardPlay.Card is Rhapsody
                                 && entry.CardPlay.Card.Owner == card.Owner)
            .Count();

        int sharedFromAnchor = plays
            .Where((entry, i) => i >= anchor && entry.CardPlay.Card is Rhapsody)
            .Count();

        return ownBeforeAnchor + sharedFromAnchor;
    }

    public Rhapsody()
        : base(7, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is null) return;
        if (CombatState is not { } combatState) return;

        //读段数：此刻本张还没记进 CardPlaysFinished，所以是"打出前"的值。
        int hits = (int)((CalculatedVar)DynamicVars[CalculatedHitsKey]).Calculate(cardPlay.Target);

        //**一条 AttackCommand 承载全部段数**，而不是每段各建一条命令：
        //  引擎的「活力」(`VigorPower.BeforeAttack/ModifyDamageAdditive/AfterAttack`) 是按
        //  **一条攻击命令**记账的 —— `commandToModify` 只认第一条命令，加成本身对这条命令的
        //  所有 hit 生效、打完才扣一次。旧实现每段各 `Execute()` 一次，活力只加到第一段就被扣光，
        //  与"单牌多段攻击"的直觉不符（2026-11-15 玩家反馈）。
        //  `TargetingRandomOpponents` 每 hit 重新快照存活敌人并随机选一个（有人死也不会打空），
        //  随机流仍是 `Rng.CombatTargets`，与逐段手选同一条。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .TargetingRandomOpponents(combatState)
            .Flourish(Motif.Rhapsody, hits)
            .Execute(choiceContext);

        //成长不在这里加：段数是从 History 现算的，本张打出完成后
        //引擎写下 CardPlaysFinished 条目，下一次（以及牌库里所有副本）自然就多一段。
    }

    /// <summary>升级：基础段数 1 → 2（基础伤害仍为 5 点）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.CalculationBase.UpgradeValueBy(UpgradeHits);
    }
}
