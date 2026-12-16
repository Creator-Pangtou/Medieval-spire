using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 隐身术（Invisibility）——罕见技能，**法术**：3 费。
/// **一回合内，你受到的伤害降低 5（7）+智慧 点。**
/// （2026-11-29 作者补：设计稿里这行是蓝字 *5（7）*，即受智慧影响。）
///
/// 结算在 <see cref="InvisibilityPower"/>：`ModifyDamageAdditive` 对"目标是自己"的伤害返回负数，
/// 引擎在 <c>Hook.ModifyDamage</c> 末尾 `Math.Max(0, ...)` 钳到 0——所以
/// 敌方意图显示（走同一个钩子）、状态牌（灼烧/凋萎）等**所有来源**的伤害都会降低。
/// 不是攻击特有：不做 `IsPoweredAttack` 过滤，Unpowered 的伤害同样吃减伤。
/// 持续到**自己下回合开始前**（`BeforeSideTurnStart` 移除），覆盖紧接着的敌方回合。
///
/// ⚠️ 卡面数字用 `AddExtraArgsToDescription` 注入 `[blue]N[/blue]`，**不用 `:diff()`**：
/// 升级预览/百科升级视图里 `:diff()` 会因 `WasJustUpgraded` 染绿、并盖掉蓝字
/// （同复习的教训），而这个数值必须保持「蓝 = 受智慧影响」。
/// </summary>
public sealed class Invisibility : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("ReductionBase", 5m),
        new WisdomScaledVar("CalculatedReduction", "ReductionBase").WithMultiplier(WisdomMultiplier)
    ];

    public Invisibility()
        : base(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int reduction = (int)((CalculatedVar)DynamicVars["CalculatedReduction"]).Calculate(null);
        if (reduction <= 0) return;

        await PowerCmd.Apply<InvisibilityPower>(
            choiceContext, owner.Creature, reduction, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["ReductionBase"].UpgradeValueBy(2m);

    /// <summary>卡面数字：蓝色（受智慧影响），升级展示里也保持蓝字。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);

        int reduction = (int)((CalculatedVar)DynamicVars["CalculatedReduction"]).Calculate(null);
        description.Add("ReductionText", $"[blue]{reduction}[/blue]");
    }

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
