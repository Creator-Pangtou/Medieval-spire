using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Vfx;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 天神形态的状态载体（可见，Counter，可叠加）。
///
/// 每个玩家回合内，允许 <see cref="PowerModel.Amount"/> 次**攻击牌打出**在造成伤害时
/// 为拥有者提供等量格挡。计数按 **CardPlay（一次打出）**：
///   · 多段攻击 / 同一次打出的每一段伤害共用同一个 CardPlay → 继续累计格挡，只占 1 个名额；
///   · 同一张牌被再次打出（还击自动打出、重放）→ 新的 CardPlay，算新的一张牌
///     （2026-11-12 作者口径：三段连击触发三次还击，只有第一次还击该给格挡）。
/// 伤害口径照本体「拳斗」（`TotalDamage + OverkillDamage`）。
/// 回合开始（拥有者参与的 BeforeSideTurnStart）清空本回合的计数。
///
/// ## 怎么区分「出牌造成的伤害」和「光环触发造成的伤害」
///
/// 光环牌（PaladinAuraCard）的「打出即触发一次」也是在**这张牌正在被打出**时
/// 用 <c>DealAuraDamage(cardSource = 这张光环牌)</c> 结算的——光看 cardSource 或光环关键词
/// 分不出「正在出牌」还是「躺在光环堆里被动触发」。所以照本体 AfterimagePower /
/// MonologuePower 的「本次出牌」口径：<see cref="BeforeCardPlayed"/> 进活动集合、
/// <see cref="AfterCardPlayedLate"/> 出集合，只有这张牌**正在被打出**时的伤害才参与：
///   · 光环牌打出（选伤害选项）→ 这次光环伤害算这张攻击牌的伤害，获得等量格挡并占 1 个名额；
///   · 光环牌打出（选格挡选项，没有伤害）→ 不占名额，下一张攻击牌正常给格挡；
///   · 光环堆里回合开始的触发不经过 BeforeCardPlayed → 永远不参与；
///   · 重放（PlayIndex &gt; 0）每个 PlayIndex 都会走 BeforeCardPlayed，是独立的 CardPlay。
/// 0 伤害的结算（虚弱/负力量压到 0）不占名额；完全被格挡仍然 TotalDamage &gt; 0，照「拳斗」口径给格挡。
/// </summary>
public sealed class DivineFormPower : PaladinPower
{
    /// <summary>本回合已经占用名额的**出牌**（CardPlay，引用相等）。</summary>
    private HashSet<CardPlay> _countedThisTurn = new(ReferenceEqualityComparer.Instance);

    /// <summary>本回合已经被判定"名额不足"的出牌：它后续的每段伤害都不再尝试占名额。</summary>
    private HashSet<CardPlay> _rejectedThisTurn = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// 正在被打出的攻击牌 → 这次打出对应的 CardPlay。
    /// BeforeCardPlayed 进、AfterCardPlayedLate 出。用引用相等：同名牌的不同副本互不影响。
    /// </summary>
    private Dictionary<CardModel, CardPlay> _activePlays = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// ⚠️ 必须重置这三个集合：本体 <c>MutableClone</c> 走 <c>MemberwiseClone</c>，
    /// 引用类型字段是**浅拷贝**，而 <c>PowerModel.DeepCloneFields</c> 只深拷贝 DynamicVars。
    /// 不重置的话，所有 DivineFormPower 副本（含跨战斗、跨玩家）共享同一份计数：
    /// 新战斗第一回合刚打出天神形态，第一张攻击牌就会读到上一场残留的"已用名额"而不给格挡
    /// （2026-11-12 实机日志确认：新战斗首个 DivineFury 直接 counted=1/1）。
    /// </summary>
    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _countedThisTurn = new(ReferenceEqualityComparer.Instance);
        _rejectedThisTurn = new(ReferenceEqualityComparer.Instance);
        _activePlays = new(ReferenceEqualityComparer.Instance);
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>本回合剩余可用的攻击牌名额；金翼据此在金色/暗淡之间切换。</summary>
    public int RemainingUsesThisTurn => Math.Max(0, (int)Amount - _countedThisTurn.Count);

    public bool HasUsesThisTurn => RemainingUsesThisTurn > 0;

    /// <summary>天神形态的常驻金翼（每个客户端各自创建，状态由本 power 的计数决定）。</summary>
    private DivineWingsVfx? _wings;

    /// <summary>
    /// 天神形态第一次落到身上时清一次计数：即使克隆共享集合的旧问题复发、
    /// 或这张能力是在一回合的中途才打出的，也保证从干净状态开始计数。
    /// 第二次打出会走 <c>ModifyAmount</c> 叠层，不经过这里，不会清掉本回合已用名额。
    /// </summary>
    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _countedThisTurn.Clear();
        _rejectedThisTurn.Clear();
        _activePlays.Clear();
        _wings = DivineWingsVfx.TryCreate(this);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _wings?.Stop();
        _wings = null;
        return Task.CompletedTask;
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
        {
            _countedThisTurn.Clear();
            _rejectedThisTurn.Clear();
            // 兜底：击杀结算之类可能不走 AfterCardPlayed，残留项在这里清掉。
            _activePlays.Clear();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 记录「正在被打出」的攻击牌。手动/自动/重放的每个 PlayIndex 都会经过这里，
    /// 且一定早于 OnPlay（光环牌的「打出即触发」就发生在 OnPlay 里）。
    /// 只记自己的牌：联机时别的玩家出牌也会分发到本 power。
    /// （不要用 CardPlay.Player —— 0.107 没有这个字段。）
    /// </summary>
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner) return Task.CompletedTask;
        if (cardPlay.Card.Type != CardType.Attack) return Task.CompletedTask;

        _activePlays[cardPlay.Card] = cardPlay;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 出牌结束（晚一轮）再移出活动集合：AfterCardPlayed 分两轮分发，
    /// 「神授之术」这类通用光环在本轮 AfterCardPlayed 里触发，晚一轮移除才能覆盖到它。
    /// </summary>
    public override Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _activePlays.Remove(cardPlay.Card);
        return Task.CompletedTask;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != Owner) return;
        if (cardSource is not { Type: CardType.Attack } card) return;
        if (!props.IsPoweredAttack()) return;

        // 只认「这张牌正在被打出」期间造成的伤害（光环堆回合开始的触发不在此列）。
        if (!_activePlays.TryGetValue(card, out CardPlay? play)) return;

        int dealt = result.TotalDamage + result.OverkillDamage;
        MainFile.Logger.Info(
            $"[DivineForm] {card.Id.Entry} play={play.PlayIndex} pile={card.Pile?.Type} " +
            $"dealt={dealt} counted={_countedThisTurn.Count}/{Amount}");

        // 0 伤害不占名额（虚弱/负力量压到 0 的攻击不该白吃掉一次）。
        if (dealt <= 0) return;

        bool granted;
        if (_countedThisTurn.Contains(play))
        {
            // 同一次打出的后续伤害（多段攻击）：继续累计格挡，不再占名额。
            granted = true;
        }
        else if (_rejectedThisTurn.Contains(play))
        {
            granted = false;
        }
        else if (_countedThisTurn.Count >= Amount)
        {
            _rejectedThisTurn.Add(play);
            granted = false;
        }
        else
        {
            _countedThisTurn.Add(play);
            granted = true;
        }

        if (!granted) return;

        await CreatureCmd.GainBlock(Owner, dealt, ValueProp.Move, null);
    }
}
