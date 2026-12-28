using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Content.Powers;

/// <summary>
/// 野兽身上的"指令栏"载体。**每个被唤醒的野兽身上都会挂一个**，它同时承担三件事：
///  1. 记录单一指令、本能与行动门槛；
///  2. 保存栏位内容（`InternalData`，每只野兽各自一份）；
///  3. 野兽死亡时把栏位里的指令牌还回手牌。
///
/// ## 为什么状态放 power 而不是静态字典
///  · 生命周期自动：野兽死亡 → power 随之移除，不用手工 `Forget`；
///  · 写入点天然在确定性逻辑里（`OnPlay` / 钩子），不会出现"只有本机写了一次"的分叉；
///  · 旧实现用 `Dictionary&lt;Creature, slot[]&gt;` + 补间定时器搬牌，那才是真正的分叉源。
///
/// ⚠️ **`InternalData` 不进存档、也不进联机整包**（原版 `NetFullCombatState` 对 power 只同步 id+amount）。
/// 正常联机没问题（两端跑同一段确定性代码），战斗也不会中途存档；但若将来出现"战斗内重连/恢复"，
/// 栏位内容会丢。这是当前 API 下无解的，写在这里免得以后有人当成 bug 查。
/// </summary>
public abstract class BeastCommandPower : TrainerPower
{
    /// <summary>一个栏位装的东西。实体牌仍在 <see cref="Content.Piles.CommandPile"/> 里，这里只记引用与还原信息。</summary>
    public sealed class Slot
    {
        /// <summary>牌堆里的那张实体牌（回手/消耗时用）。</summary>
        public CardModel? LiveCard;

        /// <summary>用来造"执行副本"的模型 id。</summary>
        public ModelId CardId = ModelId.none;

        public bool IsEmpty => CardId == ModelId.none;

        // 只记录本栏位实际添加的部分。离槽时不能清掉原牌自带的重放或消耗。
        private int _headReplay;
        internal void SetHeadReplay(int count)
        {
            if (LiveCard is not { } card || _headReplay == count) return;
            card.BaseReplayCount = Math.Max(0, card.BaseReplayCount + count - _headReplay);
            _headReplay = count;
        }

        private bool _hawkReplay;
        private bool _hawkExhaust;

        internal void AttachHawk()
        {
            if (_hawkReplay || LiveCard is not { } card) return;
            _hawkReplay = true;
            card.BaseReplayCount += 1;
            _hawkExhaust = !card.Keywords.Contains(CardKeyword.Exhaust);
            if (_hawkExhaust) card.AddKeyword(CardKeyword.Exhaust);
        }

        internal void DetachBonuses()
        {
            SetHeadReplay(0);
            if (!_hawkReplay || LiveCard is not { } card) return;
            _hawkReplay = false;
            card.BaseReplayCount = Math.Max(0, card.BaseReplayCount - 1);
            if (_hawkExhaust) card.RemoveKeyword(CardKeyword.Exhaust);
            _hawkExhaust = false;
        }
    }

    private sealed class State
    {
        public Slot?[] Slots = Array.Empty<Slot?>();

        /// <summary>内容版本号，给 UI 轮询用（不参与任何游戏判定）。</summary>
        public int Version;
    }

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数恒为 1，不显示数字。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldPlayVfx => false;

    /// <summary>
    /// 显示在状态栏：每只野兽身上挂**自己的**那一个（狼/鹰/熊各一种），
    /// 图标与描述就是设计稿里该野兽的条目。头顶的指令栏是另一套 UI，两者都要有。
    /// </summary>
    protected override bool IsVisibleInternal => true;

    protected override object? InitInternalData() => new State();

    private State S => GetInternalData<State>();

    public int SlotCount => 1;
    private FormationPower? Position { get; set; }
    internal int Rank => Position?.Rank ?? 0;
    internal bool Enhanced => Position?.Enhanced ?? false;
    internal bool Inherited { get; private set; }
    internal bool HasTrait<T>() where T : BeastCommandPower =>
        this is T || (this is VultureCommandPower && IsMutable && Owner?.Powers.Any(p => p is T) == true);

    // MutableClone resets the slot array. A copied trait never becomes a second command bar.
    internal void AsInheritedTrait()
    {
        Inherited = true;
        Position = null;
        Instinct = 0;
        Threshold = DefaultThreshold;
    }

    internal virtual bool HasRank(int rank) => Rank == rank;
    private int HeadReplay => HasTrait<ThreeHeadsPower>() ? 2 : HasTrait<TwoHeadsPower>() ? 1 : 0;

    // A stage change keeps the same command card without another delivery or opening bonus.
    protected void TransferCommandStateTo(BeastCommandPower next)
    {
        next.Position = Position;
        next.Instinct = Instinct;
        next.Threshold = Threshold;
        next.S.Slots = S.Slots;
        S.Slots = Array.Empty<Slot?>();
        next.RefreshHeadReplay();
    }

