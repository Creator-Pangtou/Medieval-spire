namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香囊（遗物）对香料子系统暴露的最小契约。
/// 由 Relics/SachetRelic 实现；放在 Spices 命名空间使香料侧（行文、触发）只依赖契约，
/// 不反向引用 Relics 命名空间。
/// </summary>
public interface ISachetModel
{
    /// <summary>本型号档位（决定香料给值档位表）。</summary>
    SachetGrade Grade { get; }

    /// <summary>本型号槽数（神秘 3 / 奇异 4）。存档装备表定长 4，多余槽位本型号忽略。</summary>
    int SlotCount { get; }
}
