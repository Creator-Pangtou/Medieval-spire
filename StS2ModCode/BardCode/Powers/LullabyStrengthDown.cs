using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 摇篮曲（Lullaby）降调造成的**本回合**减力：给敌人施加负力量，回合结束时自动恢复。
///
/// 复刻原版尖啸（<c>PiercingWail</c>）的 <see cref="TemporaryStrengthPower"/> 机制：
/// 内部施加 <c>StrengthPower</c>、回合末自动恢复、IgnoreNextInstance（负面力量被复制时防重放）、
/// <c>IsPositive=false</c> 的 debuff 语义 —— 所以是"本回合 -N 力量"，不是永久削弱。
/// 本体 14 张牌各自建一个子类（<c>PiercingWailPower</c> / <c>ShacklingPotionPower</c> …），我们照做。
///
/// 展示层与原版 PiercingWailPower 一致——**不覆写** Title/Description/SmartDescription：
/// Title 由基类从 <see cref="OriginModel"/> 取（状态栏显示"摇篮曲"），
/// 描述走原版通用文案（本回合内失去 N 点力量，回合末恢复）。
/// 仅保留图标覆写：模组 power 不指定图标路径会取不到图、显示占位。
/// </summary>
public class LullabyStrengthDown : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<BardLullaby>();

    /// <summary>负力量（debuff），回合结束恢复。</summary>
    protected override bool IsPositive => false;

    public string? CustomPackedIconPath =>
        "res://StS2Mod/images/powers/lullaby_strength_down.png";

    public string? CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/lullaby_strength_down.png";

    public string? CustomBigBetaIconPath => null;
}
