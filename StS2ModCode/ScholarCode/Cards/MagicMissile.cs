using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.ScholarArcana.Entry;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔弹术（Magic Missile）——学者的初始攻击（设计稿 2026-11-22）：2 费攻击，法术。
/// 对随机敌人造成 7（9）点伤害 **2 次**（段数标金 = 受智慧影响：1 点智慧 → 3 段）。
///
/// **每一段各自随机选目标**（不是先选一个目标再打两下）——照本体「回旋镖」Ricochet 的
/// `TargetingRandomOpponents`：随机目标在逐段循环**内部**掷（`Rng.CombatTargets`），
/// 所以多段会分散到不同敌人身上，多人两端一致。
///
/// 段数用自定义 <see cref="WisdomHitsVar"/>：合计 = Hits(2) + CalculationExtra(1) × 智慧层数；
/// 卡面 `{CalculatedHits:diff()}` 实时刷新。
/// </summary>
public sealed class MagicMissile : ScholarCard, ITranscendenceCard
{
    /// <summary>
    /// 「起始卡超越」接线：本体遗物**古代之牙（ArchaicTooth）**（欧洛巴斯事件给出的先古遗物）
    /// 会把牌组里的这张初始牌换成 <see cref="MagicDetonation"/>（魔爆术）。
    ///
    /// BaseLib 的 `ArchaicToothTranscendenceUpgradesPatch` 会遍历 ModelDb.AllCards，
    /// 凡实现 <see cref="ITranscendenceCard"/> 的卡自动进映射表，**不需要写 Harmony 补丁**。
    /// 返回 canonical 卡；升级等级由古代之牙那侧继承。
    /// </summary>
    public CardModel GetTranscendenceTransformedCard() => ModelDb.Card<MagicDetonation>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        // CalculationBase 本卡不用（伤害是普通 DamageVar），但 CalculatedVar 的默认取键路径会碰
        // DynamicVars["CalculationBase"]——显式补齐，避免克隆/图鉴初始化时抛 KeyNotFoundException。
        new CalculationBaseVar(0m),
        new DynamicVar("Hits", 2m),
        new CalculationExtraVar(1m),
        new WisdomHitsVar().WithMultiplier(
            (card, _) => card.IsCanonical ? 0m : Math.Max(0m, WisdomOf(card)))
    ];

    public MagicMissile()
        : base(2, CardType.Attack, CardRarity.Basic, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        int hits = (int)((CalculatedVar)DynamicVars["CalculatedHits"]).Calculate(null);
        if (hits <= 0) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .WithAttackerAnim("Attack", 0.15f)
            .OnlyPlayAnimOnce()
            .TargetingRandomOpponents(combatState)
            .WithProjectileEffect(Fx.MagicMissile, Fx.Hit, 0.1f, 0.15f)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>
    /// 段数变量：基础取 <c>Hits</c>（固定 2 段，升级不改），额外部分是每层智慧 +1 段。
    /// 必须单独覆写基础取值——默认的 <c>CalculationBase</c> 是给伤害用的共享值。
    /// </summary>
    private sealed class WisdomHitsVar : CalculatedVar
    {
        public WisdomHitsVar()
            : base("CalculatedHits")
        {
        }

        protected override DynamicVar GetBaseVar()
            => ((CardModel)_owner!).DynamicVars["Hits"];
    }
}
