using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Cards;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 延缓（Stall）的临时减力 debuff：给拥有者施加负力量，回合结束时自动恢复。
/// 复刻原版尖啸（PiercingWail）的 TemporaryStrengthPower 机制：内部施加 StrengthPower、
/// 回合末恢复、IgnoreNextInstance（负面力量被复制时的防重放）、IsPositive=false 的 debuff 语义。
///
/// 展示层与原版 PiercingWailPower 保持一致——**不覆写** Title/Description/SmartDescription：
/// Title 由基类从 OriginModel 取，状态栏显示的是来源卡名「延缓」（而不是"无力"这样的独立状态名），
/// 读起来就是"延缓的效果"而非另一条减益；描述走原版通用文案（本回合内失去 N 点力量，回合末恢复）。
/// 仅保留图标覆写：模组 power 不指定图标路径会取不到图、显示占位。
/// </summary>
public class StallStrengthDown : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<Stall>();

    /// <summary>负力量（debuff），回合结束恢复。</summary>
    protected override bool IsPositive => false;

    public string? CustomPackedIconPath =>
        "res://StS2Mod/images/powers/stall_strength_down.png";

    public string? CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/stall_strength_down.png";

    public string? CustomBigBetaIconPath => null;
}
