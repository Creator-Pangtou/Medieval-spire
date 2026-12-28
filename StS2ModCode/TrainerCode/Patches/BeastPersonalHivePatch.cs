using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Patches;

// 仅替换人体蜂房收到的攻击者参数。荆棘及其他伤害结算仍使用实际攻击的野兽。
[HarmonyPatch(typeof(PersonalHivePower), nameof(PersonalHivePower.AfterDamageReceived))]
internal static class BeastPersonalHivePatch
{
    private static void Prefix(ref Creature? dealer)
    {
        // 荆棘可能在同一击中杀死野兽，仍按这次攻击的主人结算晕眩。
        if (dealer?.Monster is BeastModel && dealer.PetOwner?.Creature is { } owner)
            dealer = owner;
    }
}
