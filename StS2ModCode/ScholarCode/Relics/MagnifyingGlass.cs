using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ScholarCode.Character;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Relics;

[Pool(typeof(ScholarRelicPool))]
public sealed class MagnifyingGlass : ScholarRelic
{
    private const int WisdomBonus = 2;
    private SpellWindow? _window;
    private ICombatState? _combat;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)];

    internal int Bonus(CardModel card) => _combat == Owner.Creature.CombatState
        ? _window?.Bonus(card, WisdomBonus) ?? 0 : 0;

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom && Owner.Creature.CombatState is { } combat && combat != _combat)
        {
            _combat = combat;
            _window = new SpellWindow();
            _window.Reset(true);
            WisdomVisuals.RefreshHandSpells(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _window = null;
        _combat = null;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner && _combat == Owner.Creature.CombatState &&
            _window?.Begin(cardPlay, WisdomBonus) == true)
        {
            Flash();
            WisdomVisuals.RefreshHandSpells(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_window?.Finish(cardPlay) > 0)
        {
            _combat = null;
            _window = null;
            WisdomVisuals.RefreshHandSpells(Owner);
        }
        return Task.CompletedTask;
    }
}
