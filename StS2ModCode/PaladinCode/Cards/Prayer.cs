using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 祈祷（Prayer）——普通技能：1 费。
/// 获得 2（4）层荣耀、4（6）点格挡，抽 2 张牌。
/// 荣耀走 <see cref="GloryHelper.AddAsync"/>（受上下限约束）；
/// 格挡按卡牌来源结算（<see cref="CardPlay"/> 随行），会吃"荣耀为正"的格挡加成。
/// </summary>
public sealed class Prayer : PaladinCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Glory];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Glory", 2m),
        new BlockVar(4m, ValueProp.Move)
    ];

    public Prayer()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GloryHelper.AddAsync(
            choiceContext, Owner.Creature, (int)DynamicVars["Glory"].BaseValue, Owner.Creature, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Glory"].UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
