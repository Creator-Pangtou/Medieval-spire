using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Cards;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 高阶光环的「**在本回合**获得 2（3）点力量」借条。
///
/// 复用本体 <see cref="TemporaryStrengthPower"/> 的正面分支（灵活药剂 / 攻击准备同家族）：
/// 真数值加在 <see cref="StrengthPower"/> 上，回合结束自动扣回。
/// 只覆写来源牌（状态栏标题显示「高阶光环」）与图标。
/// </summary>
public class AdvancedAuraStrengthPower : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<AdvancedAura>();

    public string? CustomPackedIconPath => "res://StS2Mod/images/powers/advanced_aura_strength_power.png";

    public string? CustomBigIconPath => "res://StS2Mod/images/powers/big/advanced_aura_strength_power.png";

    public string? CustomBigBetaIconPath => null;
}
