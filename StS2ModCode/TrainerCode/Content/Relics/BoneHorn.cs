using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;

namespace TrainerMod.Content.Relics;

[Pool(typeof(TrainerRelicPool))]
public sealed class BoneHorn : BoneWhistle
{
    // Orobas creates a fresh mutable relic after the preview. Transfer only at replacement.
    [HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Replace))]
    internal static class Transfer
    {
        internal static void Prefix(RelicModel __0, RelicModel __1)
        {
            if (__0 is not BoneWhistle source || __1 is not BoneHorn horn) return;
            horn.RecruitedBeasts = source.RecruitedBeasts;
            horn.ActiveBeasts = source.ActiveBeasts;
            horn.FormationOrder = source.FormationOrder;
            horn.JuiceHp = [.. source.JuiceHp];
        }
    }
}
