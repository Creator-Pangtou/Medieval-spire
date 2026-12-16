using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣铠甲（Holy Armor）——罕见能力：3 费。
/// 获得 5（7）层覆甲；你的覆甲不再在回合开始衰减。
///
/// 覆甲本身用本体 <see cref="PlatingPower"/>（回合结束获得等量格挡）；
/// "不再衰减"由可见 buff <see cref="PlatingPersistencePower"/>（buff 栏显示为「神圣铠甲」）
/// + 补丁 PlatingPersistencePatch 拦下 <c>PlatingPower.AfterSideTurnStart</c> 的递减实现。
/// </summary>
public sealed class HolyArmor : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlatingPower>(5m)
    ];

    public HolyArmor()
        : base(3, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, DynamicVars["PlatingPower"].BaseValue, Owner.Creature, this);

        await PowerCmd.Apply<PlatingPersistencePower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["PlatingPower"].UpgradeValueBy(2m);
}
