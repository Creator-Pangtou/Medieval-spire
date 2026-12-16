using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 神秘法典（Secret Codex）——罕见技能：0 费。
/// **将这张牌的守藏造成的伤害翻倍。**
/// **守藏**：对随机敌人造成 4（5）点伤害。
///
/// （2026-11-29 作者重新设计：原「守藏伤害 +4（5）、带保留」改为**每次打出翻倍**，
/// 同步去掉「保留」词条与力量加成——守藏伤害走 `ValueProp.Unpowered`：
/// 不算攻击伤害、不触发荆棘/人体蜂房，也不吃力量/易伤。）
///
/// 翻倍口径：本场战斗内**永久**（战斗克隆；每打出一张 ×2，可叠加：4→8→16…）。
/// 卡面 `{CalculatedDamage:diff()}` 显示当前值（基础 × 2^次数），不写死。
/// 实现用线性形式凑乘法：`基础 + ExtraDamage × (2^n − 1)`，
/// 其中 `ExtraDamage` 与 `CalculationBase` 同步升级（4/5），结果就是 基础 × 2^n。
/// </summary>
public sealed class SecretCodex : ScholarCard
{
    /// <summary>本场战斗中打出的次数（每次使守藏伤害翻倍：伤害 = 基础 × 2^次数）。</summary>
    private int _doublingCount;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(4m),
        new ExtraDamageVar(4m),
        new CalculatedDamageVar(ValueProp.Unpowered).WithMultiplier(DoublingsOf)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public SecretCodex()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _doublingCount += 1;
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        // 与 ExtraDamage 同步 +1，保证升级后仍是「基础 × 2^n」（5 + 5×(2^n − 1)）。
        DynamicVars.CalculationBase.UpgradeValueBy(1m);
        DynamicVars.ExtraDamage.UpgradeValueBy(1m);
    }

    /// <summary>乘数 = 2^n − 1（`基础 + ExtraDamage × 乘数` 恰好等于 `基础 × 2^n`）。</summary>
    private static decimal DoublingsOf(CardModel card, Creature? _)
        => card.IsCanonical || card is not SecretCodex self ? 0m : self.DoublingFactor;

    private decimal DoublingFactor
    {
        get
        {
            decimal factor = 1m;
            for (int i = 0; i < _doublingCount; i++)
            {
                factor *= 2m;
            }

            return factor - 1m;
        }
    }

    /// <summary>守藏：随机敌人吃一发当前守藏伤害（基础 × 2^次数；不算攻击伤害）。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        Creature? target = owner.RunState.Rng.CombatTargets.NextItem(state.HittableEnemies);
        if (target is null) return;

        //与卡面同源：当前合计伤害（基础 × 2^打出次数）。
        decimal damage = ((CalculatedVar)DynamicVars["CalculatedDamage"]).Calculate(null);
        await CreatureCmd.Damage(
            choiceContext, target, damage, ValueProp.Unpowered, owner.Creature, this, cardPlay: null);
    }
}
