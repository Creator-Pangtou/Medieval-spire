using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 针灸（Acupuncture）——1 费技能，稀有卡。
/// 获得 2 层中毒。获得 1（2）点力量和敏捷。熟练：提升 1 点。
/// </summary>
public sealed class Acupuncture : StS2Card
{
    private const string _statKey = "Stats";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PoisonPower>(2m),
        new DynamicVar(_statKey, 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public Acupuncture()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        await PowerCmd.Apply<PoisonPower>(choiceContext, Owner.Creature, DynamicVars["PoisonPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars[_statKey].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars[_statKey].BaseValue, Owner.Creature, this);

        //熟练：力量/敏捷提升 1 点（精益求精则多触发一次），本场战斗累计。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            DynamicVars[_statKey].BaseValue += 1m;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        //降级时回退熟练累计（与炼制等卡一致）。
    }

    protected override void OnUpgrade()
    {
        //升级：力敏 1→2。
        DynamicVars[_statKey].UpgradeValueBy(1m);
    }
}
