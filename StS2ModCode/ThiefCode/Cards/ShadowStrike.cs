using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗影打击（Shadow Strike）——罕见攻击：造成 4（6）点伤害，**每点预谋值多打一次**。
///
/// 段数 = `1 + 预谋层数`（所以 0 层时是普通的一击，4 层时是 5 击）。
/// 用 `AttackCommand.WithHitCount(n)`，**不是**乘法钩子 —— 段数不参与那个"每个监听者各乘一次"的循环。
///
/// ## 段数走 `CalculatedVar`：卡面才能实时显示、伤害预览才完整
/// 本体的 `CalculatedVar` 机制（本项目范本：吟游「狂想曲」`Rhapsody` 的 `CalculatedHits`）——
/// 卡面**每次重绘都重新调用**那个乘数函数现算，所以预谋一变，卡面的"打 N 次"立刻跟着变，
/// 不用自己维护任何预览字段。`OnPlay` 读的是**同一个来源**（`DynamicVars[Key].Calculate(...)`），
/// 显示与结算永远不走岔。
/// （用户 2026-10-06：之前卡面只显示单段伤害、看不出会打几次。）
///
/// ⚠️ `WithMultiplier` 的函数**必须是静态的**（引擎会检查委托的 Target 是不是 AbstractModel，
/// 捕获 `this` 会抛异常），所以只能走参数里的 `card.Owner`，不能写 `Owner`。
///
/// ## 读值时机
/// **开打前一次性读值**：打完这张牌预谋就被清空了（它仍是攻击牌），所以不能"每段重读一次"，
/// 否则第二段起就变回 1 段。`Calculate` 在 `Execute` 之前调用，天然是"打出前"的值。
///
/// 预谋的伤害倍率会给**每一段**各乘一次（`PremeditationPower.ModifyDamageMultiplicative`），
/// 所以总伤害 ≈ `4 × (1 + N) × (1 + 0.25×N)` —— 这是设计意图（攒得越多，段数与单段伤害一起涨）。
///
/// `WithHitCount(0)` 引擎会一段都不打；这里靠 `1 + N` 保证至少一击。
/// </summary>
public sealed class ShadowStrike : ThiefCard
{
    /// <summary>「打击」标签 —— 吃到「打击木桩」那类「带打击标签的牌」的加成
    /// （本体**所有**名字带 Strike 的牌都挂了它；2026-10-15 作者报我们这几张漏了）。</summary>
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    /// <summary>段数的 DynamicVar 键（卡面 `{CalculatedHits:diff()}` 取的就是它）。</summary>
    private const string CalculatedHitsKey = "CalculatedHits";

    public ShadowStrike()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        //⚠️ **这两条配套变量不能省**：`CalculatedVar` 的取值公式是
        // `CalculationBase + CalculationExtra × 乘数`（见本体 `CalculatedVar.Calculate`），
        // 少了任一条，**任何一次深拷贝/预览都会抛 `KeyNotFoundException: 'CalculationBase'`** ——
        // 而百科建网格时会对每张卡做一次 `DeepCloneFields`，于是**整个卡片图鉴一张都显示不出来**
        // （2026-10-06 实机炸过：第一版只写了 `CalculatedVar`，百科整片空白）。
        // 范本：吟游「狂想曲」`Rhapsody` = `CalculationBaseVar(基础段数) + CalculationExtraVar(1) + CalculatedVar`。
        new CalculationBaseVar(1m),      // 基础 1 段（0 层预谋也至少一击）
        new CalculationExtraVar(1m),     // 每点预谋 +1 段
        new CalculatedVar(CalculatedHitsKey).WithMultiplier(
            (CardModel card, Creature? _) => card.Owner.Creature.GetPower<PremeditationPower>()?.Amount ?? 0)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //段数与卡面同源：读那个 CalculatedVar（此刻预谋还没被清，天然是"打出前"的值）。
        int hits = (int)((CalculatedVar)DynamicVars[CalculatedHitsKey]).Calculate(cardPlay.Target);

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .Targeting(target)
            .Execute(choiceContext);
    }

    /// <summary>升级：单段伤害 4 → 6（设计稿的 `4（6）`）。段数不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
