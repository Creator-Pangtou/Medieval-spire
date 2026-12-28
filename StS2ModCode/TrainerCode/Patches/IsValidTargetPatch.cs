using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;

namespace TrainerMod.Patches;

/// <summary>
/// `CardModel.IsValidTarget`：原版 `AnyAlly` 只判"同阵营"，攻击牌（AnyEnemy）判"不同阵营"。
/// 指令牌要能落到自己的野兽上 —— 不管它是攻击牌还是技能牌 —— 所以在这里再放行一次。
///
/// 注意 `PlayCardAction.ExecuteAction` 会二次校验 `IsValidTarget(target)`，
/// 所以这个补丁不只是 UI 好看，**少了它出牌会被引擎取消**。
/// </summary>
[HarmonyPatch(typeof(CardModel), "IsValidTarget")]
internal static class IsValidTargetPatch
{
    private static bool Prefix(CardModel __instance, Creature? target, ref bool __result)
    {
        if (__instance is MinefieldTrainer mines)
        {
            __result = mines.CanSelect(target);
            return false;
        }
        if (__instance is ChooseBeast select)
        {
            __result = select.Valid(target);
            return false;
        }
        if (__instance is SpurBeast spur)
        {
            __result = spur.CanSpur(target);
            return false;
        }
        if (__instance is BloodRite rite)
        {
            __result = rite.CanSelect(target);
            return false;
        }
        if (target == null || !TrainerCard.CanTargetBeasts(__instance)) return true;
        if (!BeastCommands.IsOwnedBeast(target, __instance.Owner)) return true;

        __result = __instance is not TrainerCommandCard || BeastCommands.DeliveryIssue(__instance.Owner, target) == null;
        return false;
    }
}
