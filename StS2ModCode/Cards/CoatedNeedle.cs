using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 涂药细针（Coated Needle）——1 费能力，罕见卡（2026-12-02 作者：由 2 费下调）。
/// 每当造成未被格挡的攻击伤害，随机给予目标 2（3）层中毒、灾厄或疫病（2026-12-02 改为 2(3)）。
/// </summary>
public sealed class CoatedNeedle : StS2Card
{
    private const string _amountKey = "Amount";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_amountKey, 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<DoomPower>(),
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public CoatedNeedle()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        //层数 = 每次造成伤害施加的层数（2，升级 3）。
        await PowerCmd.Apply<CoatedNeedlePower>(choiceContext, Owner.Creature, DynamicVars[_amountKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：每次施加的层数 2→3。
        DynamicVars[_amountKey].UpgradeValueBy(1m);
    }
}