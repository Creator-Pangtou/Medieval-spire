using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 叙事曲（Ballad）——3 费攻击（普通）。**乐曲** + 消耗。
/// 造成 2（3）点伤害。升调：敌人失去等同于**未被格挡伤害**的力量。
///
/// 3 费的基础牌里伤害只有 2——因为收益全在升调那一条上：把它打进一具没有格挡的身体，
/// 敌人掉多少血就掉多少力量，是一张"越打越废掉对方"的牌（叙事曲本身就是讲述故事的歌，
/// 打完这一段，对方的力量也被带走了）。
///
/// 【"未被格挡伤害"取哪个数】口径与「渐强」完全一致（那边注释写得更细）：
/// 取 <c>DamageResult.UnblockedDamage</c>，即**敌人实际掉的血**——
/// 不含被格挡的部分，也**不含过量击杀**（<c>OverkillDamage</c> 本来就单独记账，
/// 不在 UnblockedDamage 里，不用再减一次）。
///
/// 「失去力量」就是对本体 <c>StrengthPower</c> 应用**负数**（与副歌、琶音同一写法），
/// 敌人力量可以被压到负值。
/// </summary>
public sealed class Ballad : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, BardKeywords.Upbeat, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public Ballad()
        : base(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (cardPlay.Target is not { } target) return;

        AttackCommand attack = await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //只取 UnblockedDamage（实际掉血，已不含过量）——理由同「渐强」。
        int dealt = attack.Results
            .SelectMany(results => results)
            .Sum(result => result.UnblockedDamage);

        if (dealt <= 0) return;

        //升调：费用比上一张牌更高 → 目标失去等同于实际伤害的力量（负数施加）。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, target, -dealt, owner.Creature, this);
        });
    }

    /// <summary>
    /// 滑弦强制触发：升调 = 目标失去力量。
    /// 没有真正打出叙事曲，拿不到「未被格挡伤害」，这里用**卡面伤害值**近似。
    /// </summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Upbeat) return;
        if (play?.Target is not { } target) return;

        int dealt = DynamicVars.Damage.IntValue;
        if (dealt <= 0) return;

        //强制旋律（滑弦）不是"打出"：对敌减益的 cardSource 传 null（见 MagicStone 守藏同款注释）。
        await PowerCmd.Apply<StrengthPower>(choiceContext, target, -dealt, Owner.Creature, null);
    }

    /// <summary>升级：伤害 2 → 3（力量按实际伤害算，会跟着一起涨）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
