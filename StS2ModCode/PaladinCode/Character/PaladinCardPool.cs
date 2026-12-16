using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Character;

/// <summary>
/// 圣骑士的专属卡池（角色池，非共享）。
/// 归属规则：卡牌基类 PaladinCard 上打了 [Pool(typeof(PaladinCardPool))]，继承链被分析器识别，
/// 所有圣骑士卡自动入池（ModelDb.Init 实例化时经 BaseLib 自动注册，无需手动注册代码）。
///
/// 卡背颜色由 ShaderColor 决定——BaseLib 把它拆成 HSV 三个值喂给 shader 重上色。
/// 圣骑士用**淡金色**：H/S/V 在这里直接覆写（细节见 <see cref="Paladin.CardFrameColor"/>）。
/// </summary>
public class PaladinCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。</summary>
    public override string Title => Paladin.CharacterId;

    /// <summary>卡背颜色：浅暖金（#f6ebcc，非 shader 槽位使用）。</summary>
    public override Color ShaderColor => Paladin.CardFrameColor;

    /// <summary>色相：金色暖向。</summary>
    public override float H => 0.105f;

    /// <summary>
    /// 饱和度：0.20 是"淡淡的金色"——白底上有一层清楚的金气，
    /// 但不会像 0.23~0.26 那样变成奶油金/土豪金。
    /// </summary>
    public override float S => 0.20f;

    /// <summary>
    /// 亮度：1.95 比白金版（2.05）收一档，避免刺眼；仍足以让高光发白。
    /// 嫌暗加 0.05~0.1，嫌亮减 0.1。
    /// </summary>
    public override float V => 1.95f;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => Paladin.CardFrameColor;

    /// <summary>角色池不是无色池。</summary>
    public override bool IsColorless => false;

    /// <summary>
    /// 能量图标色名。返回 `分类∴条目` 的特殊格式（BaseLib 约定）：
    /// 当含分隔符 ∴ 时，BaseLib 的 CustomEnergyIconPatches 会走本池的
    /// BigEnergyIconPath / TextEnergyIconPath 自定义图标，而不是原版 public 色板。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>大能量图标（卡面费用计数），74×74 PNG。由 arts/paladin-energy.png 经 make_energy_icon.py 生成。</summary>
    public override string BigEnergyIconPath => "charui/paladin/big_energy.png".ImagePath();

    /// <summary>文字内联小图标（描述 {Energy} 处），24×24 PNG。</summary>
    public override string TextEnergyIconPath => "charui/paladin/text_energy.png".ImagePath();
}
