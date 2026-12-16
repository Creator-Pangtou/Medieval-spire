using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 不动如山（Immovable）——罕见技能，X 费。
/// 获得 X 层荣耀；获得 6（8）点格挡 X 次。
///
/// X 费写法照本体「穿刺」：`HasEnergyCostX => true`、构造传 0 费；
/// X 取 `ResolveEnergyXValue()`（扣费时写好的 CapturedXValue，经过 ModifyXValue 钩子）。
/// 荣耀走 <see cref="GloryHelper.AddAsync"/>，照常受上下限约束。
/// </summary>
public sealed class Immovable : PaladinCard
{
    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    public Immovable()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int x = ResolveEnergyXValue();
        if (x <= 0) return;

        await GloryHelper.AddAsync(choiceContext, owner.Creature, x, owner.Creature, this);

        // 设计稿：获得 6(8) 点格挡 X 次 —— X 次独立结算（每次都吃敏捷/荣耀）。
        for (int i = 0; i < x; i++)
        {
            await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
