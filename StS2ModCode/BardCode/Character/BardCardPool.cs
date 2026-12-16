using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Character;

/// <summary>
/// 吟游诗人的专属卡池（角色池，非共享）。
/// 归属规则：卡牌基类 BardCard 上打了 [Pool(typeof(BardCardPool))]，继承链被分析器识别，
/// 所有吟游诗人卡自动入池（ModelDb.Init 实例化时经 BaseLib 自动注册，无需手动注册代码）。
///
/// 卡背颜色由 ShaderColor 决定——BaseLib 把它拆成 HSV 三个值喂给 shader 重上色
/// （见 ShaderUtils.GenerateHsv）。这里刻意用暖麦色而不是角色的米白：
/// 米白 S≈13% 上到卡框上会失去明暗层次、看起来像"没上色"。
/// </summary>
public class BardCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。</summary>
    public override string Title => Bard.CharacterId;

    /// <summary>卡背颜色：暖麦。</summary>
    public override Color ShaderColor => Bard.CardFrameColor;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => Bard.CardFrameColor;

    /// <summary>角色池不是无色池。</summary>
    public override bool IsColorless => false;

    /// <summary>
    /// 能量图标色名。返回 `分类∴条目` 的特殊格式（BaseLib 约定）：
    /// 当含分隔符 ∴ 时，BaseLib 的 CustomEnergyIconPatches 会走本池的
    /// BigEnergyIconPath / TextEnergyIconPath 自定义图标，而不是原版 public 色板。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（卡面费用计数），74×74 PNG。由 arts/bard_energy.png 经 make_energy_icon.py 生成。</summary>
    public override string BigEnergyIconPath => "charui/bard/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/bard/text_energy.png".ImagePath();
}
