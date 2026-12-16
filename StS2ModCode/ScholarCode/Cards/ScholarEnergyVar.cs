using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 「获得 N 点能量」里那个 **N 受智慧影响** 的数值（大图书馆、清晰术用）。
///
/// 数值上是普通 <see cref="CalculatedVar"/>：合计 = <c>baseVar</c> + CalculationExtra × 智慧层数。
/// 卡面写法（2026-11-29 作者口径）：**不再用蓝色能量图标**，统一写成「获得[blue]N[/blue]e」——
/// 数字用 `[blue]{...:diff()}[/blue]`（受智慧影响、升级预览也会算），后面跟**普通**能量图标
/// `charui/scholar/text_energy.png`。不再需要往描述里注入 `{BlueEnergy}`。
/// </summary>
public sealed class ScholarEnergyVar : CalculatedVar
{
    private readonly string _baseVarName;

    public ScholarEnergyVar(string name, string baseVarName)
        : base(name)
    {
        _baseVarName = baseVarName;
    }

    /// <summary>当前应显示/获得的能量数（非战斗时为基准值）。</summary>
    public int Amount => (int)Calculate(null);

    protected override DynamicVar GetBaseVar()
        => ((CardModel)_owner!).DynamicVars[_baseVarName];
}
