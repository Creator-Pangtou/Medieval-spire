using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 戒律（Discipline）——稀有技能/能力：1 费。
/// 你在一回合内失去的生命值不超过 20（升级 15）点。
///
/// 实现照本体遗物「律动残余」（BeatingRemnant）：`ModifyHpLostAfterOsty` 把每次
/// HP 损失截到「上限 − 本回合已失去」，`AfterDamageReceived` 累计已失去量，
/// 回合开始（你的这一侧）清零。**上限值就存在 power 的层数里**（可见 Counter），
/// 不叠加：升级版（15）覆盖原版（20），原版不会把升级版改回去。
/// </summary>
public sealed class Discipline : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Cap", 20m)
    ];

    public Discipline()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DisciplinePower>(
            choiceContext, Owner.Creature, DynamicVars["Cap"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Cap"].UpgradeValueBy(-5m);
}
