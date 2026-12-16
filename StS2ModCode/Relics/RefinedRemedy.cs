using BaseLib.Utils; // Pool 特性
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 奇异香囊（Strange Sachet）——神秘香囊的升级版，由欧洛巴斯之触（TouchOfOrobas）替换生成。
/// 型号：奇异档（治愈草=5 层再生）· 4 槽。
/// Starter 稀有度不会进入任何奖励桶（RelicGrabBag 只收 Common/Uncommon/Rare/Shop），
/// 只能通过先古遗物获得。行为由 SachetRelic 基类统一实现（玩家收藏/装备在升级时原样保留）。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class RefinedRemedy : SachetRelic
{
    public override SachetGrade Grade => SachetGrade.Strange;

    public override int BaseSlotCount => 4;
}
