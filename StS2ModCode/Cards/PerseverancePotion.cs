using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 毅力药水（Perseverance Potion）——0 费技能，罕见卡（2026-12-02 作者新增）。
/// 获得 8 点格挡。熟练：这张牌获得的格挡 −2（1）——每次熟练触发后，本牌基础格挡永久降低，
/// 升级后每次只降 1（数值越高越耐练）。
/// 写法照旧牌「药性残留」：数值随熟练逐次衰减，本场战斗内累计，降/升级时恢复基准。
/// </summary>
public sealed class PerseverancePotion : StS2Card
{
    private const string _priceKey = "Price";

    private decimal _extraReductionFromPlays;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar(_priceKey, 2m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public PerseverancePotion()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        //熟练：每次打出后，本牌基础格挡 −2（升级后 −1）；最多降到 0（照药性残留）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            decimal price = DynamicVars[_priceKey].BaseValue;
            DynamicVars.Block.BaseValue -= price;
            if (DynamicVars.Block.BaseValue < 0m) DynamicVars.Block.BaseValue = 0m;
            _extraReductionFromPlays += price;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Block.BaseValue += _extraReductionFromPlays;
        _extraReductionFromPlays = 0m;
    }

    protected override void OnUpgrade()
    {
        //升级：每层熟练的格挡削减 2 → 1。
        DynamicVars[_priceKey].UpgradeValueBy(-1m);
    }
}
