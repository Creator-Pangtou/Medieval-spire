using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 消毒绷带（Disinfect Bandage）——1 费技能，**普通卡**（2026-12-02 作者新增；同日由罕见改为普通）。
/// 消耗；升级后获得保留。
/// 获得 5 点格挡。失去所有易伤和中毒，每失去 1 层，就额外获得 2 点格挡。
/// </summary>
public sealed class DisinfectBandage : StS2Card
{
    private const string _perStackKey = "PerStack";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DynamicVar(_perStackKey, 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<PoisonPower>()
    ];

    public DisinfectBandage()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        Creature self = owner.Creature;
        decimal bonus = 0m;

        //先数层数、再移除（移除后就读不到了）。
        if (self.GetPower<VulnerablePower>() is { Amount: > 0 } vulnerable)
        {
            bonus += vulnerable.Amount * DynamicVars[_perStackKey].BaseValue;
            await PowerCmd.Remove(vulnerable);
        }

        if (self.GetPower<PoisonPower>() is { Amount: > 0 } poison)
        {
            bonus += poison.Amount * DynamicVars[_perStackKey].BaseValue;
            await PowerCmd.Remove(poison);
        }

        await CreatureCmd.GainBlock(self, DynamicVars.Block.BaseValue + bonus, ValueProp.Move, cardPlay);
    }

    protected override void OnUpgrade()
    {
        //升级：添加保留（作者未给数值升级）。
        AddKeyword(CardKeyword.Retain);
    }
}
