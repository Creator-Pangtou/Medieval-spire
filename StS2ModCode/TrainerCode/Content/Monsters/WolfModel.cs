using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;

namespace TrainerMod.Content.Monsters;

/// <summary>
/// 狼：12 血，你的回合结束时获得2点本能。
///
/// 独立版使用狼的 Spine 骨架，保留奥斯提场景作为缺资源时的后备。
/// </summary>
public sealed class WolfModel : BeastModel
{
    public WolfModel() : base(hp: 12, anchor: BeastAnchor.Ground) { }

    public override string? CustomVisualPath => SceneHelper.GetScenePath("creature_visuals/osty");

    public override MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals? CreateCustomVisuals()
        => TrainerMod.UI.CombatVisuals.Create("wolf", 0.175f, 237, 144);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        if (controller.HasAnimation("death") && controller.HasAnimation("idle_loop"))
            return SetupAnimationState(controller, "idle_loop", "death", false, "hurt", false, "attack", false, "cast", false);
        return SetupAnimationState(controller, "idle_loop", "die", false, "hurt", false, "attack", false, "cast", false);
    }

    public override PowerModel CreateCommandPower() => ModelDb.Power<WolfCommandPower>().ToMutable();
}
