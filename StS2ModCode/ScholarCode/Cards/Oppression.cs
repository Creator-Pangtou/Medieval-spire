using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 精神压迫（Oppression）——罕见技能：1 费（2026-11-24 重新设计后回归，稀有度从普通升为罕见）。
/// **获得 5（8）点格挡。所有敌人在本回合受到的来自法术牌的伤害增加 50%。**
///
/// 减益施加在敌人身上（<see cref="OppressionPower"/>）：**法术版易伤**——
/// 固定 +50%（与层数无关），**层数 = 回合数**，重复施加叠回合数（作者 2026-11-25 口径）。
/// 判据是"伤害的 `cardSource` 是带法术词条的牌"——包括法术牌的守藏伤害、
/// 以及附加法球这类法术能力牌造成的伤害（其 power 已把打出的法术牌作为 cardSource 传入）。
/// </summary>
public sealed class Oppression : ScholarCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    public Oppression()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        foreach (Creature enemy in state.HittableEnemies)
        {
            if (!enemy.IsAlive) continue;

            //叠回合数（易伤口径），不是叠伤害百分比。
            await PowerCmd.Apply<OppressionPower>(
                choiceContext, enemy, OppressionPower.TurnsPerPlay, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(3m);
}
