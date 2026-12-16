using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 底蕴（Heritage）—— 稀有攻击：造成 10 点伤害，**每有一个遗物，这张牌的伤害 +4（6）**。消耗。
/// （每遗物加成沿革：+3（4）→ 2026-10-06 调到 +6（8）→ 2026-10-12 作者调为 **4（6）**。）
///
/// 写法与「绞杀」同源：`CalculationBaseVar` + `ExtraDamageVar` + `CalculatedDamageVar.WithMultiplier`
/// —— 份数就是**玩家当前的遗物数量**（`Player.Relics`，含初始遗物与所有已获得的）。
/// 于是卡面数字、结算、升级全自动一致，且天然只读自己的遗物（不存在全场广播问题）。
///
/// ⚠️ `WithMultiplier` 的 lambda **不能捕获 `this`**（`CalculatedVar` 会检查
/// `multiplierCalc.Target` 是不是 `AbstractModel`，是就抛异常）—— 读拥有者只能走参数 `card.Owner`。
/// ⚠️ 非战斗（卡牌百科）时份数恒为 0 → 只显示基础值 10，这是本体既定行为。
/// </summary>
public sealed class Heritage : ThiefCard
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(10m),
        new ExtraDamageVar(4m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => card.Owner.Relics.Count)
    ];

    public Heritage()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target).Execute(choiceContext);
    }

    /// <summary>升级：每个遗物的加成 4 → 6（设计稿的 `+4（6）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.ExtraDamage.UpgradeValueBy(2m);
    }
}
