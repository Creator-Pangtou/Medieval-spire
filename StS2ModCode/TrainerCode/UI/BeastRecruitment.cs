using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.addons.mega_text;
using TrainerMod.Content.Cards;
using TrainerMod.Localization;

namespace TrainerMod.UI;

// Keep native input, focus, and the synchronized choice models intact.
[HarmonyPatch(typeof(NCardRewardSelectionScreen), "_Ready")]
internal static class BeastRecruitment
{
    internal static string Description(BeastChoice choice, int bonusHp)
    {
        var text = new LocString("cards", Key(choice) + ".description").GetRawText();
        return AdjustHealth(text, bonusHp);
    }

    internal static string AdjustHealth(string text, int bonusHp)
    {
        if (bonusHp == 0) return text;
        // Only the first HP value is the beast's maximum, not recurring HP loss.
        return new System.Text.RegularExpressions.Regex(@"(?<=HP)[0-9]+|(?<=체력 )[0-9]+|[0-9]+(?=点生命值|點生命值| HP| PV| ОЗ)")
            .Replace(text, m => (int.Parse(m.Value) + bonusHp).ToString(), 1);
    }
    internal const string Stage = "TrainerRecruit";
    internal static (string Id, float Scale, bool Flying) Art(BeastChoice choice) => choice switch
    {
        WolfChoice => ("wolf", .205f, false),
        VultureChoice => ("vulture", .169f, false),
        BoarChoice => ("boar", .185f, false),
        RatChoice => ("rat", .18f, false),
        TurtleChoice => ("turtle", .19f, false),
        RabbitChoice => ("rabbit", .275f, false),
        HawkChoice => ("hawk", .18f, true),
        StitchedChoice => ("stitched", .154f, true),
        FoxChoice => ("fox", .171f, false),
        BearChoice => ("bear", .142f, false),
        LionChoice => ("lion", .19f, false),
        ExperimentChoice => ("experiment", .46f, false),
        ElephantChoice => ("elephant", .14f, false),
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    internal static string Key(BeastChoice choice)
    {
        var entry = choice.Id.Entry;
        return entry.StartsWith(TrainerStrings.Prefix, StringComparison.Ordinal) ? entry : TrainerStrings.Prefix + entry;
    }

    private static void Postfix(NCardRewardSelectionScreen __instance)
    {
        var holders = __instance.GetNodeOrNull<Control>("UI/CardRow")?.GetChildren().OfType<NGridCardHolder>().ToArray();
        if (holders?.Length != 3 || holders.Any(h => h.CardModel is not BeastChoice)) return;
        var banner = __instance.GetNode<NCommonBanner>("UI/Banner");
        if (!Present(holders, banner.label.GetThemeFont("font"), false)) return;
        banner.label.SetTextAutoSize(new LocString("cards", TrainerStrings.Prefix + "RECRUIT.prompt").GetRawText());
        __instance.GetNode<Control>("%InspectPrompt").Hide();
    }

    internal static void AddIdle(Node2D stage, BeastChoice choice)
    {
        var (id, scale, flying) = Art(choice);
        BeastLighting.Add(stage, choice, flying);
        var sprite = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
        stage.AddChild(sprite);
        sprite.Call("set_skeleton_data_res", CombatVisuals.Skeleton(id));
        sprite.Position = new Vector2(0, flying ? 28 : 94);
        sprite.Scale = Vector2.One * scale;
        var state = sprite.Call("get_animation_state").AsGodotObject();
        if (state?.Call("set_animation", "idle_loop", true, 0).AsGodotObject() == null)
            throw new InvalidOperationException("Missing idle for " + id);
    }

    internal static bool Present(NGridCardHolder[] holders, Font font, bool team)
    {
        var stages = new List<Node2D>();
        try
        {
            foreach (var holder in holders)
            {
                var choice = (BeastChoice)holder.CardModel!;
                var flying = Art(choice).Flying;
                var stage = new Node2D { Name = Stage };
                stages.Add(stage);
                holder.AddChild(stage);
                if (team) BeastLighting.AddTeamMark(stage, font);
                stage.AddChild(new Sprite2D {
                    Position = new Vector2(0, 93),
                    Texture = new GradientTexture2D {
                        Width = flying ? 184 : 268, Height = 42,
                        Gradient = new Gradient { Colors = [new Color(0,0,0,flying ? .42f : .75f), new Color(0,0,0,0)] },
                        Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f)
                    }
                });
                AddIdle(stage, choice);
                var name = new Label {
                    Text = new LocString("cards", Key(choice) + ".title").GetRawText(),
                    Position = new Vector2(-165, 113), Size = new Vector2(330, 52),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                name.AddThemeFontOverride("font", font);
                name.AddThemeFontSizeOverride("font_size", 32);
                name.AddThemeColorOverride("font_color", new Color("ffe4ac"));
                name.AddThemeConstantOverride("outline_size", 7);
                stage.AddChild(name);
            }
        }
        catch (Exception e)
        {
            foreach (var stage in stages) stage.Free();
            Log.Warn($"[TrainerMod] Beast selection art unavailable: {e}", 2);
            return false;
        }

        foreach (var holder in holders)
        {
            var stage = holder.GetNode<Node2D>(Stage);
            var card = holder.CardNode!;
            card.Hide();
            holder.Hitbox.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            // Grid holders are pooled and may next show an ordinary card.
            holder.Connect(Node.SignalName.TreeExiting, Callable.From(() => {
                // The native tooltip owner cleans up its own tips on exit.
                if (GodotObject.IsInstanceValid(card)) card.Show();
                stage.Name = "Retired" + stage.GetInstanceId();
                stage.Hide();
                stage.QueueFree();
            }), (uint)GodotObject.ConnectFlags.OneShot);
        }
        return true;
    }
}

[HarmonyPatch(typeof(NCardHolder), "CreateHoverTips")]
internal static class BeastTraitTip
{
    private static bool Prefix(NCardHolder __instance)
    {
        if (__instance is not NGridCardHolder || __instance.CardModel is not BeastChoice choice ||
            __instance.GetNodeOrNull<Node2D>(BeastRecruitment.Stage) is not { } stage) return true;
        var key = BeastRecruitment.Key(choice);
        var tips = new List<IHoverTip> {
            new HoverTip(new LocString("cards", key + ".title"), BeastRecruitment.Description(choice, TrainerMod.Content.Relics.BoneWhistle.PermanentHpBonus(choice.Owner, choice)), BeastCodexScreen.TraitIcon(choice))
        };
        if (choice is ExperimentChoice) tips.AddRange(BeastCodexScreen.Traits(choice).Skip(1));
        if (choice.DraftRank >= 0) tips.Add(TrainerMod.Content.TrainerHoverTips.Position(choice.DraftRank+1, choice.Enhanced));
        TrainerCompat.Align(NHoverTipSet.CreateAndShow(__instance, tips), stage.ToGlobal(new Vector2(-165, choice.DraftRank >= 0 ? 206 : 174)));
        return false;
    }
}

[HarmonyPatch(typeof(NCardRewardSelectionScreen), "InspectCard")]
internal static class SkipRecruitCardPreview
{
    private static bool Prefix(NCardHolder cardHolder) =>
        cardHolder.GetNodeOrNull<Node2D>(BeastRecruitment.Stage) == null;
}
