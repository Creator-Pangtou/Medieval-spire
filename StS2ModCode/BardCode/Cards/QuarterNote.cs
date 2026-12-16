using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 四分音符（Quarter Note）——2 费技能（普通）。
/// 获得 2（3）点格挡 4 次。
///
/// 四次是四次**独立**的获取（不是"6 点格挡"一口气给），所以韵律会加成到每一段上，
/// 将来若有"每次获得格挡"的联动也会各触发一次——与「音波」的写法一致。
/// </summary>
public sealed class QuarterNote : BardCard
{
    /// <summary>段数固定 4，不随升级变化。</summary>
    private const int Times = 4;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(2m, ValueProp.Move)
    ];

    public QuarterNote()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        for (int i = 0; i < Times; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    /// <summary>升级：每段 2 → 3 点格挡（共 8 → 12）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
