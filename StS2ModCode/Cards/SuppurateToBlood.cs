using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 化脓为血（Suppurate to Blood）——3 费技能，罕见卡。升级后获得保留。
/// 将自身的中毒和疫病转化为等层数的再生。消耗。
/// </summary>
public sealed class SuppurateToBlood : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>(),
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public SuppurateToBlood()
        : base(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //累计中毒+疫病总层数，清空两者，再获得等量再生。
        decimal regen = 0m;

        if (Owner.Creature.GetPower<PoisonPower>() is { } poison)
        {
            regen += poison.Amount;
            await PowerCmd.Remove(poison);
        }

        if (Owner.Creature.GetPower<PlaguePower>() is { } plague)
        {
            regen += plague.Amount;
            await PowerCmd.Remove(plague);
        }

        if (regen > 0m)
        {
            await PowerCmd.Apply<RegenPower>(choiceContext, Owner.Creature, regen, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留词条。
        AddKeyword(CardKeyword.Retain);
    }
}
