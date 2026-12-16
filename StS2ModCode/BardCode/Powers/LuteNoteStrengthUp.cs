using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 琴音+ 的「**在本回合**获得 1 点力量」：临时增益，回合结束自动恢复。
///
/// 就是本体 <see cref="TemporaryStrengthPower"/> 的**正向**分支（本体的灵活药剂
/// <c>FlexPotionPower</c>、攻击准备 <c>SetupStrikePower</c> 都是这个家族）——
/// 所以这里 <c>IsPositive</c> 保持默认的 <c>true</c>（apply 时内部加**正**力量），
/// 与「<see cref="LullabyStrengthDown"/>」正好是同一套机制的两个方向。
///
/// 展示层与那两个同款：**不覆写** Title/Description —— Title 由基类从
/// <see cref="OriginModel"/> 取（状态栏显示「琴音」），描述走原版通用文案
/// （本回合内获得 N 点力量，回合末恢复）。只覆写图标路径（否则取不到图显示占位）。
/// </summary>
public class LuteNoteStrengthUp : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<LuteNote>();

    public string? CustomPackedIconPath =>
        "res://StS2Mod/images/powers/lute_note_strength_up.png";

    public string? CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/lute_note_strength_up.png";

    public string? CustomBigBetaIconPath => null;
}
