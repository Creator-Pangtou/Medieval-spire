using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 袖箭（Sleeve Dart）—— 普通工具 token：0 费攻击，**对所有敌人**造成 3（4）点伤害。消耗。
/// 由「暗藏危机」塞进手牌（1 张，升级后 2 张）。
///
/// 多目标攻击的标准写法照抄本体 `AstralPulse`：`Attack(...).TargetingAllOpponents(combatState)` ——
/// 注意**不是** `.Targeting(cardPlay.Target)`（本卡的 `TargetType` 是 `AllEnemies`，没有单选目标）。
///
/// 它是**攻击牌**，所以打出它同样会清空预谋值（核心规则是"打出攻击牌后清空"，与牌来自哪个池无关）——
/// 这是工具套件的代价：袖箭本身吃不到预谋加成（它是非黑色的外来牌，吃的是「技巧」）。
/// </summary>
public sealed class SleeveDart : ThiefTool
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move)
    ];

    public SleeveDart()
        : base(0, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>升级：3 → 4（设计稿的 `3（4）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
