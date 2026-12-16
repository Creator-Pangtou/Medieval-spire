namespace StS2Mod.PaladinCode.Keywords;

/// <summary>
/// 卡面类型字样显示为「誓言」的卡牌标记。
///
/// 现有誓言牌是 `CardType.Quest`；「矢志不渝」为了能正常进商店/卡牌奖励，
/// 是 `CardType.Skill + CardRarity.Rare`，但设计上仍属于誓言牌。
/// `VowTypeLabelPatch` 用本接口而不是 `CardType.Quest` 判定，
/// 两种牌就都能显示「誓言」。
/// </summary>
public interface IVowCard
{
}
