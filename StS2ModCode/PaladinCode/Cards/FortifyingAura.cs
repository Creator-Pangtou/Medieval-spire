using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 强固光环（Fortifying Aura）——普通技能：2 费，光环。
/// 光环效果：获得 7（9）点格挡；格挡在触发时正常结算（吃当前敏捷/荣耀）。
/// </summary>
public sealed class FortifyingAura : PaladinAuraCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 格挡下调 1 点（7 → 6，升级仍 +2）。
        new BlockVar(6m, ValueProp.Move)
    ];

    public FortifyingAura()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        // 实时结算：敏捷由 GainBlock 自动吃，荣耀由 AuraBlockDepth 标记识别。
        await GainAuraBlock(DynamicVars.Block.BaseValue);
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(2m);
}
