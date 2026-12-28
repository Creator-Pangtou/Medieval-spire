using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Helpers;

namespace TrainerMod.Content.Powers;

internal static class TrainerPowerIcons
{
    public static string PathFor(MegaCrit.Sts2.Core.Models.PowerModel power, bool big)
    {
        if (power is not ExtraCommandSlotPower)
        {
            var name = System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(power.GetType().Name);
            return Trainer.ResourceRoot + "/images/powers/" + (big ? "big/" : "") + name + ".png";
        }
        return ImageHelper.GetImagePath(big ? "powers/missing_power.png" : "atlases/power_atlas.sprites/missing_power.tres");
    }
}

public abstract class TrainerPower : CustomPowerModel
{
    public sealed override string CustomPackedIconPath => TrainerPowerIcons.PathFor(this, false);
    public sealed override string CustomBigIconPath => TrainerPowerIcons.PathFor(this, true);
    public sealed override string CustomBigBetaIconPath => CustomBigIconPath;
}
