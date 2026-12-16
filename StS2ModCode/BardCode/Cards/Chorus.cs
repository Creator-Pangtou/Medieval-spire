using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 副歌（Chorus）——X 费技能（稀有）。
/// 升调：获得 X（+1）点力量，2 次。降调：所有敌人失去 X（+1）点力量，2 次。消耗。
///
/// 两个效果**互斥**（升调要求费用比上一张高、降调要求更低），所以实际只会成立一个。
///
/// 「失去力量」就是对本体 <c>StrengthPower</c> 应用**负数**——
/// 本体 Resonance 就是这么写的（<c>Apply&lt;StrengthPower&gt;(ctx, enemy, -1m, ...)</c>）。
/// <c>PowerCmd.Apply</c> 只跳过 0，负数会正常走完结算，敌人力量可以被压到负值
/// （负力量 = 攻击时反而掉伤害，这是本体的既有语义）。
///
/// X 值取 <c>ResolveEnergyXValue()</c>（内部经 <c>Hook.ModifyXValue</c>），
/// 升级的 +1 是一个 0 起步、升级 +1 的 DynamicVar，两者相加才是最终点数。
///
/// X 费牌写法照本体的「穿刺（Skewer）」：<c>HasEnergyCostX</c> + 构造传 0 费。
/// </summary>
public sealed class Chorus : BardCard
{
    /// <summary>升级后追加的点数（基础 0，升级 +1 —— 设计稿里的 `X（+1）`）。</summary>
    private const string BonusKey = "Bonus";

    /// <summary>每次触发结算几遍（设计稿里的"2次"）。升调/降调各自跑这么多遍。</summary>
    private const int Times = 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat, CardKeyword.Exhaust];

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(BonusKey, 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public Chorus()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        //X 点 + 升级加成。X=0 且未升级时是 0，PowerCmd.Apply 会直接跳过（无事发生）。
        int amount = ResolveEnergyXValue() + (int)DynamicVars[BonusKey].BaseValue;

        //升调：自己获得力量（2 次）。
        //两遍写在**同一次触发**里，所以合奏形态是"触发次数 × 2"的乘算关系。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            for (int i = 0; i < Times; i++)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
            }
        });

        //降调：所有敌人失去力量（对本体 StrengthPower 应用负数），同样 2 次。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            for (int i = 0; i < Times; i++)
            {
                foreach (Creature enemy in combatState.HittableEnemies)
                {
                    await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -amount, Owner.Creature, this);
                }
            }
        });
    }

    /// <summary>滑弦强制触发：升调 = 自己力量；降调 = 所有敌人失去力量（各 2 次）。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (CombatState is not { } combatState) return;

        int amount = ResolveEnergyXValue() + (int)DynamicVars[BonusKey].BaseValue;
        if (amount <= 0) return;

        if (keyword == BardKeywords.Upbeat)
        {
            for (int i = 0; i < Times; i++)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
            }
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            for (int i = 0; i < Times; i++)
            {
                foreach (Creature enemy in combatState.HittableEnemies)
                {
                    //强制旋律（滑弦）不是"打出"：对敌减益的 cardSource 传 null（见 MagicStone 守藏同款注释）。
                    await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -amount, Owner.Creature, null);
                }
            }
        }
    }

    /// <summary>升级：X 后面追加 +1（设计稿里的 `X（+1）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[BonusKey].UpgradeValueBy(1m);
    }
}
