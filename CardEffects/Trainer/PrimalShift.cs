using System;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using TrainerMod.Content.Powers;
using TrainerMod.UI;


namespace MedievalSpire.CardEffects.Trainer;

// One presentation per active power. Never wait on the renderer from a card action.
internal sealed class PrimalShift
{
    readonly NCreature node;
    readonly NCreatureVisuals human;
    readonly CreatureAnimator? driver;
    readonly Node2D originalBody;
    readonly Vector2 originalScale;
    readonly Color originalColor;
    NCreatureVisuals? beast;
    Node2D? back, front, silhouette;
    bool ended, switched;

    PrimalShift(NCreature owner)
    {
        node = owner;
        human = node.Visuals;
        driver = node._spineAnimator;
        originalBody = human.GetNode<Node2D>("%Visuals");
        originalScale = originalBody.Scale;
        originalColor = originalBody.Modulate;
    }

    internal static PrimalShift? Start(PrimalFormPower power)
    {
        PrimalShift? state = null;
        try
        {
            if (power.Owner.Player?.Character is not TrainerMod.Content.Trainer ||
                NCombatRoom.Instance?.GetCreatureNode(power.Owner) is not { } actor ||
                !actor.IsInsideTree() || !actor.Entity.IsAlive || !actor.Visuals.HasSpineAnimation) return null;
            state = new PrimalShift(actor);
            state.Begin();
            return state;
        }
        catch (Exception e)
        {
            GD.PushWarning("[PrimalForm] " + e.Message);
            state?.Stop();
            return null;
        }
    }

    static bool Live(Node? n) => GodotObject.IsInstanceValid(n) && !n!.IsQueuedForDeletion();

    void Begin()
    {
        beast = CombatVisuals.Create("trainer_beast", .232f, 218, 278, -5)
            ?? throw new InvalidOperationException("Missing trainer_beast visuals");
        beast.Hide();
        node.AddChild(beast);
        node.MoveChild(beast,human.GetIndex());
        if (!beast.HasSpineAnimation) throw new InvalidOperationException("Missing Spine body");
        node.TreeExiting += Stop;
        if (!Bootstrap.Enabled || !PrimalArt.Ready()) { SwitchBody(); return; }

        back = new Node2D { Name = "PrimalSpirit" };
        front = new Node2D { Name = "PrimalClaws" };
        node.AddChild(back);
        node.MoveChild(back,beast.GetIndex());
        var pose = new Node2D { Name = "PrimalShadow", TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        silhouette = pose;
        node.AddChild(pose);
        node.MoveChild(pose,human.GetIndex()+1);
        node.AddChild(front);
        node.MoveChild(front,pose.GetIndex()+1);
        var spirit = new PrimalArt(back, true);
        var claws = new PrimalArt(front, false);
        float time = 0;
        pose.Draw += () => PrimalArt.Pose(pose, time);
        back.Draw += () => spirit.Paint(time);
        front.Draw += () => claws.Paint(time);
        bool fast = SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
        front.CreateTween().TweenMethod(Callable.From<float>(t => { time=t; Tick(t); }),
            0f,1f,fast ? PrimalArt.Fast : PrimalArt.Normal);
    }

    void SwitchBody()
    {
        if (switched || beast == null || node.Visuals != human) return;
        beast.Transform = human.Transform;
        beast.Modulate = human.Modulate;
        var controller = beast.SpineBody ?? throw new InvalidOperationException("Missing Spine controller");
        var animator = node.Entity.Player!.Character.GenerateAnimator(controller,node.Entity)
            ?? throw new InvalidOperationException("No beast animation controller");
        node.Visuals = beast;
        switched = true;
        node._spineAnimator = animator;
        node.ConnectSpineAnimatorSignals();
        beast.Visible = human.Visible;
        human.Hide();
    }

    void Tick(float t)
    {
        if (ended || front == null || back == null || silhouette == null) return;
        try
        {
            if (!Live(node) || !Live(human) || !Live(beast) ||
                node.Visuals != (switched ? beast : human)) { Stop(); return; }
            if (!node.Entity.IsAlive) { ClearFx(); return; }
            if (t >= PrimalArt.Switch) SwitchBody();
            var visual = node.Visuals;
            if (t>=1) { ClearFx(); return; }
            var body = visual.GetNode<Node2D>("%Visuals");
            body.Modulate = (switched ? Colors.White : originalColor) * new Color(1,1,1,PrimalArt.BodyAlpha(t));
            back.Transform = silhouette.Transform = front.Transform = visual.Transform;
            silhouette.QueueRedraw();
            back.QueueRedraw();
            front.QueueRedraw();
        }
        catch (Exception e) { GD.PushWarning("[PrimalForm] " + e.Message); Stop(); }
    }

    void ClearFx()
    {
        if (Live(front)) front!.QueueFree();
        if (Live(back)) back!.QueueFree();
        if (Live(silhouette)) silhouette!.QueueFree();
        back = front = silhouette = null;
        if (Live(originalBody))
        {
            originalBody.Scale = originalScale;
            originalBody.Modulate = originalColor;
        }
        if (Live(beast)) ResetBody(beast!, .232f);
    }

    static void ResetBody(NCreatureVisuals visual,float scale)
    {
        if (visual.GetNodeOrNull<Node2D>("%Visuals") is not { } body) return;
        body.Modulate = Colors.White;
        body.Scale = Vector2.One * scale;
    }

    internal void Removed()
    {
        // A lethal hit already started the beast's death track. Let it finish on this body.
        if (switched && Live(node) && node.Entity.IsDead) { ClearFx(); return; }
        Stop();
    }

    internal void Stop()
    {
        if (ended) return;
        ended = true;
        if (GodotObject.IsInstanceValid(node))
        {
            node.TreeExiting -= Stop;
            if (switched && node.Visuals == beast && Live(human) && Live(beast))
            {
                human.Transform = beast!.Transform;
                human.Modulate = beast.Modulate;
                human.Visible = beast.Visible;
                node.Visuals = human;
                node._spineAnimator = driver;
            }
        }
        ClearFx();
        if (Live(beast)) { beast!.Hide(); beast.QueueFree(); }
    }
}
