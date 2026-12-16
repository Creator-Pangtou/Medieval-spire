using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 余音绕梁（Lingering Echo）：每当触发落幕时，获得 1 点能量，**每回合最多触发 7 次**。
///
/// 结构与 <see cref="EighthNotePower"/> 完全一致（同一套"计数器"范式）：
///  · <c>PowerInstanceType.Instanced</c>——打第二张余音绕梁会**再挂一个各数各的实例**，
///    而不是把原来那个叠起来。所以两张牌是两次独立的 7 次机会（最多 14 次/回合）；
///  · 计数放在 <c>InitInternalData()</c> 给的随实例走的 <c>Data</c> 容器里；
///  · <c>DisplayAmount</c> 覆写成**剩余次数**——图标上的数字是"本回合还剩几次"，
///    不是层数（层数在这个设计里没有意义：每次固定回 1 点）；
///  · 计数变化要 <c>InvokeDisplayAmountChanged()</c>，否则图标数字不刷新。
///
/// **每回合开始刷新成 7**（"每回合至多触发 7 次"是每回合的额度，不是一次性总额）——
/// 与八分音符"每次触发后倒计时重新填满"是同一件事。
/// 打出它的**当回合**也能立刻用：实例诞生时计数即为 7（不必等回合开始那一步）。
///
/// 接收广播靠 <see cref="BardPower.OnMelodyTriggered"/>（power 侧广播的现役用户）：
/// 所以场上**任意一张牌**触发落幕都会回调到这里（包括打出余音绕梁自己那一下：
/// 卡牌是先施加 power、再判定自己的落幕，所以它自己的落幕也算一次）。
/// </summary>
public sealed class LingeringEchoPower : BardPower
{
    /// <summary>每回合最多触发几次（每次回 1 点能量）。</summary>
    private const int _triggersPerTurn = 7;

    /// <summary>每次触发回多少能量（固定 1）。</summary>
    private const decimal _energyPerTrigger = 1m;

    /// <summary>随实例走的内部计数（同 EighthNotePower：InitInternalData + GetInternalData）。</summary>
    private class Data
    {
        /// <summary>本回合还剩几次触发机会。</summary>
        public int triggersLeft = _triggersPerTurn;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>打第二张就再挂一个独立计数的实例，不叠到同一个上。</summary>
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>图标上显示**本回合还剩几次**（不是层数）。</summary>
    public override int DisplayAmount => GetInternalData<Data>().triggersLeft;

    protected override object InitInternalData() => new Data();

    /// <summary>回合开始：本回合的额度刷新成 7。</summary>
    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return Task.CompletedTask;

        GetInternalData<Data>().triggersLeft = _triggersPerTurn;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword)
    {
        if (keyword != BardKeywords.Finale) return;

        //Owner 是 Creature，理论上可能是没有 Player 的怪物（虽然这张 power 只会挂在玩家身上）。
        //补个守卫，免得将来被别的效果转嫁到怪物身上时炸掉。
        if (Owner.Player is not { } player) return;

        Data data = GetInternalData<Data>();
        if (data.triggersLeft <= 0) return;   //本回合的 7 次用完了

        data.triggersLeft--;
        InvokeDisplayAmountChanged();

        await PlayerCmd.GainEnergy(_energyPerTrigger, player);
    }
}
