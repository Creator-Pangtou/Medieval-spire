using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>「动摇」失去荣耀选项的展示 Token（不会真正打出）。</summary>
public sealed class WaverLose : PaladinCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override int MaxUpgradeLevel => 0;

    public override string PortraitPath => "fallen_soul.png".CardImagePath();

    public override string CustomPortraitPath => "fallen_soul.png".BigCardImagePath();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Glory", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    public WaverLose()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }
}
