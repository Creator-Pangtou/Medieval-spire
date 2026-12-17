using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 工具乱舞（Tool Flurry）—— 罕见攻击：1 费，造成 6 点伤害；
/// **消耗牌堆里每有一张工具牌，这一下就多 3（4）点伤害**（设计稿参照本体的「灰烬打击」）。
///
/// ## 写法照抄本体 AshenStrike（灰烬打击）
/// 它也是"数消耗堆里的牌加伤"：
/// <c>CalculationBaseVar(6) + ExtraDamageVar(3) + CalculatedDamageVar(...).WithMultiplier(数消耗堆)</c>
/// —— 份数从"消耗堆的牌数"改成"消耗堆里**带「工具」关键词**的牌数"即可。
/// 好处是白拿卡面联动：预览走同一条 `Calculate()`，所以**卡面数字会随消耗堆里的工具数实时变**。
///
/// ⚠️ `WithMultiplier` 的 lambda **不能捕获 `this`**（`CalculatedVar` 会检查 Target 是不是
/// `AbstractModel`，是就抛异常）—— 只能走参数里的 `card`，所以计数写成静态方法。
/// ⚠️ 用**关键词**而不是 `is ThiefTool` 判"工具"：设计稿说的是"工具牌"，
/// 而以关键词为准还能覆盖将来不继承 <see cref="ThiefTool"/> 的工具（「一应俱全」也是这个口径）。
/// </summary>
public sealed class ToolFlurry : ThiefCard
{
    public ToolFlurry()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(3m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) => ToolsInExhaustOf(card))
    ];

    /// <summary>卡面提到「工具」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    /// <summary>该玩家消耗牌堆里带「工具」关键词的牌数（静态：不能捕获 `this`，见类注释）。</summary>
    private static int ToolsInExhaustOf(CardModel card)
        => card.Owner is null
            ? 0
            : PileType.Exhaust.GetPile(card.Owner).Cards.Count(IsTool);

    private static bool IsTool(CardModel card) => card.Keywords.Contains(ThiefKeywords.Tool);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //传动态伤害变量本身：引擎按目标逐次重算，卡面/结算/加成天然同口径。
        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .Volley(Motif.Wheel, ToolsInExhaustOf(this)).Execute(choiceContext);
    }

    /// <summary>升级：每张工具 +3 → +4（设计稿的 `3（4）`）。基础 6 伤不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.ExtraDamage.UpgradeValueBy(1m);
    }
}
