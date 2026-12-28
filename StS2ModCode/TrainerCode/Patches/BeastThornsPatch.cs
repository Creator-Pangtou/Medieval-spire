using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Patches;

// 原版对宠物的直接伤害默认先扣主人的格挡。只改荆棘反伤的调用点，
// 保留原版的触发条件、反伤次数和死亡结算，不改通用伤害管线。
[HarmonyPatch]
internal static class BeastThornsPatch
{
    private static MethodBase TargetMethod() => AccessTools.AsyncMoveNext(
        AccessTools.Method(typeof(ThornsPower), nameof(ThornsPower.BeforeDamageReceived)));

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var damage = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Damage),
            [typeof(PlayerChoiceContext), typeof(Creature), typeof(decimal), typeof(ValueProp),
             typeof(Creature), typeof(CardModel), typeof(CardPlay)]);
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(damage))
            {
                instruction.operand = AccessTools.Method(typeof(BeastThornsPatch), nameof(Reflect));
                replaced++;
            }
            yield return instruction;
        }
        if (replaced != 1) throw new InvalidOperationException("Unexpected ThornsPower damage calls: " + replaced);
    }

    internal static ValueProp ReflectionProps(Creature attacker, ValueProp props) =>
        attacker.Monster is BeastModel && attacker.PetOwner != null ? props | ValueProp.Unblockable : props;

    private static Task<IEnumerable<DamageResult>> Reflect(PlayerChoiceContext ctx, Creature attacker,
        decimal amount, ValueProp props, Creature? dealer, CardModel? source, CardPlay? play) =>
        CreatureCmd.Damage(ctx, attacker, amount, ReflectionProps(attacker, props), dealer, source, play);
}
