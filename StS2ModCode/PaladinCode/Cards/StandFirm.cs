using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 撑住（Stand Firm）——罕见能力：1（0）费。
/// 完全抵挡住敌人的攻击时，获得 1 点力量。
///
/// 判据与起始遗物「十字吊坠」完全一致（设计稿注明"直接使用获得荣耀的口径"）：
/// <c>DamageResult.UnblockedDamage == 0</c> + 敌人打出的攻击（<c>props.IsPoweredAttack()</c> 且
/// dealer 在对面）；被韧性减到 0 也算完全抵挡，多段攻击每段分别判定一次。
/// 层数载体是 <see cref="StandFirmPower"/>（Counter，可叠加：每层每次 +1 力量）。
/// </summary>
public sealed class StandFirm : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public StandFirm()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StandFirmPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
