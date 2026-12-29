using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Content.Monsters;

namespace TrainerMod.Systems;

/// <summary>飞行野兽共用独立的上方站位，地面野兽仍按召唤顺序分配。</summary>
public static class BeastLayout
{
    internal static bool Remote(Player? owner) =>
        owner != null && LocalContext.NetId is { } local && owner.NetId != local;

    // 出战阵容确定后按生物保存原始站位。死亡留下空位，窗口大小改变时仍可重新计算坐标。
    internal sealed record Place(int Index, int Count, int Elephant);
    private static readonly ConditionalWeakTable<Creature, Place> Places = new();

    private static bool IsLarge(Creature pet) => pet.Monster is BeastModel { Ancient: { } form }
        ? form.Anchor == BeastAnchor.Ground : pet.Monster is ElephantModel;

    internal static void LockFormation(Player owner)
    {
        foreach (var lane in BeastCommands.GetBeasts(owner).Where(c => c.Monster is BeastModel)
                     .GroupBy(c => ((BeastModel)c.Monster!).Anchor))
        {
            var members = lane.OrderBy(c => BeastCommands.GetCommandPower(c)?.Rank).ToArray();
            int elephant = Array.FindIndex(members, c => IsLarge(c));
            for (int i = 0; i < members.Length; i++)
                Places.AddOrUpdate(members[i], new Place(i, members.Length, elephant));
        }
    }

    // 飞行野兽的指令栏要低于遗物栏，同时为下方的地面野兽留出血条间距。
    private const float FlyingHeight = 308f;

    internal static Vector2 FlyingOffset(bool hawk, bool paired, bool hasPlayerSlot, bool first = false)
    {
        // Keep the central lane clear for the helm, whip windup and primal command slot.
        float side = hasPlayerSlot ? 192f : paired ? 174f : 152f;
        return new Vector2((paired ? first : !hawk) ? side : -side, -FlyingHeight);
    }

    public const string PlayerSlotBarNodeName = "TrainerPlayerCommandSlots";

    // 地面单独从右向左排列。阵型加成始终按完整队伍的排位结算。
    internal static Vector2 RankedGround(int index, int count, float left, float right, int elephant)
    {
        const float gap = 104f;
        float front = right - (elephant == 0 ? 192f : 144f);
        float rear = left - (elephant == count-1 ? 192f : 144f);
        // 多人模式的角色可能贴近中线，此时优先给指令栏和本能数字留出空间。
        if (right < gap + 48 && left >= count * gap + 48)
            return new Vector2(-(index+1)*Math.Clamp(rear/count,gap,158f), index switch {0=>40,1=>16,_=>-16});
        if (count < 3)
            return index == 0 ? new Vector2(Math.Clamp(front,gap,184f),40)
                              : new Vector2(-Math.Clamp(rear,gap,268f),16);
        if (front < 2*gap && left >= 2*gap+48)
            return index switch {
                0 => new Vector2(Math.Clamp(front,gap,184f),40),
                1 => new Vector2(-Math.Clamp(rear/2,gap,184f),16),
                _ => new Vector2(-Math.Clamp(rear,2*gap,364f),-16)
            };
        return index switch {
            0 => new Vector2(Math.Clamp(front,2*gap,364f),-16),
            1 => new Vector2(Math.Clamp(front/2,gap,184f),40),
            _ => new Vector2(-Math.Clamp(rear,gap,268f),16)
        };
    }

    // 帝皇蟹把玩家居中，左右两钳之间都可以站人。坐标与玩家同属战斗画布，
    // 不再乘一次 0.75 的镜头缩放。中央给角色、左侧格挡图标及状态栏留白。
    internal static Vector2 CrabOffset(Place place, bool flying, bool hawk)
    {
        if (flying)
        {
            // 上层的血条和状态图标避开下层指令栏，原始形态的指令留在正中。
            bool right = place.Count > 1 ? place.Index == 0 : !hawk;
            return new Vector2(right ? 192f : -192f, -408f);
        }

        if (place.Count < 3)
            return place.Index == 0 ? new Vector2(324f, 24f) : new Vector2(-324f, 12f);

        // 三只地面野兽时前排稍靠后景，保持排位从右向左和原有绘制顺序。
        return place.Index switch
        {
            0 => new Vector2(508f, -44f),
            1 => new Vector2(260f, 36f),
            _ => new Vector2(-324f, 12f)
        };
    }

    internal static bool IsNearRight(Place place, float offsetX) =>
        place.Count == 3 && place.Index == 1 && offsetX > 0;

    private static void DrawAboveFarRight(NCreature near, Player owner)
    {
        // Godot draws later siblings on top. Keep the combat order and UI Z layers intact.
        var farBeast = BeastCommands.GetBeasts(owner).FirstOrDefault(c =>
            c.Monster is BeastModel { Anchor: BeastAnchor.Ground } &&
            Places.TryGetValue(c, out var place) && place.Index == 0);
        var far = GetBeastNode(farBeast);
        if (far == null || far.GetParent() != near.GetParent() || near.GetIndex() > far.GetIndex()) return;
        near.GetParent().MoveChild(near, far.GetIndex());
    }

