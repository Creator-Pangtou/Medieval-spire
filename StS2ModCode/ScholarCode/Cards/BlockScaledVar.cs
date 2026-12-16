using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 「基础值（指定键）+ CalculationExtra × 乘数」的**格挡**现算变量。
///
/// 为什么不用 <see cref="WisdomScaledVar"/>：那个只换基础值键、`UpdateCardPreview` 走
/// <see cref="CalculatedVar"/> 的默认实现（`PreviewValue = Calculate`），**不跑格挡钩子**——
/// 卡面就不会把敏捷/脆弱算进去，看起来像"这张牌不吃敏捷"（2026-11-26 作者反馈法力护盾）。
/// 本类在预览时按本体 <see cref="CalculatedBlockVar"/> 的口径跑 `Hook.ModifyBlock`，
/// 于是卡面（含守藏那一条）会像普通格挡牌一样随敏捷变化。
///
/// 用于一张牌上有多条**各自独立**的格挡数值（基础值不同）的场合；只有一条时直接用本体
/// `CalculatedBlockVar` + `CalculationBaseVar` 即可。
/// </summary>
public sealed class BlockScaledVar : CalculatedVar
{
    private readonly string _baseVarName;

    private readonly ValueProp _props;

    public BlockScaledVar(string name, string baseVarName, ValueProp props)
        : base(name)
    {
        _baseVarName = baseVarName;
        _props = props;
    }

    protected override DynamicVar GetBaseVar()
        => ((CardModel)_owner!).DynamicVars[_baseVarName];

    public override void UpdateCardPreview(
        CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
    {
        decimal amount = Calculate(target);

        if (runGlobalHooks && card.CombatState is { } combatState)
        {
            base.PreviewValue = Hook.ModifyBlock(
                combatState, card.Owner.Creature, amount, _props, card, null,
                out IEnumerable<AbstractModel> _);
            return;
        }

        base.PreviewValue = amount;
    }
}
