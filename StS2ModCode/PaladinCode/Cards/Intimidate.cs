using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 威严（Intimidate，显示名从「威压」改来；内部类名/entry 保留）——稀有能力：2 费。
/// 你对生命值比你**高**的敌人造成的攻击伤害提升 25（50）%；
/// 生命值比你**低**的敌人对你造成的攻击伤害降低 25（50）%。
/// 可叠加：每打出一张，power 增加卡面数值（25 或升级后的 50）层。
/// 升级只提高数值（25→50），不再给「固有」。
/// </summary>
public sealed class Intimidate : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Percent", 25m)
    ];

    public Intimidate()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<IntimidatePower>(
            choiceContext, Owner.Creature, DynamicVars["Percent"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Percent"].UpgradeValueBy(25m);
}
