using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 「基础值 + 每点智慧 +1」的通用现算变量：合计 = <c>baseVar</c> + CalculationExtra × 智慧层数。
///
/// 为什么需要它：<see cref="CalculatedVar"/> 默认的基础值键是共享的 `CalculationBase`，
/// 一张牌上有多个各自独立的智慧数值（抽牌 / 力量 / 易伤层数…）时不能共用同一个键，
/// 所以这里允许指定基础值变量名（照碎甲连击的 HitCountVar 做法）。
/// </summary>
public sealed class WisdomScaledVar : CalculatedVar
{
    private readonly string _baseVarName;

    public WisdomScaledVar(string name, string baseVarName)
        : base(name)
    {
        _baseVarName = baseVarName;
    }

    protected override DynamicVar GetBaseVar()
        => ((CardModel)_owner!).DynamicVars[_baseVarName];
}
