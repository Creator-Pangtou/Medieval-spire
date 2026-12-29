using System;
using System.Threading.Tasks;
using System.Linq;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using TrainerMod.Content.Powers;

namespace TrainerMod.Content.Monsters;

/// <summary>地面野兽按召唤顺序填空，飞行野兽使用独立的空中站位。</summary>
public enum BeastAnchor
{
    Ground,
    Overhead = 3,
}

/// <summary>
/// 所有野兽的基类。
///
/// ## 共同点
///  · 是**宠物**（<see cref="CustomPetModel"/>）：`PlayerCmd.AddPet` 召唤，`Creature.PetOwner` 指向主人；
///  · 没有自己的意图/行动（`NOTHING_MOVE`），行动完全由指令驱动；
///  · 有一个 <see cref="BeastCommandPower"/> 承载指令栏；
///  · **可以被击中**（不覆写 `ShouldAllowHitting`）—— 这样荆棘反伤能打到它们；
///    而原版敌人只会把 `PlayerCreatures`（真人玩家）当攻击目标，所以不会被敌人普攻。
///
/// ## 站位
/// 见 <see cref="BeastAnchor"/> 与 <c>BeastLayout</c>：固定锚点，不参与原版的宠物自动摆位。
/// </summary>
public abstract class BeastModel(int hp, BeastAnchor anchor) : CustomPetModel(true)
{
    private readonly int _hp = hp;
    public override int MinInitialHp => _hp;

    public override int MaxInitialHp => _hp;

    public override bool ShouldShowInCompendium => false;

    public override bool HasDeathSfx => false;

    public int CommandSlotCount => 1;

    /// <summary>站位类别。</summary>
    public BeastAnchor Anchor => Ancient?.Anchor ?? anchor;
    internal AncientForm? Ancient { get; set; }
    internal AncientBeastPower? AncientTrait { get; set; }
    public override MegaCrit.Sts2.Core.Localization.LocString Title => Ancient is { } form
        ? L10NMonsterLookup("TRAINERMOD-" + form.Id.ToUpperInvariant() + "_MODEL.name") : base.Title;

    /// <summary>视觉缩放（借来的原版模型大小不一，用它调到合适体量）。</summary>
    public virtual float VisualScale => 1f;

    /// <summary>
    /// 借来的模型是不是**朝左**的（敌人模型都朝左）。玩家侧的野兽要朝右，为 true 时水平镜像。
    /// </summary>
    public virtual bool FlipHorizontally => false;

    /// <summary>
    /// 这只野兽身上挂哪个状态 power（狼/鹰/熊各一个，描述取自设计稿的野兽条目）。
    /// ⚠️ 必须返回**可变副本**（模型会被 Apply 到具体生物上）。
    /// </summary>
    public abstract PowerModel CreateCommandPower();

    /// <summary>这只野兽是不是某个玩家的（活着的）宠物。</summary>
    public bool IsOwnedBy(Player? owner)
    {
        return owner != null && Creature != null && Creature.IsAlive && Creature.PetOwner == owner;
    }

    // Sandpit snapshots the party, kills the player, then hides each pet's node.
    // The nested Kill below must leave that node available for the rest of the snapshot.
    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature) =>
        creature != Creature || creature.PetOwner?.Creature.IsDead != true ||
        creature.CombatState?.Enemies.Any(enemy => enemy.Monster is TheInsatiable && enemy.IsAlive) != true;

    /// <summary>
    /// 野兽死亡时把指令还回手牌。
    ///
    /// 真正的实现挂在 <see cref="BeastCommandPower"/> 上；这里只是**兜底**：
    /// 万一某个版本先移除 power 再调怪物钩子，槽里的牌也不至于人间蒸发（先清空者生效，重复调用是空操作）。
    /// </summary>
    internal Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented) return Task.CompletedTask;
        // 每只在场野兽只响应自己的主人。原生 Kill 负责死亡动画、移除和死亡钩子。
        if (creature.IsDead && IsOwnedBy(creature.Player) && Creature.PetOwner?.Creature == creature)
            return CreatureCmd.Kill(Creature, force: true);
        if (creature != Creature) return Task.CompletedTask;
        var power = Systems.BeastCommands.GetCommandPower(Creature);
        return power is null or ExperimentStagePower { CanRevive: true }
            ? Task.CompletedTask
            : Systems.BeastCommands.ReturnAllCommands(choiceContext, power);
    }
}
