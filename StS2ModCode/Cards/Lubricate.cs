using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 润滑剂（Lubricate）——2 费能力，罕见卡。
/// 获得 3（4）层润滑（每次受攻击至多损失 3 点生命，然后消耗 1 层）。
/// 效果参照原版滑溜（SlipperyPower），仅把固定损失从 1 改为 3。
/// </summary>
public sealed class Lubricate : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<LubricatePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LubricatePower>()
    ];

    public Lubricate()
        : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<LubricatePower>(choiceContext, Owner.Creature, DynamicVars["LubricatePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：润滑 3→4。
        DynamicVars["LubricatePower"].UpgradeValueBy(1m);
    }
}
