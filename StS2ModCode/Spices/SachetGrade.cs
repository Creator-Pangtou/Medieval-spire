namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香囊型号档位。香料按档位给出效果数值（例：治愈草 神秘档 3 层再生 / 奇异档 5 层再生）。
/// 档位是香囊侧唯一要声明的"型号常量"，数值永远在香料侧按档位查表。
/// </summary>
public enum SachetGrade
{
    /// <summary>神秘档（对应遗物 神秘香囊 SecretRemedy，3 槽）。</summary>
    Mysterious = 0,

    /// <summary>奇异档（对应遗物 奇异香囊 RefinedRemedy，欧洛巴斯替换版，4 槽）。</summary>
    Strange = 1,
}
