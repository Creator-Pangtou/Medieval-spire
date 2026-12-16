using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace StS2Mod.StS2ModCode.Keywords;

/// <summary>
/// 瘟疫医生的自定义卡牌关键词：熟练（Mastery）。
/// 拥有此关键词的卡牌，每次打出后本次战斗中效果提升。
/// 具体提升多少写在卡牌描述里（如“伤害提高 X 点”），逻辑按原版 Rampage（狂怒）模式实现。
/// </summary>
public class PlagueDoctorKeywords
{
    /// <summary>
    /// 熟练：每次打出后，本次战斗中此牌效果增强。
    /// 不自动往描述追加文本——卡牌描述里用 *熟练* 手动放置金色的“熟练”字样，
    /// hover 仍然关联到此关键词的 card_keywords 说明。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Mastery;

    /// <summary>
    /// 任意：这张牌可以对任意目标使用（敌人、自身、队友均可）。
    /// 同样不自动追加文本——卡牌描述里用 *任意*目标 手动放置金色的「任意」二字，
    /// hover 关联到此关键词的 card_keywords 说明（包括敌人、自身和队友）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Anyone;
}