    internal void RefreshHeadReplay()
    {
        Peek(0)?.SetHeadReplay(HeadReplay);
        S.Version++;
    }

    internal void ApplyHawkToCurrentCommand()
    {
        Peek(0)?.AttachHawk();
        S.Version++;
    }
    internal void AssignRank(FormationPower position)
    {
        if (Position != null) return;
        Position = position;
        Instinct += position.StartingInstinct;
        if (this is BoarCommandPower) Instinct += 8;
        S.Version++;
    }

    public int Instinct { get; internal set; }

    public override Task AfterSideTurnEnd(PlayerChoiceContext ctx, CombatSide side,
        System.Collections.Generic.IEnumerable<Creature> participants)
    {
        // Pets may be absent from the native turn roster. Only the main command power
        // forwards the missing tick, leaving permanent Shrink and removal to the game.
        if (Inherited || side != CombatSide.Player || Owner.PetOwner is not { } player ||
            !Owner.IsAlive || Owner.GetPower<ShrinkPower>() is not { } shrink ||
            !participants.Contains(player.Creature) || participants.Contains(Owner))
            return Task.CompletedTask;

        return shrink.AfterSideTurnEnd(ctx, side, [Owner]);
    }

    internal const int DefaultThreshold = 3;
    public virtual int Threshold { get; internal set; } = DefaultThreshold;
    internal bool TrySpend()
    {
        if (Instinct < Threshold) return false;
        Instinct -= Threshold;
        return true;
    }

    protected override System.Collections.Generic.IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.InstinctFor(Inherited
            ? Systems.BeastCommands.GetCommandPower(Owner)?.Threshold ?? DefaultThreshold
            : Threshold), TrainerHoverTips.Beasts];

    public int Version => S.Version;

    internal void RefreshCard(Slot slot)
    {
        if (ReferenceEquals(Peek(0), slot)) S.Version++;
    }

    /// <summary>只读读取（UI 可用，不会改变状态）。</summary>
    public Slot? Peek(int index)
    {
        var slots = S.Slots;
        return index >= 0 && index < slots.Length ? slots[index] : null;
    }

    /// <summary>当前数组长度（UI 用；可能落后于 <see cref="SlotCount"/> 一格，直到确定性逻辑对齐它）。</summary>
    public int PeekCount() => S.Slots.Length;

    /// <summary>
    /// 读取并确保数组长度与当前栏位数一致。**只能在确定性游戏逻辑里调用**
    /// （交付、执行、power 施加钩子），UI 一律用 <see cref="Peek"/>。
    /// </summary>
    public Slot? Get(int index)
    {
        EnsureSize();
        return Peek(index);
    }

    public void Set(int index, Slot? slot)
    {
        EnsureSize();
        var slots = S.Slots;
        if (index < 0 || index >= slots.Length) return;
        slots[index]?.DetachBonuses();
        slots[index] = slot;
        slot?.SetHeadReplay(HeadReplay);
        if (HasTrait<HawkCommandPower>()) slot?.AttachHawk();
        S.Version++;
    }

    /// <summary>把数组对齐到当前栏位数：多出来的格子补 null，缩掉的格子里的牌已经在调用方处理好。</summary>
    public void EnsureSize()
    {
        int want = SlotCount;
        if (want == S.Slots.Length) return;

        var old = S.Slots;
        var fresh = new Slot?[want];
        int copy = Math.Min(old.Length, want);
        for (int i = copy; i < old.Length; i++) old[i]?.DetachBonuses();
        Array.Copy(old, fresh, copy);
        S.Slots = fresh;
        S.Version++;
    }

    /// <summary>所有非空栏位（顺序与格子一致）。</summary>
    public Slot?[] Snapshot()
    {
        var slots = S.Slots;
        var copy = new Slot?[slots.Length];
        Array.Copy(slots, copy, slots.Length);
        return copy;
    }

    /// <summary>清空某个栏位（不搬牌；搬牌由调用方 await <c>CardPileCmd</c> 完成）。</summary>
    public Slot? Take(int index)
    {
        EnsureSize();
        var slots = S.Slots;
        if (index < 0 || index >= slots.Length) return null;
        var slot = slots[index];
        slots[index] = null;
        slot?.DetachBonuses();
        S.Version++;
        return slot;
    }

    /// <summary>
    /// 野兽死亡：把栏位里的指令牌全部还回手牌。
    /// 用 <c>AfterDeath</c> 而不是 `BeforeDeath` —— 后者触发时血量已归零，牌堆/手牌操作容易半途而废。
    /// </summary>
    internal virtual async Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        if (Inherited || creature != Owner || wasRemovalPrevented) return;
        await Systems.BeastCommands.ReturnAllCommands(choiceContext, this);
    }
}
