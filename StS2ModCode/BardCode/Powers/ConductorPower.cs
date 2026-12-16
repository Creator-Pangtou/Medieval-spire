using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 指挥（Conductor）：本场战斗中，你的**琴音**额外具有"抽 X 张牌"，
/// X = 本 power 的层数（打出几张指挥就是几）。
///
/// 纯标记 power，自己不带任何钩子——实际效果写在 <see cref="Cards.LuteNote"/> 的 OnPlay 里
/// （打出琴音时按层数抽牌），卡面那行说明由
/// <see cref="Patches.ConductorNoteTextPatch"/> 补。
///
/// **可叠加**（<c>PowerStackType.Counter</c>，2026-10-30 由 Single 改）：
/// 层数 = 打出的指挥张数；琴音卡面显示的是一行"抽 X 张牌"（不是 X 行"抽一张牌"）。
/// </summary>
public sealed class ConductorPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 打出的指挥张数（琴音按层数抽牌）——见类注释。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;
}
