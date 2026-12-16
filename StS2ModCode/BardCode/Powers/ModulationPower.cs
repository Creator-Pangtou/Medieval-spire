using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>每层随机减费一张，随后由玩家一次选完需要加费的牌。</summary>
public sealed class ModulationPower : BardPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || Owner.IsDead) return;

        var hand = PileType.Hand.GetPile(player).Cards;
        var eligible = hand.Where(c => !c.EnergyCost.CostsX
            && c is not BardCard { HasFixedCost: true }
            && c.EnergyCost.GetWithModifiers(CostModifiers.Local) >= 0).ToList();
        int count = System.Math.Min(Amount, eligible.Count);
        if (count == 0) return;

        Flash();
        var rng = player.RunState.Rng.CombatCardSelection;
        var reducible = eligible.Where(c => c.EnergyCost.GetWithModifiers(CostModifiers.Local) > 0).ToList();
        for (int i = 0; i < count && reducible.Count > 0; i++)
        {
            var card = rng.NextItem(reducible)!;
            reducible.Remove(card);
            ChangeCost(card, -1);
        }

        // 允许选中刚刚减费的牌。所有层数只发起一次原版手牌选择。
        var prompt = SelectionScreenPrompt;
        prompt.Add("PickCount", count);
        var prefs = new CardSelectorPrefs(prompt, count, count)
        {
            Cancelable = false,
            RequireManualConfirmation = count > 1
        };
        var chosen = await CardSelectCmd.FromHand(choiceContext, player, prefs, eligible.Contains, source: null!);
        foreach (var card in chosen)
            ChangeCost(card, 1);
    }

    private static void ChangeCost(CardModel card, int delta)
    {
        card.EnergyCost.AddThisCombat(delta);
        NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
    }
}
