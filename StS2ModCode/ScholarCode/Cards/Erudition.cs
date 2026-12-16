using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 满腹经纶（Erudition）——罕见能力：1 费，**你的手牌上限提升 2（3）张**，抽 2（3）张牌（可叠加）。
///
/// 手牌上限的生效链路：本卡施加 <see cref="HandLimitPower"/>（层数 = 上限加成）→
/// `HandLimitPower` 实现 BaseLib 的 `IMaxHandSizeModifier`，BaseLib / RitsuLib 的手牌上限
/// 计算器（`CardPileCmd.DrawInternal`、`CardPileCmd.Add`、回合抽牌等）都会把层数算进去 →
/// 抽牌/加入手牌的容量判断跟着变；手牌 &gt;10 时的扇形排布由 `Patches/HandLimitPatch` 的
/// `HandPosHelper` 补丁接管。
/// **满腹经纶的 power 最多叠到 10 层**（再加层会被 `HandLimitPower` 钳住），
/// 对应手牌上限合计封顶 20 张。
/// </summary>
public sealed class Erudition : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<HandLimitPower>("HandLimit", 2m),
        new CardsVar(2)
    ];

    public Erudition()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<HandLimitPower>(
            choiceContext, owner.Creature, DynamicVars["HandLimit"].BaseValue, owner.Creature, this);

        int draw = DynamicVars.Cards.IntValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HandLimit"].UpgradeValueBy(1m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
