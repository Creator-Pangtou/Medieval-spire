using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode;
using TrainerMod.UI;

namespace TrainerMod.Patches;

internal static class CommandDiagnostics
{
    private const string Tag = "[TrainerCommand]";

    // 检查实际注册的补丁方法。同一目标上的其他模组补丁只作排查线索。
    internal static void Check(bool enabled, IEnumerable<MethodBase> methods)
    {
        try
        {
            Inspect(enabled, methods, line => MainFile.Logger.Info(line), line => MainFile.Logger.Warn(line));
            if (enabled)
            {
                string pile = $"{Tag} CommandPile id={(int)Content.Piles.CommandPile.CommandPileType}";
                if (Content.Piles.CommandPile.Registered) MainFile.Logger.Info($"{pile} registered");
                else MainFile.Logger.Info($"{pile} awaiting BaseLib registration, will recheck before delivery");
            }
        }
        catch (Exception ex) { MainFile.Logger.Warn($"{Tag} startup check error: {ex.GetBaseException().Message}"); }
    }

    internal static void Inspect(bool enabled, IEnumerable<MethodBase> methods, Action<string> report, Action<string> warn)
    {
        if (!enabled)
        {
            report($"{Tag} startup disabled");
            return;
        }
        (Type type, string method, int count)[] expected =
        [
            (typeof(CommandDragArrow), "Prefix", 1), (typeof(CommandDragArrow), "Postfix", 1),
            (typeof(CommandDropInput), "Prefix", 1), (typeof(CommandDragPosition), "Postfix", 1),
            (typeof(CommandSnapArrow), "Prefix", 1), (typeof(CommandSubmissionPatch), "Transpiler", 1),
            (typeof(CommandQueueDeliveryPatch), "Transpiler", 1),
            (typeof(CommandCanPlayPatch), "Postfix", 1), (typeof(CommandTargetCheckPatch), "Prefix", 1),
            (typeof(CommandManualCheckPatch), "Transpiler", 2), (typeof(CommandHandHighlightPatch), "Transpiler", 1),
            (typeof(IsValidTargetPatch), "Prefix", 1), (typeof(AllowedToTargetCreaturePatch), "Prefix", 1),
            (typeof(AllowedToTargetNodePatch), "Prefix", 1), (typeof(TargetHoverPollPatch), "Postfix", 1),
            (typeof(SlotSelectionFinishedPatch), "Postfix", 1), (typeof(CommandReleasePatch), "Prefix", 1)
        ];
        var counts = new Dictionary<(Type, string), int>();
        foreach (var original in methods.Distinct())
        {
            var info = Harmony.GetPatchInfo(original);
            if (info == null) continue;
            bool relevant = false;
            foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers))
            {
                if (patch.owner != MainFile.ModId || patch.PatchMethod.DeclaringType is not { } type ||
                    !expected.Any(e => e.type == type)) continue;
                var key = (type, patch.PatchMethod.Name);
                counts[key] = counts.GetValueOrDefault(key) + 1;
                relevant = true;
            }
            if (!relevant) continue;
            var others = info.Owners.Where(id => id != MainFile.ModId).ToArray();
            if (others.Length > 0)
                report($"{Tag} shared={original.DeclaringType?.Name}.{original.Name} owners={string.Join(",", others)}");
        }
        var issues = new List<string>();
        foreach (var (type, method, count) in expected)
        {
            int actual = counts.GetValueOrDefault((type, method));
            if (actual != count) issues.Add($"{type.Name}.{method}={actual}/{count}");
        }
        if (!CommandTargeting.HasPlayField) issues.Add("NPlayerHand._currentCardPlay");
        if (AccessTools.Method(typeof(NCardPlay), "CenterCard", Type.EmptyTypes) == null)
            issues.Add("NCardPlay.CenterCard");
        var module = typeof(CommandDiagnostics).Module;
        string build = $"build={module.ModuleVersionId} game={typeof(CardModel).Module.ModuleVersionId} " +
            $"BaseLib={typeof(BaseLib.Abstracts.CustomCardPoolModel).Assembly.GetName().Version} Harmony={typeof(Harmony).Assembly.GetName().Version}";
        if (issues.Count == 0) report($"{Tag} startup OK hooks={counts.Values.Sum()} {build}");
        else warn($"{Tag} startup FAIL {string.Join(", ", issues)} {build}");
    }

    // 只在手势边界和交付时读取信息，不在逐帧悬停或 CanPlay 查询中写日志。
    internal static void Trace(CardModel card, string stage, Creature? target = null,
        Vector2? point = null, bool warning = false)
    {
        try
        {
            string slots = point.HasValue ? $" pointer={point.Value} {CommandSlotBar.DescribeSlots(card.Owner)}" : "";
            string line = $"{Tag} card={card.Id.Entry}#{RuntimeHelpers.GetHashCode(card):x} {stage} target={target?.LogName ?? "none"}{slots}";
            if (warning) MainFile.Logger.Warn(line);
            else MainFile.Logger.Info(line);
        }
        catch (Exception) { /* 日志不可阻断出牌。 */ }
    }
}
