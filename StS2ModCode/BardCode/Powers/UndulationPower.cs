using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;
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
/// ⚠️ 这是本工程唯一订阅游戏事件的地方，原因：**本体没有「获得能量后」的异步钩子**。
/// 能量侧只有 `AfterEnergySpent`（花费）和 `AfterEnergyReset`（回合重置）可覆写，
/// 而本卡需要覆盖「获得」那一侧，只能订阅 `PlayerCombatState.EnergyChanged`。
/// 事件是**同步**的，没法在这里 await，加格挡只能 fire-and-forget（见 OnEnergyChanged 注释）。
///
/// 订阅/退订的三处（缺一不可）：
///  1. `AfterApplied` —— 首次挂上时订阅（叠加层数不会重复调用，所以一个实例只订一次）
///  2. `AfterRemoved` —— 正常移除时退订
///  3. `AfterCombatEnd` —— **必须**补这一次：战斗结束走的是
///     `Creature.RemoveAllPowersInternalExcept()`，它明确跳过 `AfterRemoved`，
///     只靠前两处会让订阅挂到已废弃的 PlayerCombatState 上。
/// </summary>
public sealed class UndulationPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：打第二张叠加层数，于是每次能量变化获得的格挡翻倍。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>当前已订阅的战斗状态。退订要靠它——届时 Owner.PlayerCombatState 可能已经换成新的实例了。</summary>
    private PlayerCombatState? _subscribed;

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
        _subscribed = state;
        state.EnergyChanged += OnEnergyChanged;
    }

    private void Unsubscribe()
    {
        if (_subscribed is null) return;

        _subscribed.EnergyChanged -= OnEnergyChanged;
        _subscribed = null;
    }

    /// <summary>
    /// ⚠️ 事件是**同步**的，这里不能 await。加格挡是异步命令，只能 fire-and-forget。
    ///
    /// 之所以可以接受：`EnergyChanged` 只在游戏逻辑里改能量时触发（setter 是唯一入口），
    /// 预览/UI 不会改能量，所以事件在所有客户端上于**同一逻辑点**、以**相同速度**发出，
    /// 发射出去的任务也会在两端同样地排队。这里也刻意不做任何随机与玩家选择。
    /// </summary>
    private void OnEnergyChanged(int oldEnergy, int newEnergy)
    {
        if (Owner.Player is null) return;

        TaskHelper.RunSafely(GainBlockAsync());
    }

    /// <summary>
    /// 加格挡。
    ///
    /// ⚠️ ValueProp 必须带 **Unpowered**：DexterityPower / FrailPower / MultiplayerScalingModel
    /// 都靠 `props.IsPoweredCardOrMonsterMoveBlock()` 决定要不要介入，而它的实现是
    /// `HasFlag(Move) &amp;&amp; !HasFlag(Unpowered)`。本牌的格挡来自 **power**（不是卡牌），
    /// 语义上就该是 Unpowered —— 漏掉它会让敏捷增幅、虚弱衰减、多人缩放全部错误地作用上来。
    /// （`ValueProp.Unpowered` 的文档原文：*Damage from relics, potions, and powers*。）
    /// </summary>
    private async Task GainBlockAsync()
    {
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Move | ValueProp.Unpowered, null);
    }
}
