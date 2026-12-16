using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 反拍（Offbeat）的**本回合**减力：给敌人施加负力量，回合结束时自动恢复。
///
/// 复刻原版尖啸（<c>PiercingWail</c>）的 <see cref="TemporaryStrengthPower"/> 机制：
/// 内部施加 <c>StrengthPower</c>、回合末自动恢复、IgnoreNextInstance（负面力量被复制时防重放）、
/// <c>IsPositive=false</c> 的 debuff 语义 —— 所以是"本回合 -2 力量"，不是永久削弱。
/// 与摇篮曲的 <see cref="LullabyStrengthDown"/>、延缓的
/// <see cref="StS2Mod.StS2ModCode.Powers.StallStrengthDown"/> 完全同构，
/// 只是来源不同——本体 14 张牌也各自建一个子类（<c>PiercingWailPower</c> / <c>ShacklingPotionPower</c> …）。
///
/// 为什么要**另建一个类**而不是复用延缓那个：Title 由基类从 <see cref="OriginModel"/> 取，
/// 复用的话状态栏会把这条减益标成「延缓」，与实际来源不符。
///
/// 展示层与原版 PiercingWailPower 一致——**不覆写** Title/Description/SmartDescription，
/// 描述走原版通用文案（本回合内失去 N 点力量，回合末恢复）。
/// 仅保留图标覆写：模组 power 不指定图标路径会取不到图、显示占位。
///
/// ⚠️ **图标暂时借用延缓的** `stall_strength_down.png`（同为"本回合失去力量"，语义一致）。
/// 反拍自己的专属图还没有；有源图丢进 arts/ 就能换（改下面两行路径即可）。
/// </summary>
public class OffbeatStrengthDown : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<Offbeat>();

    /// <summary>负力量（debuff），回合结束恢复。</summary>
    protected override bool IsPositive => false;

    public string? CustomPackedIconPath =>
        "res://StS2Mod/images/powers/stall_strength_down.png";

    public string? CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/stall_strength_down.png";

    public string? CustomBigBetaIconPath => null;
}
