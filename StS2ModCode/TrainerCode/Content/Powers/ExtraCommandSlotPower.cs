using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace TrainerMod.Content.Powers;

/// <summary>
/// 「扩充指令栏」：层数 = 额外增加的栏位数。
///
/// 目前**没有卡牌发放它**，它是为"以后有卡牌可以增加野兽的指令栏"预留的扩展点：
/// 挂上它之后，<see cref="Monsters.BeastModel.CommandSlotCount"/> 会自动变大，
/// 头顶的指令栏（每帧重算宽度与位置）与 store（执行入口对齐长度）都会自动跟上。
/// </summary>
public sealed class ExtraCommandSlotPower : TrainerPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldPlayVfx => false;

    protected override bool IsVisibleInternal => false;
}
