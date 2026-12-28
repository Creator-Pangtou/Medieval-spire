using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;
using TrainerMod.Content;

namespace TrainerMod.Patches;

// 只提亮爪印，不改变费用数字、描边和卡框。与 energy_counter_trainer.tscn 保持一致。
[HarmonyPatch(typeof(NCard), "Reload")]
internal static class TrainerEnergyTintPatch
{
    private static readonly Color PawTint = new(1.23f, 1.29f, 1.32f, 1f);

    private static void Postfix(NCard __instance, TextureRect? ____energyIcon)
    {
        if (____energyIcon == null || __instance.Model == null) return;
        if (____energyIcon.Texture?.ResourcePath == Trainer.EnergyDir + "big_energy.png")
            ____energyIcon.SelfModulate = PawTint;
        else if (____energyIcon.SelfModulate == PawTint)
            ____energyIcon.SelfModulate = Colors.White; // 卡牌节点会回收到对象池。
    }
}
