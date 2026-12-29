#nullable disable
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Nodes.Combat;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MedievalSpire.CardEffects.CyanPlague;

internal static class Entry
{
    // 0.111 也提供移除中的节点列表，按新版的查找顺序处理死亡传播。
    static NCreature FindCreature(NCombatRoom room, Creature creature) =>
        room == null || creature == null ? null :
        room.GetCreatureNode(creature) ?? room.RemovingCreatureNodes.FirstOrDefault(n => n.Entity == creature);

    sealed class Branch
    {
        public Creature Target;
        public Vector2 End;
        public int Initial, WaitFrames;
        public float Hit = -1, Born; public bool Late, Located;
    }
    sealed class Wave
    {
        public Node2D Ink;
        public float Time;
        public readonly System.Collections.Generic.List<Branch> Branches = new();
        public System.Threading.Tasks.Task Resolution;
        public bool Closed;
        public readonly System.Collections.Generic.Dictionary<Creature, Branch> ByTarget = new();
        public Action<Creature, bool> AddTarget;
    }
    static readonly ConditionalWeakTable<Creature, Wave> Active = new();
    static readonly System.Collections.Generic.List<Wave> Waves = new();
    static int Amount(Creature c) => c.GetPower<PlaguePower>()?.Amount ?? 0;
    // Sample once per effect so changing preferences cannot move an active animation backward.
    static float PlaybackRate()
    {
        var mode = MegaCrit.Sts2.Core.Saves.SaveManager.Instance.PrefsSave.FastMode;
        return mode is MegaCrit.Sts2.Core.Settings.FastModeType.Fast or MegaCrit.Sts2.Core.Settings.FastModeType.Instant ? 2f : 1f;
    }
    // Limit only drawing, in real seconds even in fast mode. Tween and impact clocks keep advancing.
    sealed class PaintBudget(Creature actor)
    {
        public readonly bool Lite = actor?.CombatState?.Players.Count > 1;
        int lastFrame = -1;
        public bool Due(float seconds)
        {
            if (!Lite) return true;
            int frame = (int)(seconds * 30 + .0001f);
            if (frame == lastFrame) return false;
            lastFrame = frame;
            return true;
        }
    }
    internal static void Initialize(Harmony h)
    {
        try
        {

            h.Patch(AccessTools.Method(typeof(NHealthBar), "RefreshForeground"),
                postfix: new HarmonyMethod(typeof(Entry), nameof(Bar)) { priority = 0 });
            GD.Print("[CyanPlague] 0.8.2 ready");
        }
        catch (Exception e) { GD.PushWarning("[CyanPlague] " + e); }
    }
    // 只监听这一段疫病伤害的目标。独立作用域保证嵌套伤害不会重复播放。
    static readonly System.Threading.AsyncLocal<TickScope> Pending = new();
    internal static IDisposable BeginTick(Creature target) => Bootstrap.Enabled ? new TickScope(target) : null;
    sealed class TickScope : IDisposable
    {
        readonly TickScope previous = Pending.Value;
        readonly Creature target;
        public TickScope(Creature target)
        {
            this.target = target;
            Pending.Value = this;
            target.CurrentHpChanged += Changed;
        }
        void Changed(int before, int after)
        {
            if (Pending.Value != this || before <= after) return;
            target.CurrentHpChanged -= Changed;
            Burst(target, before - after);
        }
        public void Dispose()
        {
            target.CurrentHpChanged -= Changed;
            Pending.Value = previous;
        }
    }
    static void Burst(Creature target, int loss)
    {
        Node2D ink = null;
        try
        {
            var room = NCombatRoom.Instance;
            var node = FindCreature(room, target);
            if (!GodotObject.IsInstanceValid(node)) return;
            ink = new Node2D { Name = "PlagueRupture" };
            room.CombatVfxContainer.AddChild(ink);
            ink.GlobalPosition = node.VfxSpawnPosition;
            float t = 0, s = (.78f + MathF.Min(.42f, MathF.Sqrt(loss) * .08f)) * (target.IsAlive ? 1 : .86f);
            var paint = new PaintBudget(target);
            float duration = .36f / PlaybackRate();
            ink.Draw += () => Rupture(ink, t, s, loss * .61f, paint.Lite);
            var tween = ink.CreateTween();
            tween.TweenMethod(Callable.From<float>(v => { t = v; if (paint.Due(v * duration)) ink.QueueRedraw(); }), 0f, 1f, duration);
            tween.TweenCallback(Callable.From(() => ink.QueueFree()));
            GD.Print($"[CyanPlague] rupture hp={loss}");
        }
        catch (Exception e) { ink?.QueueFree(); GD.PushWarning("[CyanPlague] " + e.Message); }
    }
    static void Rupture(Node2D n, float t, float s, float phase, bool lite)
    {
        if (t >= 1) return;
        float a = 1 - t, flash = Sat(1 - t * 4.5f), open = 1 - a * a * a;
        for (int i = 0; i < 11; i++)
        {
            float z = phase + i * 2.4f;
            var p = Vector2.FromAngle(z) * ((10 + 32 * open) * s) + Vector2.Up * (t * t * 40);
            float r = (15 + 6 * Sin(z * 5)) * s;
            n.DrawCircle(p, r * 1.56f, Mist(a * .17f));
            n.DrawCircle(p, r, Ink(a * .76f));
        }
        // Uneven fissures peel away from the center, leaving droplets under gravity.
        for (int i = 0; i < (lite ? 7 : 13); i++)
        {
            float z = phase + i * 2.4f, len = (72 + 29 * Sin(i * 15.2f + phase)) * s;
            var d = Vector2.FromAngle(z);
            var side = d.Orthogonal();
            float head = .28f + .72f * open;
            var prev = d * (head * len);
            for (int j = 1; j <= 6; j++)
            {
                float f = j / 6f;
                var p = d * (len * head * (1 - f * a)) + side * (Sin(j * 3.7f + z) * 10 * f * a * s);
                float width = (.7f + 6 * f) * s;
                n.DrawLine(prev, p, Ink(.94f * a), width + 3, true);
                n.DrawLine(prev, p, Acid(a * a), width, true);
                if (flash > 0 && f > .5f) n.DrawLine(prev, p, new Color(.7f, 1f, .94f, flash), width * .44f, true);
                prev = p;
            }
            var drop = d * (len * (.35f + open)) - Vector2.Up * (62 * t * t);
            n.DrawCircle(drop, 4 * s * a, Ink(a));
            n.DrawCircle(drop, 2.3f * s * a, Acid(a));
        }
        if (flash > 0)
        {
            n.DrawCircle(Vector2.Zero, 32 * s * flash, Acid(flash * .69f));
            n.DrawCircle(Vector2.Zero, 14 * s * flash, new Color(.72f, 1, .96f, flash));
        }
    }
    // 仅观察已有传播任务，不延迟或替换其结算。
    internal static void TrackDeath(Creature source, System.Threading.Tasks.Task resolution)
    {
        if (Active.TryGetValue(source, out var wave)) wave.Resolution = resolution;
    }
    static void Bar(Creature ____creature)
    {
        if (____creature == null || Waves.Count == 0) return;
        try
        {
            foreach (var w in Waves)
            {
                if (!w.ByTarget.TryGetValue(____creature, out var b))
                {
                    if (w.Closed) continue;
                    w.AddTarget(____creature, true);
                    if (!w.ByTarget.TryGetValue(____creature, out b)) continue;
                }
                if (b.Hit < 0 && Amount(b.Target) > b.Initial) Impact(w, b, "bar");
            }
        }
        catch (Exception e) { GD.PushWarning("[CyanPlague] " + e.Message); }
    }
    static void Impact(Wave w, Branch b, string reason)
    {
        b.Hit = w.Time;
        w.Ink.QueueRedraw();
        GD.Print($"[CyanPlague] {reason} impact at {w.Time:F3}s");
    }
    sealed class Shield
    {
        public Node2D Ink;
        public float Pulse, Direction;
    }
    static readonly ConditionalWeakTable<Creature, Shield> Shields = new();
    internal static void Ward(PlagueAuraPower power)
    {
        if (!Bootstrap.Enabled) return;
        Node2D ink = null;
        try
        {
            var owner = power.Owner;
            var room = NCombatRoom.Instance;
            var actor = room?.GetCreatureNode(owner);
            if (!GodotObject.IsInstanceValid(actor)) return;
            if (Shields.TryGetValue(owner, out var prior))
            {
                if (GodotObject.IsInstanceValid(prior.Ink)) prior.Ink.QueueFree();
                Shields.Remove(owner);
            }
            ink = new Node2D { Name = "CyanPlagueWard" };
            room.CombatVfxContainer.AddChild(ink);
            var ward = new Shield { Ink = ink };
            Shields.Add(owner, ward);
            ink.TreeExiting += () =>
            {
                if (Shields.TryGetValue(owner, out var current) && current == ward) Shields.Remove(owner);
            };
            float clock = 0, previous = 0, radius = 150, opacity = 0;
            var paint = new PaintBudget(owner);
            float rate = PlaybackRate();
            ink.Draw += () => DrawWard(ward, clock, radius, opacity);
            var tw = ink.CreateTween().SetLoops();
            tw.TweenMethod(Callable.From<float>(t =>
            {
                try
                {
                    float dt = (t >= previous ? t - previous : 10 - previous + t) * rate;
                    previous = t;
                    clock += dt;
                    bool held = owner.IsAlive && owner.Powers.Contains(power);
                    opacity = held ? Sat(opacity + dt * 5.5f) : Sat(opacity - dt * 5);
                    if ((!held && opacity <= 0) || !GodotObject.IsInstanceValid(actor)) { ink.QueueFree(); return; }
                    var top = actor.GetTopOfHitbox();
                    var bottom = actor.GetBottomOfHitbox();
                    radius = Math.Clamp(MathF.Max(actor.Hitbox.Size.X * .54f, (bottom - top).Length() * .58f), 108, 340) * .8f;
                    ink.GlobalPosition = (top + bottom) * .5f;
                    ward.Pulse = Sat(ward.Pulse - dt * 3.7f);
                    if (paint.Due(clock / rate)) ink.QueueRedraw();
                }
                catch (Exception e) { ink.QueueFree(); GD.PushWarning("[CyanPlague] ward update " + e.Message); }
            }), 0f, 10f, 10);
            GD.Print("[CyanPlague] ward active");
        }
        catch (Exception e) { if (GodotObject.IsInstanceValid(ink)) ink.QueueFree(); GD.PushWarning("[CyanPlague] ward " + e.Message); }
    }
    static void DrawWard(Shield ward, float t, float radius, float a)
    {
        if (a <= 0) return;
        var n = ward.Ink;
        float hit = ward.Pulse;
        float beat = MathF.Pow(.5f + .5f * Sin(6.7f * t + Sin(2.4f * t)), 8);
        float r = radius * (1 - .16f * (1 - a) * (1 - a) + .018f * beat - .055f * hit);
        void Ring(float size, float start, float span, float width, Color color)
        {
            n.DrawArc(Vector2.Zero, size, start, start + span, Math.Max(8, (int)(span * r / 7)), color, width, true);
        }
        n.DrawCircle(Vector2.Zero, r, new Color(.01f, .34f, .36f, a * (.09f + .12f * hit)));
        Ring(r * .94f, 0, Mathf.Tau, .13f * r, Ink(a * .32f));
        Ring(r * .97f, 0, Mathf.Tau, .08f * r, Mist(a * .32f));
        Ring(r, 0, Mathf.Tau, 1.8f, Acid(a * (.52f + .31f * beat)));
        // Dark colonies spread along the membrane, with luminous fissures facing inward.
        for (int j = 0; j < 13; j++)
        {
            float z = j * 2.4f + .1f * Sin(t * 1.7f + j * 4) + t * .14f;
            float v = .5f + .5f * Sin(j * 8.3f + t * 4 + Sin(t * 3 + j));
            float span = .13f + .25f * v;
            Ring(r * .965f, z - span * .5f, span, r * (.07f + .07f * v), Ink(a * .62f));
            Ring(r, z - span * .5f, span, 2 + 3 * v, Mist(a * .85f));
            Ring(r, z - span * .38f, span * .62f, 1.6f + v, Acid(a * (.6f + .4f * v)));
            Vector2 p = Vector2.FromAngle(z) * r;
            for (int k = 1; k <= 4; k++)
            {
                float angle = z + .045f * k + .043f * Sin(j * 11 + k * 4 + t * 3);
                var q = Vector2.FromAngle(angle) * (r * (1 - k * (.021f + .038f * v)));
                n.DrawLine(p, q, Ink(.68f * a), 7 - k, true);
                n.DrawLine(p, q, Acid(a * (.17f + .55f * v) * (1 - .15f * k)), 3.5f - .6f * k, true);
                p = q;
            }
        }
        if (hit > 0)
        {
            float spread = .22f + 1.34f * (1 - hit);
            Ring(r * (1 + .19f * (1 - hit)), ward.Direction - spread, 2 * spread, 3 + hit * 5, Acid(hit * a));
            Ring(r, ward.Direction - spread, 2 * spread, 2 + hit * 6, new Color(.77f, 1, 1, hit * a));
        }
    }
    internal static void Counter(PowerModel power, Creature target, Creature dealer, ValueProp props)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            if (target == null || target != power.Owner || dealer == null || dealer.Side != CombatSide.Enemy || !props.IsPoweredAttack()) return;
            if (Shields.TryGetValue(target, out var ward))
            {
                var other = NCombatRoom.Instance?.GetCreatureNode(dealer);
                if (GodotObject.IsInstanceValid(other) && GodotObject.IsInstanceValid(ward.Ink))
                {
                    var d = other.VfxSpawnPosition - ward.Ink.GlobalPosition;
                    ward.Direction = MathF.Atan2(d.Y, d.X);
                    ward.Pulse = 1;
                }
            }
            SendWave(target, new[] { dealer }, "PlagueAura", 1f);
        }
        catch (Exception e) { GD.PushWarning("[CyanPlague] counter " + e.Message); }
    }
    internal static void Rain(CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        Node2D ink = null;
        try
        {
            var room = NCombatRoom.Instance;
            if (room == null || card.CombatState == null) return;
            ink = new Node2D { Name = "HealingRain", ZIndex = 3400 };
            room.Ui.AddChild(ink);
            float time = 0;
            ink.Draw += () =>
            {
                var size = ink.GetViewportRect().Size;
                PaintRain(ink, size, time);
            };
            var tw = ink.CreateTween();
            var paint = new PaintBudget(card.Owner?.Creature);
            float rate = PlaybackRate();
            tw.TweenMethod(Callable.From<float>(t => { time = t; if (paint.Due(t / rate)) ink.QueueRedraw(); }), 0f, 1.85f, 1.85 / rate);
            tw.TweenCallback(Callable.From(() => ink.QueueFree()));
            GD.Print("[CyanPlague] healing rain");
        }
        catch (Exception e) { if (GodotObject.IsInstanceValid(ink)) ink.QueueFree(); GD.PushWarning("[CyanPlague] rain " + e.Message); }
    }
    static void PaintRain(Node2D n, Vector2 size, float t)
    {
        float fade = Sat(t / .14f) * Sat((1.85f - t) / .42f);
        if (fade <= 0 || size.Y <= 0) return;
        float unit = size.Y / 1080;
        int count = Math.Clamp((int)(size.X / unit * .17f), 130, 570);
        // Fixed seeds keep the animation independent of the combat RNG.
        uint state = 43127;
        float Next() { state = unchecked(1664525u * state + 1013904223u); return (state >> 8) / 16777216f; }
        for (int i = 0; i < count; i++)
        {
            float depth = Next(), span = size.Y + 110 * unit;
            float y = (span * Next() + t * unit * (745 + depth * 675)) % span - 33 * unit;
            float x = (Next() * (size.X + 130 * unit) + (span - y) * .31f) % (size.X + 130 * unit) - 60 * unit;
            float length = (13 + depth * 26 + Next() * 12) * unit;
            float a = fade * (.2f + .46f * depth);
            var p = new Vector2(x, y);
            var tail = new Vector2(.31f, -1) * length;
            n.DrawLine(p + tail, p, new Color(.19f, .94f, .38f, a * .44f), unit * (.72f + depth), true);
            n.DrawLine(p + tail * .59f, p, new Color(.43f, 1, .58f, a), unit * (.62f + .8f * depth), true);
            if (i % 6 == 0)
            {
                n.DrawCircle(p, 3.3f * unit, new Color(.23f, 1, .37f, a * .16f));
                n.DrawCircle(p, 1.24f * unit, new Color(.82f, 1, .72f, a));
            }
        }
    }

    internal static void Cast(CardModel card)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var caster = card.Owner?.Creature;
            var combat = card.CombatState;
            if (caster == null || combat == null) return;
            string name = card.GetType().Name;
            SendWave(caster, combat.HittableEnemies, name, name == "WailingFields" ? 1.084f : .988f);
        }
        catch (Exception e) { GD.PushWarning("[CyanPlague] " + e.Message); }
    }
    static void SendWave(Creature caster, System.Collections.Generic.IEnumerable<Creature> recipients, string name, float scale)
    {
        Node2D ink = null;
        try
        {
            var room = NCombatRoom.Instance;
            if (room == null) return;
            var node = room.GetCreatureNode(caster);
            if (!GodotObject.IsInstanceValid(node)) return;
            var origin = node.VfxSpawnPosition;
            var targets = recipients.Where(c => c != caster && c.IsAlive)
                .Select(c => (c, visual: room.GetCreatureNode(c)))
                .Where(v => GodotObject.IsInstanceValid(v.visual))
                .Select(v => new Branch { Target = v.c, End = v.visual.VfxSpawnPosition - origin, Initial = Amount(v.c) }).ToArray();
            if (targets.Length == 0) return;
            float left = 0, right = 0;
            foreach (var b in targets)
            {
                left = MathF.Max(left, -b.End.X);
                right = MathF.Max(right, b.End.X);
            }
            float rate = PlaybackRate(), distance = MathF.Max(left, right);
            float speed = MathF.Max(1700f, distance / .46f);

            var paint = new PaintBudget(caster);
            float clock = 0;
            ink = new Node2D { Name = "CyanPlagueCast" };
            room.CombatVfxContainer.AddChild(ink);
            ink.GlobalPosition = origin;
            GD.Print($"[CyanPlague] {name} x{rate} source={origin} targets={targets.Length}");
            ink.Draw += () =>
            {
                Infection(ink, Vector2.Zero, clock + .045f, scale, paint.Lite);
                if (left > 0) Fog(ink, -1, left, clock, scale, clock, speed, paint.Lite);
                if (right > 0) Fog(ink, 1, right, clock, scale, clock, speed, paint.Lite);
                foreach (var b in targets)
                {
                    if (b.Hit >= 0 && b.Target.IsAlive)
                        Infection(ink, b.End, clock - b.Hit + .048f, scale, paint.Lite);
                }
            };
            var tw = ink.CreateTween();
            tw.TweenMethod(Callable.From<float>(t =>
            {
                clock = t;
                foreach (var b in targets)
                {
                    if (b.Hit >= 0 || !b.Target.IsAlive) continue;
                    float arrival = .035f + MathF.Abs(b.End.X) / speed;
                    // Keep contact on the advancing edge, even when Artifact prevents stacks.
                    if (t >= arrival && (Amount(b.Target) > b.Initial || t >= arrival + .055f)) b.Hit = t;
                }
                if (paint.Due(t / rate)) ink.QueueRedraw();
            }), 0f, 1.14f, 1.14 / rate);
            tw.TweenCallback(Callable.From(() => ink.QueueFree()));
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(ink)) ink.QueueFree();
            GD.PushWarning("[CyanPlague] cast: " + e.Message);
        }
    }
    internal static void Start(Creature source)
    {
        if (!Bootstrap.Enabled) return;
        try
        {
            var room = NCombatRoom.Instance;
            var combat = source.CombatState;
            if (room == null || combat == null || Active.TryGetValue(source, out _)) return;
            int stacks = Amount(source);
            if (stacks <= 0) return;
            var node = FindCreature(room, source);
            if (!GodotObject.IsInstanceValid(node)) return;
            var origin = node.VfxSpawnPosition;
            var ink = new Node2D { Name = "CyanPlagueBurst" };
            var paint = new PaintBudget(source);
            var w = new Wave { Ink = ink };
            var ends = w.Branches;
            void AddTarget(Creature c, bool late)
            {
                if (c == source || c.Side != CombatSide.Enemy || !c.IsAlive || c.CombatState != combat || w.ByTarget.ContainsKey(c)) return;
                var b = new Branch { Target = c, Initial = late ? 0 : Amount(c), Late = late, Born = w.Time };
                w.ByTarget.Add(c, b);
                ends.Add(b);
            }
            foreach (var c in combat.Creatures) AddTarget(c, false);
            w.AddTarget = AddTarget;
            room.CombatVfxContainer.AddChild(ink);
            ink.GlobalPosition = origin;
            ink.TreeExiting += () =>
            {
                Waves.Remove(w);
                if (Active.TryGetValue(source, out var old) && old == w) Active.Remove(source);
            };
            Active.Add(source, w); Waves.Add(w);
            float rate = PlaybackRate();
            float scale = .94f + MathF.Min(.32f, stacks * .012f);
            GD.Print($"[CyanPlague] hp zero x{rate}: {stacks}, targets={ends.Count}");
            ink.Draw += () =>
            {
                if (ends.Count == 0 || !ends.Any(b => b.Located)) return;
                Infection(ink, Vector2.Zero, w.Time * rate + .045f, scale, paint.Lite);
                foreach (var b in ends)
                {
                    if (!b.Target.IsAlive || !b.Located) continue;
                    float x = MathF.Abs(b.End.X), age = (w.Time - b.Hit) * rate;
                    // Creep toward the target while death reactions resolve. The bar owns the last frame.
                    float approach = .03f + .97f * (1 - MathF.Exp(-(w.Time - b.Born) * rate * 5f));
                    float phase = b.Hit < 0 ? .035f + MathF.Max(0, x - 30) * approach / 1370f
                        : .035f + x / 1370f + age;
                    if (b.Late && b.Hit >= 0)
                    {
                        float travel = MathF.Max(.04f, MathF.Min(.19f, x / 1600f));
                        float moving = MathF.Max(0, (w.Time - MathF.Max(b.Born, b.Hit - travel / rate)) * rate);
                        if (x > 0) Fog(ink, b.End.X < 0 ? -1 : 1, x, .035f + moving, scale, moving, x / travel, paint.Lite);
                    }
                    else if (!b.Late && x > 0) Fog(ink, b.End.X < 0 ? -1 : 1, x, phase, scale, w.Time * rate, 1370f, paint.Lite);
                    if (b.Hit >= 0 && age >= 0) Infection(ink, b.End, age + .048f, scale, paint.Lite);
                }
            };
            var tween = ink.CreateTween();
            tween.TweenMethod(Callable.From<float>(t =>
            {
                w.Time = t;
                if (source.IsAlive) { ink.QueueFree(); return; }
                if (!w.Closed)
                {
                    foreach (var c in combat.Creatures) AddTarget(c, true);
                    if (w.Resolution?.IsCompleted == true || t > 8f) w.Closed = true;
                }
                foreach (var b in ends)
                {
                    if (!b.Target.IsAlive) continue;
                    var current = room.GetCreatureNode(b.Target);
                    if (GodotObject.IsInstanceValid(current) && current.IsVisibleInTree())
                    {
                        if (!b.Located && b.Late)
                        {
                            b.Born = t;
                            if (b.Hit >= 0 || Amount(b.Target) > b.Initial)
                                b.Hit = t + Math.Clamp(MathF.Abs(current.VfxSpawnPosition.X - origin.X) / 1600f, .04f, .19f) / rate;
                        }
                        b.Located = true;
                        b.End = current.VfxSpawnPosition - origin;
                    }
                    if (b.Hit < 0 && b.Located)
                    {
                        if (Amount(b.Target) > b.Initial)
                        {
                            if (++b.WaitFrames >= 3) Impact(w, b, "power fallback");
                        }
                        else b.WaitFrames = 0;
                    }
                }
                if (w.Closed && ends.All(b => !b.Target.IsAlive ||
                    (b.Located && b.Hit >= 0 ? (t - b.Hit) * rate > .61f : t - b.Born > (b.Late && !b.Located ? 8f : 2.5f))))
                {
                    ink.QueueFree(); return;
                }
                if (paint.Due(t)) ink.QueueRedraw();
            }), 0f, 11f, 11);
            tween.TweenCallback(Callable.From(() => ink.QueueFree()));
        }
        catch (Exception e) { GD.PushWarning("[CyanPlague] " + e); }
    }
    static float Sat(float x) => Math.Clamp(x, 0, 1);
    static float Sin(float x) => MathF.Sin(x);
    static Color Ink(float a) => new(.002f, .053f, .074f, a);
    static Color Acid(float a) => new(.015f, .95f, .81f, a);
    static Color Mist(float a) => new(.004f, .54f, .56f, a);
    static void Fog(Node2D n, int dir, float length, float t, float s, float clock, float velocity, bool lite)
    {
        // A single front crosses all enemies on this side. Each section lingers locally.
        bool trailDone = (t - .035f) * velocity > length + 32 + 320 + 48 + 13;
        if (trailDone && t >= .605f + length / velocity) return;
        int steps = (int)MathF.Ceiling(length / (lite ? 26 : 15));
        for (int pass = 0; pass < 2; pass++)
            for (int j = 0; j <= steps; j++)
            {
                float x = j * length / steps, age = t - (.075f + x / velocity);
                float a = Sat((age + .04f) * 17) * Sat((.53f - age) * 3.2f);
                if (a <= 0) continue;
                float seed = dir * j * 7.76f, w = Sin(seed + age * 7);
                var p = new Vector2(dir * x, 12 + Sin(x * .026f + clock * 9) * 10 + 13 * w - 36 * age);
                float r = (24 + 8 * Sin(seed * 3) + 13 * w * w) * s * (.55f + .45f * a);
                if (pass == 0)
                {
                    n.DrawCircle(p, r * 1.45f, Mist(a * .085f));
                    n.DrawCircle(p, r * 1.12f, Ink(.53f * a));
                    n.DrawCircle(p, r * .86f, Ink(.68f * a));
                }
                else
                {
                    var q = p + new Vector2(8 * w, 21 * Sin(seed * 4) - 24 * age);
                    n.DrawCircle(q, r * .82f, Mist(.14f * a));
                    n.DrawCircle(q, r * .49f, Ink(.65f * a));
                    var m = q + new Vector2(12 * Sin(seed * 2), 54 * Sin(seed * 6) - age * 46);
                    n.DrawCircle(m, 2 + 1.7f * w, Ink(a));
                    n.DrawCircle(m, 1 + .85f * w, Acid(a * .88f));
                }
            }
        if (trailDone) return;
        for (int lane = 0; lane < 7; lane += lite ? 3 : 1)
        {
            float h = lane - 3, lead = (t - .035f) * velocity - 16 * MathF.Abs(h) + 13 * Sin(clock * 15 + lane);
            Vector2 last = default;
            for (int i = 0; i <= 32; i += lite ? 2 : 1)
            {
                float x = lead - i * 10;
                if (x < 0) break;
                float f = i / 32f, a = Sat((length + 32 - x) / 44) * Sat(x / 25) * (1 - f);
                float y = 9 + h * 10 + Sin(x * .031f - clock * 13 + lane * 2) * 9 + Sin(x * .067f + clock * 8 + h) * 4
                    + f * 17 * Sin(lane * 11 + clock * 12);
                var p = new Vector2(dir * x, y * s);
                if (i > 0 && a > 0)
                {
                    float k = a * (.25f + Sin(f * 4) * .75f);
                    n.DrawLine(last, p, Ink(.72f * a), 1 + 9 * k, true);
                    n.DrawLine(last, p, Mist(.44f * a), 1 + 5 * k, true);
                    n.DrawLine(last, p, Acid((lane % 3 == 0 ? .87f : .38f) * a), .55f + 1.45f * k, true);
                }
                last = p;
            }
        }
    }
    static void Infection(Node2D n, Vector2 center, float age, float s, bool lite)
    {
        if (age < 0 || age >= .56f) return;
        float u = age / .56f, a = Sat(u * 10) * Sat((1 - u) * 1.65f);
        for (int j = 0; j < (lite ? 12 : 20); j++)
        {
            float z = j * 2.4f;
            var p = center + new Vector2(43 * Sin(z + u) * (.45f + u), 40 * Sin(z * 3) - u * 59 + 17) * s;
            float r = (18 + 9 * Sin(z * 2 + u * 4)) * s;
            n.DrawCircle(p, r * 1.27f, Mist(.15f * a));
            n.DrawCircle(p, r, Ink(.65f * a));
            n.DrawCircle(p, r * .64f, Mist(.13f * a));
        }
        for (int j = 0; j < (lite ? 6 : 11); j++)
        {
            float z = j * 7.1f;
            var p = center + new Vector2(33 * Sin(z), 22);
            for (int i = 1; i <= 8; i++)
            {
                float f = i / 8f;
                var q = center + new Vector2(33 * Sin(z) + f * (20 * Sin(z * 3) + 11 * Sin(i * 1.4f + z + u * 6)),
                    22 - f * (66 + 31 * Sin(z * 4)) * Sat(u * 4) - 34 * u) * s;
                n.DrawLine(p, q, Ink(a), 5 * (1 - f) + 1, true);
                n.DrawLine(p, q, Acid(a * (1 - f) * .84f), 2.5f * (1 - f) + .3f, true);
                p = q;
            }
            n.DrawCircle(p, 2.3f, Acid(a * .8f));
        }
    }
}
