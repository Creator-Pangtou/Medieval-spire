using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 抽骨（Bone Pull）——1 费攻击，稀有卡。消耗（2026-12-02 作者：由 2 费下调）。
/// 造成 10（15）点伤害。给予失衡。给予 1 层激怒
/// （本体实验体一阶段自带 power：每当有人打出技能牌，拥有激怒的单位获得力量）。
///
/// 消耗走内置关键词（角标由游戏自动排），卡面描述里**不写**「消耗」——
/// 与序幕曲/交响曲等既有消耗牌口径一致。
/// </summary>
public sealed class BonePull : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    /// <summary>
    /// 激怒的悬停**手工拼**，不能用 <c>HoverTipFactory.FromPower&lt;EnragePower&gt;()</c>：
    /// 本体 <c>ENRAGE_POWER.description</c> 把层数**写死成 2**（实验体默认值），
    /// 动态的 smartDescription 只在 mutable 实例上生效——照「急板/报丧」的做法：
    /// 标题借本体「激怒」，说明用本模组自己的键（写明本牌施加的 1 层 → 每次 1 点力量）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ImbalancedPower>(),
        new HoverTip(
            new LocString("powers", "ENRAGE_POWER.title"),
            new LocString("powers", "STS2MOD-BONE_PULL.enrageHint").GetFormattedText())
    ];

    public BonePull()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        //失衡：目标下一次被格挡完全抵消的攻击会使自己眩晕（原版 Bowlbug 机制，层数恒为 1）。
        await PowerCmd.Apply<ImbalancedPower>(choiceContext, target, 1m, Owner.Creature, this);

        //激怒：本体实验体一阶段的 power —— 每当有人打出技能牌，拥有激怒的单位获得 1 点力量。
        await PowerCmd.Apply<EnragePower>(choiceContext, target, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 10→15。
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}
