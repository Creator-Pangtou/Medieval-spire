using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;

namespace TrainerMod.Content.Monsters;

/// <summary>
/// 熊：20 血，单指令栏。
///
/// 熊每次失去生命值时获得本能。
/// </summary>
public sealed class BearModel : BeastModel
{
    public BearModel() : base(hp: 18, anchor: BeastAnchor.Ground) { }

    /// <summary>借原版 `ceremonial_beast`（大型四足兽，体量与熊最接近）。</summary>
    public override string? CustomVisualPath => SceneHelper.GetScenePath("creature_visuals/ceremonial_beast");

    // 以脚底为原点等比缩放。站姿高度约 308，脚底比驯兽师低 10，头顶仍高于其 278 的边界。
    public override float VisualScale => 0.87f;

    /// <summary>借来的 `ceremonial_beast` 是敌人模型，脸朝左；镜像成朝右。</summary>

    /// <summary>借来的脊柱动画名不确定，先全部指到 idle，换真美术时再补 attack/cast 名。</summary>
    public override MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals? CreateCustomVisuals()
        => TrainerMod.UI.CombatVisuals.Create("bear", .272f, 288, 354);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        if (controller.HasAnimation("death") && controller.HasAnimation("idle_loop"))
            return SetupAnimationState(controller, "idle_loop", "death", false, "hurt", false, "attack", false, "cast", false);
        return SetupAnimationState(controller, "idle_loop");
    }

    public override PowerModel CreateCommandPower() => ModelDb.Power<BearCommandPower>().ToMutable();
}
