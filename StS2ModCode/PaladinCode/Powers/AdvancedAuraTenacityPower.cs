using System.Collections.Generic;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 高阶光环的「**1 回合内**获得 2（3）点韧性」借条。
/// 逻辑复用 <see cref="OneTurnTenacityPower"/>（撑过敌方回合、下回合开始扣回），
/// 使用高阶光环的来源牌和独立图标。
/// </summary>
public sealed class AdvancedAuraTenacityPower : OneTurnTenacityPower
{
    public override AbstractModel OriginModel => ModelDb.Card<AdvancedAura>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<AdvancedAura>(),
        HoverTipFactory.FromPower<TenacityPower>()
    ];

    public override string CustomPackedIconPath =>
        "advanced_aura_tenacity_power.png".PowerImagePath();

    public override string CustomBigIconPath =>
        "advanced_aura_tenacity_power.png".BigPowerImagePath();
}
