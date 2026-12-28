using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace TrainerMod.Keywords;

public class TrainerKeywords
{
    /// <summary>
    /// 指令：这张牌可以直接打出，也可以被拖到野兽头顶的指令栏里，由野兽按自己的方式执行。
    ///
    /// ⚠️ 字段名一旦发布就不能改：BaseLib 的自定义枚举值由「命名空间 hash + 字段名 hash」生成，
    /// 改名等于换 id（本地化键也跟着换）。
    /// </summary>
    [CustomEnum]
    public static CardKeyword Command;

    /// <summary>触发条件由卡牌的战斗钩子判定，满足后调用 TriggerCard.TriggerAsync。</summary>
    [CustomEnum]
    public static CardKeyword Trigger;

    public static bool IsCommand([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] CardModel? card)
        => card is Content.Cards.TrainerCommandCard { CanTargetOwnBeast: true };
}
