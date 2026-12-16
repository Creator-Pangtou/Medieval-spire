using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ScholarCode.Character;

/// <summary>
/// 学者的专属卡池（角色池，非共享）。
/// 归属规则：卡牌基类 ScholarCard 上打了 [Pool(typeof(ScholarCardPool))]，继承链被分析器识别，
/// 所有学者卡自动入池（ModelDb.Init 实例化时经 BaseLib 自动注册，无需手动注册代码）。
///
/// 卡背颜色由 ShaderColor 决定——BaseLib 把它拆成 HSV 三个值喂给 shader 重上色。
/// 学者用**紫罗兰**：与 arts/scholar.png 的紫袍同族（H≈0.75），S/V 只负责"偏紫多少 / 亮多少"。
/// 调参口径照圣骑士/盗贼踩出来的经验：**明暗只动 V，色偏只动 S**，一次只改一个。
/// </summary>
public class ScholarCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。</summary>
    public override string Title => Scholar.CharacterId;

    /// <summary>卡背颜色：淡紫（#b9a0d9，非 shader 槽位使用）。</summary>
    public override Color ShaderColor => Scholar.CardFrameColor;

    /// <summary>色相：紫罗兰（0.75 ≈ 270°）。</summary>
    public override float H => 0.75f;

    /// <summary>饱和度：0.35 —— 看得出是紫的，但不至于变成霓虹。</summary>
    public override float S => 0.35f;

    /// <summary>
    /// 亮度：1.35 比原版卡框略亮一档。**V 是"向纯黑插值"的倒数（v=0 会把整张卡框抹成黑剪影）**，
    /// 嫌暗加、嫌亮减，别碰 S。
    /// </summary>
    public override float V => 1.35f;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => Scholar.CardFrameColor;

    /// <summary>角色池不是无色池。</summary>
    public override bool IsColorless => false;

    /// <summary>
    /// 能量图标色名：返回 `分类∴条目` 形式（∴ 是 BaseLib 用来触发"自定义能量图标"通道的分隔符）。
    ///
    /// ⚠️ **这一行必须与下面两条 `*EnergyIconPath` 同时存在**：那条通道的判据是
    /// `if (model is not ICustomEnergyIconPool { BigEnergyIconPath: string path }) return true;`
    /// —— 路径为空就放行到原版逻辑，去查不存在的 `energy_STS2MOD∴SCHOLAR_CARD_POOL.tres`
    /// → 卡面费用图标空白。
    ///
    /// 图标形状取自**本体无色牌的能量球**（`ui_atlas` 的 `energy_colorless.tres`，71×71），
    /// 按亮度映射成紫色梯度后由 `arts/make_energy_icon.py` 生成 74/24/128 三件套。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>卡面费用计数器 / 遗物售价用的大能量图标，74×74。</summary>
    public override string BigEnergyIconPath => "charui/scholar/big_energy.png".ImagePath();

    /// <summary>卡牌描述里 {Energy} 处的内联小图标，24×24。</summary>
    public override string TextEnergyIconPath => "charui/scholar/text_energy.png".ImagePath();
}
