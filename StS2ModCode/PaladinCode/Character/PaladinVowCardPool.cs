using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using Godot;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Character;

/// <summary>
/// 圣骑士**誓言/衍生牌**的共享卡池。
///
/// 为什么不复用 <see cref="PaladinCardPool"/>：百科图鉴的卡池筛选谓词是
/// `c.Pool is PaladinCardPool`（本体 <c>NCardLibrary</c> 里硬编码），
/// 衍生牌留在角色池就会和初始卡一起出现在「圣骑士」栏。
/// 放进一个独立的**共享池**后：
///   · 角色池筛选不再命中它们 → 圣骑士栏只剩初始卡「未竟之路」；
///   · 它们的稀有度是 Quest，本体「其他 / 衍生牌」筛选按稀有度 6..10 收人，
///     所以会自动出现在衍生牌栏（和本体小刀/灵魂/任务牌同区）；
///   · 卡框与能量图标逐项复制角色池，观感仍是淡金。
///
/// ⚠️ 共享池必须 <see cref="IsShared"/> 返回 true：BaseLib 才会把它注册进
/// <c>ModelDb.AllSharedCardPools</c>；否则 <c>CardModel.Pool</c> 解析不到池，
/// 启动时报 "Card ... is not in any card pool!"。
/// </summary>
public class PaladinVowCardPool : CustomCardPoolModel
{
    /// <summary>内部标识（非显示名）。不能与角色池同名。</summary>
    public override string Title => "paladin_vow";

    /// <summary>卡背颜色：与角色池一致的淡金 #f6ebcc。</summary>
    public override Color ShaderColor => Paladin.CardFrameColor;

    /// <summary>色相 / 饱和度 / 亮度：逐项复制 <see cref="PaladinCardPool"/>。</summary>
    public override float H => 0.105f;
    public override float S => 0.20f;
    public override float V => 1.95f;

    /// <summary>牌库/卡组界面的小卡图标颜色。</summary>
    public override Color DeckEntryCardColor => Paladin.CardFrameColor;

    /// <summary>衍生牌不是无色池（能量图标走圣骑士金色）。</summary>
    public override bool IsColorless => false;

    /// <summary>共享池：BaseLib 构造时把它注册进 <c>ModelDb.AllSharedCardPools</c>。</summary>
    public override bool IsShared => true;

    /// <summary>能量图标色名：同样走 ∴ 通道，使用圣骑士自己的金色图标。</summary>
    public override string EnergyColorName => CustomEnergyIconPatches.GetEnergyColorName(Id);

    public override string BigEnergyIconPath => "charui/paladin/big_energy.png".ImagePath();

    public override string TextEnergyIconPath => "charui/paladin/text_energy.png".ImagePath();
}