    public static NCreature? GetBeastNode(Creature? creature)
    {
        if (creature == null) return null;
        var room = NCombatRoom.Instance;
        return room?.GetCreatureNode(creature);
    }

    /// <summary>把一批生物节点里的野兽按固定锚点摆好。</summary>
    public static void ArrangeAll(IEnumerable<NCreature>? nodes)
    {
        try
        {
            if (nodes == null) return;
            foreach (var node in nodes.ToList())
            {
                ArrangeOne(node?.Entity);
            }
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] beast layout failed: {e.Message}", 2);
        }
    }

    public static void ArrangeOne(Creature? beast)
    {
        try
        {
            if (beast == null) return;
            if (BeastCommands.AsBeast(beast) is not { } model) return;

            var room = NCombatRoom.Instance;
            if (room == null) return;

            var beastNode = room.GetCreatureNode(beast);
            if (beastNode == null || !GodotObject.IsInstanceValid(beastNode)) return;

            //位置要跟着重排走：先作废旧坐标，再重建挂件（原实现的 Refresh 会重算位置）。
            UI.CommandSlotBar.ForgetPosition(beast);

            var owner = beast.PetOwner;
            if (Remote(owner))
            {
                beastNode.Hide();
                return;
            }
            var ownerNode = owner == null ? null : room.GetCreatureNode(owner.Creature);
            if (ownerNode == null || !GodotObject.IsInstanceValid(ownerNode)) return;

            bool overheadSlot = ownerNode.GetNodeOrNull<Control>(PlayerSlotBarNodeName) != null;
            if (beast.IsDead || beastNode.IsPlayingDeathAnimation) return;
            if (!Places.TryGetValue(beast, out var place))
            {
                var lane = BeastCommands.GetBeasts(owner!)
                    .Where(p => p.Monster is BeastModel other && other.Anchor == model.Anchor)
                    .OrderBy(p => BeastCommands.GetCommandPower(p)?.Rank is > 0 and var rank ? rank : 4)
                    .ToArray();
                place = new Place(Array.IndexOf(lane, beast), lane.Length, Array.FindIndex(lane, p => IsLarge(p)));
                if (place.Index < 0) return;
            }
            Vector2 offset;
            if (model.Anchor == BeastAnchor.Overhead && place.Count == 3)
            {
                // Keep all three slots distinct while reserving the central player slot.
                offset = new Vector2(place.Index switch { 0 => 302f, 1 => 104f, _ => -208f },
                    beast.CombatState?.Encounter is KaiserCrabBoss ? -408f : -FlyingHeight);
            }
            else if (beast.CombatState?.Encounter is KaiserCrabBoss)
            {
                offset = CrabOffset(place, model.Anchor == BeastAnchor.Overhead, model is HawkModel { Ancient: null });
            }
            else if (model.Anchor == BeastAnchor.Overhead)
            {
                offset = FlyingOffset(model is HawkModel { Ancient: null }, place.Count > 1, overheadSlot, place.Index == 0);
            }
            else
            {
                // 使用相同画布坐标系测量屏幕边缘和中线，不移动玩家或缩放野兽。
                float left = 480f, right = 480f;
                if (ownerNode.IsInsideTree())
                {
                    var canvas = ownerNode.GetGlobalTransformWithCanvas();
                    float unit = canvas.X.Length();
                    var viewport = ownerNode.GetViewportRect();
                    if (unit > 0 && viewport.Size.X > 0 && canvas.Origin.X > viewport.Position.X)
                    {
                        left = (canvas.Origin.X - viewport.Position.X) / unit;
                        right = (viewport.GetCenter().X - canvas.Origin.X) / unit;
                    }
                }
                offset = RankedGround(place.Index, place.Count, left, right, place.Elephant);
            }

            beastNode.Position = ownerNode.Position + offset;
            if (model.Anchor == BeastAnchor.Ground && IsNearRight(place, offset.X))
                DrawAboveFarRight(beastNode, owner!);

            //缩放只作用在**视觉子节点**上：`NCreature.Scale` 会连同挂在它上面的头顶指令栏一起缩放，
            //那样槽会被拉变形、位置也跑偏。X 取负 = 水平镜像（敌人模型朝左，玩家侧的野兽要朝右）。
            if (beastNode.Visuals is { } visuals)
            {
                if (model.Ancient is { } form)
                    form.Bind(beastNode);
                else
                    visuals.Scale = new Vector2(model.FlipHorizontally ? -model.VisualScale : model.VisualScale, model.VisualScale);
            }

            // 血条：`NCreature._Ready` 里已经 AnimateIn 过一次，但宠物被重新摆位/缩放后
            // 偶尔会停在隐藏态。这里显式点亮（只影响本机显示）。
            var healthBar = beastNode.GetNodeOrNull<Control>("%HealthBar");
            if (healthBar != null && GodotObject.IsInstanceValid(healthBar))
            {
                healthBar.Visible = true;
                healthBar.Modulate = Colors.White;
            }


            //摆完位再建/挪槽，位置才对。
            UI.CommandSlotBar.Refresh(beast);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] beast placement failed: {e.Message}", 2);
        }
    }
}
