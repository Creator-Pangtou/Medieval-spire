using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 突强（Sforzando，乐谱上的 sfz 记号）：**每回合打出的前 Amount 张攻击牌**造成双倍伤害。
/// 由慢板在**打出时**挂上（层数与慢板一致），之后一直挂着；每回合的"前 N 张"由
/// <see cref="ModifyDamageMultiplicative"/> 现算，**不需要每回合重新施放**。
///
/// 实现照搬本体「亡灵契约师」的 <c>LethalityPower</c>（本体的"每回合第一张攻击牌 +X%"）：
/// 不用自己维护每回合计数器，而是数 <c>CombatManager.Instance.History.CardPlaysStarted</c>
/// 里**本回合**已开始打出的攻击牌条数（<c>HappenedThisTurn</c> 天然跨回合重置）。
///
/// 为什么这样能对上玩家的预期（"打出慢板后，当回合的下一张攻击牌就该翻倍"）：
/// 只要这一回合**还没打过攻击牌**，刚挂上的本 power 立刻就让下一张吃满倍率 —— 不用等下个回合。
/// （若打出慢板前本回合已经打过攻击牌，那"本回合前 N 张"的名额已经用掉了，
/// 从**下个回合**起算。这与本体致死性同口径。）
///
/// ⚠️⚠️ 倍率**必须**挂在 power（全场只有一个实例的模型）上，**绝不能挂在卡上**。
/// 这是 2026-09-22「打出慢板后卡死」事故的根因：引擎的乘法钩子是
/// <c>foreach (listener) num *= listener.ModifyDamageMultiplicative(...)</c>，
/// 而 <c>CombatState.IterateHookListeners()</c> 把**牌堆里的每一张牌**都算作监听者 ——
/// 在卡里返回 2m 会被乘 N 次（N = 牌堆里吟游攻击牌的张数），2^96 就超过
/// <c>decimal.MaxValue</c> → OverflowException，且它抛在 deferred 的手牌刷新任务里
/// （<c>NPlayerHand.OnCombatStateChanged</c>）→ 手牌永远不更新 → 卡死。
/// 遗物 / power 这类单实例模型才安全（香囊的"灵魂之眼"、本体的超巨化/致死性都是这么做的）。
///
/// 与本体的两处**刻意差异**：
///  ① 本体致死性是"第一张"（`Amount` 当百分比），我们是"前 Amount 张"（层数即张数，倍率固定 ×2）；
///  ② 我们多一道 `Type == Attack` 的闸：本体只看 `props.IsPoweredAttack()`，
///     而我们要的是"攻击**牌**"，避免技能牌造成的伤害被算进来。
///
/// 多段攻击天然只吃一次：同一张牌的同一次 play 里 <c>CurrentPlayIndex</c> 不变，
/// 每次伤害计算都会看到同一张"本回合第 k 张"，于是每一段都翻倍（与致死性一致）。
/// </summary>
public sealed class SforzandoPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

#if BETA
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => DoublingFor(cardSource, props);
#else
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => DoublingFor(cardSource, props);
#endif

    /// <summary>倍率本体：两个游戏版本共用（只有钩子签名不同，判断逻辑一样）。</summary>
    private decimal DoublingFor(CardModel? cardSource, ValueProp props)
    {
        if (cardSource is null) return 1m;
        if (cardSource.Type != CardType.Attack) return 1m;
        if (Owner is null || cardSource.Owner?.Creature != Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;

        //这张牌此刻躺在 Play 堆 = 正在被打出。重放/复刻（PlayIndex > 0）不算新的一次攻击，
        //不吃倍率（顺带也不会挤占本回合的名额）——与本体致死性同判据。
        bool beingPlayed = cardSource.Pile?.Type == PileType.Play;
        if (beingPlayed && cardSource.CurrentPlayIndex > 0) return 1m;

        //本回合已「开始打出」的攻击牌条数。正在打出的这一张**已经**记进去了，所以要减去它自己，
        //留下的才是"在它之前打过几张"——这个口径预览与结算都能用。
        int startedThisTurn = CombatManager.Instance.History.CardPlaysStarted.Count(entry =>
            entry.HappenedThisTurn(CombatState)
            && entry.CardPlay.Card.Type == CardType.Attack
            && entry.CardPlay.Card.Owner?.Creature == Owner);

        int playedBefore = startedThisTurn - (beingPlayed ? 1 : 0);

        //前 Amount 张翻倍：预览时（牌还在手里，playedBefore = 本回合已打出的张数）
        //只在还没打满时才把卡面数字标成翻倍后的值，与实际结算同口径。
        return playedBefore < Amount ? 2m : 1m;
    }
}
