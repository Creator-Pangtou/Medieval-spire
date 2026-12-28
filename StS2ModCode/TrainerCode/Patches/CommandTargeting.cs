using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace TrainerMod.Patches;

internal static class CommandTargeting
{
    private static readonly FieldInfo? CurrentPlay = AccessTools.Field(typeof(NPlayerHand), "_currentCardPlay");
    internal static bool HasPlayField => CurrentPlay != null;

    internal static bool IsMousePlay(CardModel card) =>
        NPlayerHand.Instance is { InCardPlay: true } hand &&
        CurrentPlay?.GetValue(hand) is NMouseCardPlay play && play.Holder?.CardModel == card;

    // Native targeting completes after LerpToMouse. Keep even a miss, so moving
    // across a slot after confirmation cannot redirect a normal play either.
    private static readonly ConditionalWeakTable<NMouseCardPlay, DropChoice> Choices = new();

    internal sealed class DropChoice(TargetMode mode)
    {
        internal bool Confirmed { get; private set; }
        internal Creature? Target { get; private set; }

        internal Creature? Track(CardModel card, Vector2? position = null)
        {
            if (!Confirmed)
                Target = UI.CommandSlotBar.CommandDrop(card.Owner, position, snap: true, latched: Target);
            return Target;
        }

        internal void Record(bool pressed, Creature? target)
        {
            if (Confirmed || mode != (pressed ? TargetMode.ClickMouseToTarget : TargetMode.ReleaseMouseToTarget)) return;
            Confirmed = true;
            Target = target;
        }
    }

    internal static void Begin(NMouseCardPlay play, TargetMode mode)
    {
        Choices.AddOrUpdate(play, new DropChoice(mode));
        if (play.Holder?.CardModel is { } card) CommandDiagnostics.Trace(card, $"begin mode={mode}");
    }

    // 同一帧内可能先移入指令栏再松开，不能只依赖逐帧轮询。
    internal static void Record(NMouseCardPlay play, InputEventMouse input)
    {
        if (!Choices.TryGetValue(play, out var choice) || choice.Confirmed ||
            play.Holder?.CardModel is not { } card) return;
        var previous = choice.Target;
        var target = choice.Track(card, input.Position);
        if (input is not InputEventMouseButton button) return;
        choice.Record(button.Pressed, target);
        if (choice.Confirmed)
            CommandDiagnostics.Trace(card, $"confirm edge={(button.Pressed ? "press" : "release")} lostSnap={previous != null && target == null}", target, input.Position);
    }

    internal static Creature? Preview(NMouseCardPlay play) =>
        Choices.TryGetValue(play, out var choice) ? choice.Target : null;

    // 预览可以随鼠标移动。提交只使用本次手势，不能从全局手牌或其他玩家补取目标。
    internal static Creature? DropTarget(CardModel card) =>
        NPlayerHand.Instance is { InCardPlay: true } hand && CurrentPlay?.GetValue(hand) is NMouseCardPlay play &&
        play.Holder?.CardModel == card && Choices.TryGetValue(play, out var choice)
            ? choice.Track(card) : null;

    internal static bool TryFinish(NMouseCardPlay play, CardModel card, out Creature? target)
    {
        if (!Choices.TryGetValue(play, out var choice))
        {
            CommandDiagnostics.Trace(card, "submit missing-session", warning: true);
            target = null;
            return false;
        }
        Choices.Remove(play);
        target = choice.Track(card);
        CommandDiagnostics.Trace(card, choice.Confirmed ? "submit confirmed" : "submit live-pointer",
            target, warning: !choice.Confirmed);
        return true;
    }

    public static CardModel? DraggedCard
    {
        get
        {
            try
            {
                var hand = NPlayerHand.Instance;
                if (hand == null || !hand.InCardPlay) return null;
                return (CurrentPlay?.GetValue(hand) as NCardPlay)?.Holder?.CardModel;
            }
            catch
            {
                return null;
            }
        }
    }
}
