using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 多重演奏（Ostinato）——X 费攻击（罕见）。消耗。
/// **落幕：对所有敌人造成 7（11）点伤害 X 次。**
///
/// X 费牌的写法照本体的「穿刺（Skewer）」：
///  - <c>HasEnergyCostX => true</c> + 构造时传 0 费（CardEnergyCost 会把 Canonical 置 0，靠 CostsX 标志分流）；
///  - 段数取 <c>ResolveEnergyXValue()</c>——它内部是
///    <c>Hook.ModifyXValue(CombatState, this, EnergyCost.CapturedXValue)</c>，
///    所以"改变 X 值"的效果（本体的 ChemicalX 之类）能算进来。
///    <c>CapturedXValue</c> 本身由 <c>SpendResources</c> 在扣费时写好，OnPlay 里读到的就是实际投入。
///
/// X=0 时 `WithHitCount(0)` 不会攻击——本体穿刺也是这个行为。
///
/// ⚠️ **X 费牌的落幕必定成立**：`SpendResources` 必然把所有能量花光，
/// 而 `<see cref="BardCard.IsFinale"/>` 比的是"打出前的剩余能量"与"这次打出的耗能"，
/// 对 X 费牌这两个量恒等（打出前 X → 花光 → 0，还原回去还是 X）。
/// 所以"落幕："这几个字在这张牌上是**恒触发**的，真正的意义是接上
/// 余音绕梁（回能量）、休止符（回手）那套「落幕联动」。
///
/// 它**不带回声**，所以不会被 X=0 无限循环的问题波及；费用保底对 X 费牌也不生效
/// （三条算费用的路径都在 CostsX 处提前分流），这条牌完全走本体的 X 费语义。
/// </summary>
public sealed class Ostinato : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Finale, CardKeyword.Exhaust];

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    public Ostinato()
        : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay)
                .WithHitCount(ResolveEnergyXValue())
                .TargetingAllOpponents(combatState)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        });
    }

    /// <summary>滑弦强制触发：落幕 = 按当前 X 对所有敌人造成伤害。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;
        if (play is not { } cardPlay) return;
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(ResolveEnergyXValue())
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
