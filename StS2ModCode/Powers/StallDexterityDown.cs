using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Cards;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 临时减敏 debuff（镜像 StallStrengthDown）：给拥有者施加负敏捷，回合结束时自动恢复。
/// 游戏只有正向 TemporaryDexterityPower 与 DOWN 模板文案（无具象减敏类），故自建。
/// OriginModel 复用延缓卡（与 StallStrengthDown 同源文案，描述指向 TEMPORARY_DEXTERITY_DOWN）。
/// </summary>
public class StallDexterityDown : TemporaryDexterityPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<Stall>();

    /// <summary>负敏捷（debuff），回合结束恢复。</summary>
    protected override bool IsPositive => false;

    public string? CustomPackedIconPath => "res://StS2Mod/images/powers/stall_dexterity_down.png";
    public string? CustomBigIconPath => "res://StS2Mod/images/powers/big/stall_dexterity_down.png";
    public string? CustomBigBetaIconPath => null;
}
