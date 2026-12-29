using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 跌宕起伏（Undulation）：每当剩余能量变化时，获得 Amount 点格挡。
///
/// 「变化」按**事件次数**计，不按能量点数计——所以一张 1 费、回 2 能量的牌会触发两次
/// （先 LoseEnergy(1) 一次，再 GainEnergy(2) 一次；GainEnergy(2) 只发一个 delta=+2 的事件，不拆成两个 +1）。
///
/// EnergyChanged 是同步事件，只记录变化瞬间的层数。由能量命令、出牌扣费或回合重置等待结算。
/// </summary>
public sealed class UndulationPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：打第二张叠加层数，于是每次能量变化获得的格挡翻倍。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>当前已订阅的战斗状态。退订要靠它——届时 Owner.PlayerCombatState 可能已经换成新的实例了。</summary>
    private PlayerCombatState? _subscribed;
    private Queue<int>? _pending;
    private bool _draining;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Subscribe();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        Unsubscribe();
        return Task.CompletedTask;
    }

    /// <summary>兜底退订——战斗结束不走 AfterRemoved（见类注释）。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        Unsubscribe();
        return Task.CompletedTask;
    }

    /// <summary>只订阅**自己**玩家的战斗状态（多人时每名玩家的 state 是独立实例，天然隔离）。</summary>
    private void Subscribe()
    {
        if (Owner.Player?.PlayerCombatState is not { } state) return;
        if (ReferenceEquals(_subscribed, state)) return;

        Unsubscribe();
        _pending = new Queue<int>();
        _subscribed = state;
        state.EnergyChanged += OnEnergyChanged;
    }

    private void Unsubscribe()
    {
        if (_subscribed is null) return;

        _subscribed.EnergyChanged -= OnEnergyChanged;
        _subscribed = null;
        _pending = null;
    }

    private void OnEnergyChanged(int oldEnergy, int newEnergy)
    {
        if (oldEnergy != newEnergy) _pending?.Enqueue(Amount);
    }

    // CardModel.SpendEnergy and CombatManager.SetupPlayerTurn bypass PlayerCmd.
    public override Task AfterEnergySpent(CardModel card, int amount) =>
        card.Owner == Owner.Player ? Drain() : Task.CompletedTask;

    public override Task AfterEnergyReset(Player player) =>
        player == Owner.Player ? Drain() : Task.CompletedTask;

    internal static Task Settle(Player player) =>
        player.Creature.GetPower<UndulationPower>()?.Drain() ?? Task.CompletedTask;

    internal async Task Drain()
    {
        // A block hook can itself change energy. The outer loop owns those new entries,
        // so the nested energy command must never wait on its own caller.
        if (_draining || _pending is not { Count: > 0 } queue) return;
        _draining = true;
        try
        {
            while (ReferenceEquals(queue, _pending) && queue.TryDequeue(out int stacks))
                await CreatureCmd.GainBlock(Owner, stacks, ValueProp.Move | ValueProp.Unpowered, null, fast: true);
        }
        finally
        {
            _draining = false;
        }
    }
}
