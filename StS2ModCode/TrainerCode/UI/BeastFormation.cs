using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Localization;
using TrainerMod.Localization;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using TrainerMod.Content.Cards;

namespace TrainerMod.UI;

[HarmonyPatch(typeof(NSimpleCardSelectScreen), "_Ready")]
internal static class BeastFormation
{
    // The native set is a draft. BoneWhistle commits it only after manual confirmation.
    private sealed record Draft(HashSet<CardModel> Selected, Font Font)
    {
        public Button?[] Swaps { get; } = new Button?[2];
    }
    private static readonly ConditionalWeakTable<NCardGrid, Draft> Drafts = new();

    internal static float RowX(float width, int count, int index)
    {
        float gap = Mathf.Min(342, (width - 300) / Mathf.Max(1, count - 1));
        return width/2 + (index - (count-1)*.5f)*gap;
    }

    private static void Postfix(NCardGrid ____grid, CardSelectorPrefs ____prefs,
        HashSet<CardModel> ____selectedCards, NConfirmButton ____confirmButton, MegaRichTextLabel ____infoLabel)
    {
        if (____prefs.ShouldGlowGold is not { } active || !____prefs.RequireManualConfirmation) return;
        // SortedCards exposes the same list on later builds.
        if (AccessTools.Field(typeof(NCardGrid), "_cards")?.GetValue(____grid) is not List<CardModel> cards ||
            cards.Count == 0 || cards.Any(c => c is not BeastChoice)) return;
        foreach (var card in cards.Where(active).OrderBy(c=>((BeastChoice)c).DraftRank).Take(____prefs.MaxSelect))
        {
            ____selectedCards.Add(card);
            ____grid.HighlightCard(card);
        }
        if (____selectedCards.Count >= ____prefs.MinSelect) ____confirmButton.Enable();
        Drafts.Add(____grid, new Draft(____selectedCards, ____infoLabel.GetThemeFont("normal_font")));
        Layout(____grid);
    }

    internal static bool IsTeam(NCardGrid grid) => Drafts.TryGetValue(grid, out _);

    internal static void Layout(NCardGrid grid)
    {
        if (!Drafts.TryGetValue(grid, out var draft)) return;
        var holders = grid.CurrentlyDisplayedCardHolders.ToArray();
        if (holders.Length == 0) return;
        var fresh = holders.Where(h => !h.HasNode(BeastRecruitment.Stage)).ToArray();
        if (fresh.Length > 0 && !BeastRecruitment.Present(fresh, draft.Font, true)) return;
        RefreshRanks(grid);
    }

    internal static void Reorder(HashSet<CardModel> selected, BeastChoice? moving = null, int step = 0)
    {
        var team = selected.Cast<BeastChoice>().OrderBy(c => c.DraftRank < 0 ? 3 : c.DraftRank).ToArray();
        int i = moving == null ? -1 : System.Array.IndexOf(team, moving);
        if (i >= 0 && i+step >= 0 && i+step < team.Length)
            (team[i],team[i+step]) = (team[i+step],team[i]);
        // 原生确认把集合枚举顺序同步给联机玩家。清掉删除留下的空位再按排位写入。
        selected.Clear();
        for (int j=0; j<team.Length; j++)
        {
            team[j].DraftRank=j;
            selected.Add(team[j]);
        }
    }

    private static void Swap(NCardGrid grid, int rank)
    {
        if (!Drafts.TryGetValue(grid, out var draft)) return;
        var right = draft.Selected.OfType<BeastChoice>().FirstOrDefault(c=>c.DraftRank==rank);
        if (right == null) return;
        Reorder(draft.Selected, right, 1);
        RefreshRanks(grid);
    }

    internal static Vector2 SwapPosition(Vector2 right, Vector2 left) =>
        (right + left) * .5f - new Vector2(30,25);

    internal static void RefreshRanks(NCardGrid grid)
    {
        if (!Drafts.TryGetValue(grid, out var draft)) return;
        var holders = grid.CurrentlyDisplayedCardHolders
            .OrderBy(h => h.CardModel is BeastChoice { DraftRank: >= 0 } choice ? choice.DraftRank : 3).ToArray();
        foreach (var swap in draft.Swaps) swap?.Hide();
        if (holders.Length > 0 && holders.Length <= 4)
        {
            float width = ((Control)holders[0].GetParent()).Size.X;
            float y = Mathf.Max(holders.Min(h=>h.Position.Y), grid.Size.Y * .41f);
            for (int i = 0; i < holders.Length; ++i)
                holders[i].Position = new Vector2(RowX(width, holders.Length, holders.Length-1-i), y);
            for (int i=0; i<draft.Swaps.Length && i+1<holders.Length && i+1<draft.Selected.Count; i++)
            {
                if (draft.Swaps[i] == null)
                {
                    var swap = BeastLighting.SwapButton();
                    int rank = i;
                    swap.Pressed += () => Swap(grid, rank);
                    holders[0].GetParent().AddChild(swap);
                    draft.Swaps[i] = swap;
                }
                var button = draft.Swaps[i]!;
                button.Position = SwapPosition(holders[i].Position, holders[i+1].Position);
                button.Show();
                button.MoveToFront();
            }
        }
        foreach (var holder in holders)
        {
            if (holder.CardModel is not BeastChoice choice ||
                holder.GetNodeOrNull<Node2D>(BeastRecruitment.Stage + "/TeamMark") is not { } mark) continue;
            mark.Visible = draft.Selected.Contains(choice);
            if (!mark.Visible) continue;
            string key = TrainerStrings.Prefix + $"TEAM.rank{choice.DraftRank+1}";
            mark.GetNode<Label>("Badge/Rank").Text = new LocString("cards",key+".title").GetRawText();
            mark.GetNode<Label>("Bonus").Text = new LocString("cards",key+(choice.Enhanced ? ".enhanced.bonus" : ".bonus")).GetRawText();
        }
    }
}

// Column changes replace pooled holders, so rebuild their visuals on reflow too.
[HarmonyPatch(typeof(NCardGrid), "InitGrid", new System.Type[] {})]
internal static class BeastGridReflow
{
    private static void Postfix(NCardGrid __instance) => BeastFormation.Layout(__instance);
}

[HarmonyPatch(typeof(NSimpleCardSelectScreen), "OnCardClicked")]
internal static class BeastTeamToggle
{
    private static void Postfix(NCardGrid ____grid, HashSet<CardModel> ____selectedCards, CardModel card)
    {
        if (card is not BeastChoice choice || !BeastFormation.IsTeam(____grid)) return;
        if (!____selectedCards.Contains(card)) choice.DraftRank = -1;
        BeastFormation.Reorder(____selectedCards);
        BeastFormation.RefreshRanks(____grid);
    }
}

[HarmonyPatch(typeof(NCardGridSelectionScreen), "ShowCardDetail")]
internal static class SkipTeamCardPreview
{
    private static bool Prefix(NCardGrid ____grid, CardModel card) =>
        card is not BeastChoice || !BeastFormation.IsTeam(____grid);
}
