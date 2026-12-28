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
/// 鹰：15 血，1 个指令栏位，回合结束时执行各栏指令。栏内指令具有重放 1 和消耗。
///
/// ## 为什么用 <c>BeforeSideTurnEnd</c> 而不是 `AfterSideTurnEnd`
/// ① 0.107 与 0.111 **都没有** `AfterPlayerTurnEnd` 这种钩子，只有 `Before/AfterSideTurnEnd`；
/// ② 用 Before 才能让「全体进攻」这类"本回合力量"在随后的 After（临时力量的移除时机）之前吃到。
///
/// ⚠️ `participants` 里**只有正在结束回合的玩家**，不含宠物。所以判据必须是
/// `participants.Contains(Creature.PetOwner.Creature)`，照抄原版 `participants.Contains(Owner)`
/// 会让鹰永远不动。
/// </summary>
public sealed class HawkModel : BeastModel
{
    public HawkModel() : base(hp: 10, anchor: BeastAnchor.Overhead) { }

    /// <summary>借原版小鸟 `byrdpip`（会跟随玩家的飞行单位）。</summary>
    public override string? CustomVisualPath => SceneHelper.GetScenePath("creature_visuals/byrdpip");

    public override float VisualScale => 0.9f;

    /// <summary>借来的脊柱动画名不确定，先全部指到 idle，换真美术时再补 attack/cast 名。</summary>
    public override MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals? CreateCustomVisuals()
        => TrainerMod.UI.CombatVisuals.Create("hawk", .171f, 247, 155);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        if (controller.HasAnimation("death") && controller.HasAnimation("idle_loop"))
            return SetupAnimationState(controller, "idle_loop", "death", false, "hurt", false, "attack", false, "cast", false);
        return SetupAnimationState(controller, "idle_loop");
    }

    public override PowerModel CreateCommandPower() => ModelDb.Power<HawkCommandPower>().ToMutable();
}
