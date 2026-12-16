using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.ThiefCode.Character;

/// <summary>
/// 盗贼的专属卡池（角色池，非共享）。
/// 归属规则：卡牌基类 ThiefCard 上打了 [Pool(typeof(ThiefCardPool))]，继承链被分析器识别，
/// 所有盗贼卡自动入池（ModelDb.Init 实例化时经 BaseLib 自动注册，无需手动注册代码）。
///
/// 卡背颜色由 ShaderColor 决定——BaseLib 把它拆成 HSV 三个值喂给 shader 重上色。
/// 盗贼用**中性灰** `#7d7d7d`（S=0，无任何色偏）；亮度只由 V 决定、S 只影响色度不影响明暗
/// （两者互不干扰，理由与"纯色块预览会低估实际暗度"的坑见 Thief.CardFrameColor 的注释）。
/// </summary>
public class ThiefCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。</summary>
    public override string Title => Thief.CharacterId;

    /// <summary>卡背颜色：中性灰（#7d7d7d，V≈49%、S=0）。</summary>
    public override Color ShaderColor => Thief.CardFrameColor;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => Thief.CardFrameColor;

    /// <summary>角色池不是无色池。</summary>
    public override bool IsColorless => false;

    /// <summary>
    /// 能量图标色名：返回 <c>分类∴条目</c> 形式（∴ 是 BaseLib 用来触发"自定义能量图标"通道的分隔符）。
    ///
    /// ⚠️ **这一行必须与下面两条 <c>*EnergyIconPath</c> 同时存在**：那条通道的判据是
    /// `if (model is not ICustomEnergyIconPool { BigEnergyIconPath: string path }) return true;`
    /// —— **路径为空就放行到原版逻辑**，去查 `energy_STS2MOD∴THIEF_CARD_POOL.tres`（不存在）
    /// → 卡面费用图标坏掉。骨架期还没有自备图标时，本行曾经临时返回过本体色名（"silent"）来借
    /// 静默猎手的图标；现在图标已自备，三行一起生效。
    /// </summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    /// <summary>卡面费用计数器 / 遗物售价用的大能量图标，74×74。</summary>
    public override string BigEnergyIconPath => "charui/thief/big_energy.png".ImagePath();

    /// <summary>卡牌描述里 {Energy} 处的内联小图标，24×24。</summary>
    public override string TextEnergyIconPath => "charui/thief/text_energy.png".ImagePath();
}
