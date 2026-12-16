using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 赞颂曲（Hymn）——5 费攻击（稀有）。**乐曲**（抽到时自动打出）。
/// 对所有敌人造成 0（1）点伤害 5 次。抽 1 张牌。
///
/// 基础伤害**就是 0**——这张牌本身不造成伤害，它的价值在于**五段独立命中**，
/// 每一段都会各自吃到活力/力量的加法加成（和活力对多段攻击的行为一致）。
/// 所以它是"活力载体"：配合「进行曲」「变奏曲」「琴音」那套活力来源才有伤害。
/// 升级只是把基础伤害从 0 提到 1，对每段加成没有影响。
///
/// 0 点伤害是合法的：`AttackCommand` 直接存值，只有 -1 才是"由 CalculatedDamageVar 计算"
/// 的哨兵值，所以 0 会被当作正常伤害走完整段结算，不会被跳过。
/// </summary>
public sealed class Anthem : BardCard
{
    /// <summary>命中段数（固定 5 段，不随升级变化）。</summary>
    private const int Hits = 5;

    /// <summary>抽牌数（固定 1 张）。</summary>
    private const int DrawCount = 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Melody];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(0m, ValueProp.Move)
    ];

    public Anthem()
        : base(5, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState || Owner is not { } owner) return;

        // [MelodyDiag] 临时诊断（分叉复现用，定位后删除）。
#if MELODY_TRACE
        MainFile.Logger.Info(
            $"[MelodyDiag] anthem start owner={Owner?.NetId} ending={CombatManager.Instance.IsOverOrEnding} "
            + $"enemies={combatState.HittableEnemies.Count}");
#endif

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).WithHitCount(Hits).TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

#if MELODY_TRACE
        MainFile.Logger.Info(
            $"[MelodyDiag] anthem afterAttack ending={CombatManager.Instance.IsOverOrEnding} "
            + $"enemies={combatState.HittableEnemies.Count}");
#endif

        await CardPileCmd.Draw(choiceContext, DrawCount, owner);

#if MELODY_TRACE
        MainFile.Logger.Info(
            $"[MelodyDiag] anthem afterDraw ending={CombatManager.Instance.IsOverOrEnding} "
            + $"hand={PileType.Hand.GetPile(owner).Cards.Count}");
#endif
    }

    /// <summary>升级：基础伤害 0 → 1。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
