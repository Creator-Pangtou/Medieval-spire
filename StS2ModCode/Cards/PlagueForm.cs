using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 瘟疫形态（Plague Form）——3 费能力，稀有卡。升级后获得保留。
/// 每当自身失去生命值或回复生命值时，所有敌人获得 8 层疫病（2026-12-02 由 6 上调 2）。
/// </summary>
public sealed class PlagueForm : StS2Card
{
    private const string _amountKey = "Amount";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_amountKey, 8m)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public PlagueForm()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<PlagueFormPower>(choiceContext, Owner.Creature, DynamicVars[_amountKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留词条。
        AddKeyword(CardKeyword.Retain);
    }
}
