using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;

namespace TrainerMod.Content.Powers;

/// <summary>
/// 亢奋：这只野兽每次执行指令时，**多执行一次**（层数 = 额外次数）。
///
/// 执行器在 <see cref="Systems.BeastCommands.ExecuteSlot"/> 里把次数算成
/// 1 + 重放次数 + 亢奋层数。
/// </summary>
public sealed class FervorPower : TrainerPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

}
