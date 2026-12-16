using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 精益求精（Refinement）——1 费能力（固有），罕见卡。
/// 熟练会额外触发一次。升级：获得固有词条。
/// </summary>
public sealed class Refinement : StS2Card
{
    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PlagueDoctorKeywords.Mastery)
    ];

    public Refinement()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<RefinementPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：固有（Innate）。
        AddKeyword(CardKeyword.Innate);
    }
}