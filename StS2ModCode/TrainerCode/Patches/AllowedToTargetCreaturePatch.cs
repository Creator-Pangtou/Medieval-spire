using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;

namespace TrainerMod.Patches;

/// <summary>
/// 让**指令牌**可以落到自己的野兽身上。
///
/// 原版判定只看 `TargetType`：攻击牌（AnyEnemy）打不到友方生物，`AnyAlly` 又只能选玩家。
/// 这里对"拖动中的牌带指令关键词"这一种情况开绿灯：
///  · 自己的野兽 → 允许；
///  · 玩家自己（`AnyAlly` 的护主/兽性这类要能空放）→ 允许；
///  · 其他玩家 → 禁止（指令只能指挥自己的野兽）；
///  · 其他生物/敌人 → 交回原版。
/// </summary>
[HarmonyPatch(typeof(NTargetManager), "AllowedToTargetCreature")]
internal static class AllowedToTargetCreaturePatch
{
    private static bool Prefix(NTargetManager __instance, Creature creature, ref bool __result)
    {
        if (BeastPotions.Selected(__instance) is { } potion)
        {
            if (creature.Monster is not Content.Monsters.BeastModel || potion.TargetType != TargetType.AnyPlayer)
                return true;
            __result = BeastPotions.CanGive(potion, creature);
            return false;
        }
        var card = CommandTargeting.DraggedCard;
        // Mouse delivery uses the slot widget. Leave creature bodies to native enemy targeting.
        if (card is TrainerCommandCard { TargetType: TargetType.AnyEnemy } && CommandTargeting.IsMousePlay(card))
            return true;
        if (card is MinefieldTrainer mines)
        {
            __result = mines.CanSelect(creature);
            return false;
        }
        if (card is ChooseBeast select)
        {
            __result = select.Valid(creature);
            return false;
        }
        if (card is SpurBeast spur)
        {
            __result = spur.CanSpur(creature);
            return false;
        }
        if (card is BloodRite rite)
        {
            __result = rite.CanSelect(creature);
            return false;
        }
        if (!Content.Cards.TrainerCard.CanTargetBeasts(card) || card.Owner == null) return true;

        if (creature == card.Owner.Creature)
        {
            __result = TrainerMod.Keywords.TrainerKeywords.IsCommand(card) && creature.IsAlive && (card.TargetType == TargetType.AnyAlly || BeastCommands.IsOwnedBeast(creature, card.Owner));
            return false;
        }

        if (creature.IsPlayer)
        {
            __result = false;
            return false;
        }

        if (BeastCommands.AsBeast(creature) == null) return true;

        __result = BeastCommands.IsOwnedBeast(creature, card.Owner);
        return false;
    }
}
