using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using TrainerMod.Systems;

namespace TrainerMod.UI;

/// <summary>
/// 战斗房间里的"保险丝"：每 0.5 秒扫一遍当前所有生物节点，把野兽头顶的指令栏补建/同步一次。
///
/// 原实现的挂件靠 `Refresh` 驱动；<see cref="CommandSlotBar.Refresh"/> 内部已经做了
/// "内容没变就直接返回"，所以这里定时调它只是兜底（挂载时机、栏位数变化、内容变化都能被吃掉）。
/// </summary>
public partial class SlotBarKeeper : Node
{
    public const string NodeName = "TrainerSlotBarKeeper";

    private double _scanTimer;

    public static void EnsureInstalled(Node? room)
    {
        try
        {
            if (room == null || !GodotObject.IsInstanceValid(room)) return;
            if (room.GetNodeOrNull<SlotBarKeeper>(NodeName) != null) return;
            var keeper = new SlotBarKeeper { Name = NodeName };
            room.AddChild(keeper);
            // The standalone build references GodotSharp without Godot's script generators.
            // Subscribe explicitly so dragging works even while NTargetManager is idle.
            var tree = room.GetTree();
            tree.ProcessFrame += keeper.Tick;
            keeper.TreeExiting += () => tree.ProcessFrame -= keeper.Tick;
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] slot keeper install failed: {e.Message}", 2);
        }
    }

    private void Tick()
    {
        double delta = GetProcessDeltaTime();
        CommandSlotBar.UpdateTargetFrames(delta);
        _scanTimer += delta;
        if (_scanTimer < 0.5) return;
        _scanTimer = 0;

        try
        {
            var room = NCombatRoom.Instance;
            if (room == null) return;

            foreach (var node in room.CreatureNodes.ToList())
            {
                var creature = node?.Entity;
                if (creature == null || BeastLayout.Remote(creature.PetOwner ?? creature.Player)) continue;
                CommandSlotBar.CheckWidget(creature);
            }
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] slot keeper scan failed: {e.Message}", 2);
        }
    }
}
