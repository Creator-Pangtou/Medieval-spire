using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 勇往直前（Press Forward）的层数载体：每层在回合开始失去 2 点生命值、额外抽 1 张牌。
///
/// 掉血走 <see cref="DamageProps.nonCardHpLoss"/>（不可格挡 / 不吃增伤，power 来源），
/// 会正常触发十字吊坠 / 忍受苦痛这类"失去生命值"钩子与「戒律」的每回合上限。
///
/// **额外抽牌走 <see cref="ModifyHandDraw"/>**（并进开局手牌抽牌数），与本体
/// `BagOfPreparation` / `RingOfTheSnake` / `DrawCardsNextTurnPower` 同一写法。
/// ⚠️ 不要改回在 `AfterPlayerTurnStart` 里 `CardPileCmd.Draw`：遗物「小提琴」（Fiddle）
/// 的 `ShouldDraw` 只放行 `fromHandDraw=true`，回合开始钩子里的额外抽会被整段吞掉
/// （2026-11-12 玩家反馈：2 层勇往直前在拥有小提琴时一张都没多抽）。
/// </summary>
public sealed class PressForwardPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HpLoss", 2m)
    ];

    /// <summary>
    /// 把 <c>HpLoss</c> 也塞进"dumb"描述（`GetDumbHoverTip` 只补 Amount，不补 DynamicVars），
    /// 这样任何 hover 路径都能解析 `{HpLoss}`。
    /// </summary>
    public override LocString Description
    {
        get
        {
            LocString description = base.Description;
            DynamicVars.AddTo(description);
            description.Add("Amount", Amount);
            return description;
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshValues();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this)
        {
            RefreshValues();
        }

        return Task.CompletedTask;
    }

    /// <summary>描述里的数值 = 每层 2 点生命值（层数通过 {Amount} 单独显示）。</summary>
    private void RefreshValues()
        => DynamicVars["HpLoss"].BaseValue = 2m * Amount;

    /// <summary>
    /// 每层 +1 张开局手牌：作为手牌抽牌数的一部分，吃得到小提琴的 `fromHandDraw=true` 放行，
    /// 也和其他改抽牌数的遗物/能力正常相加。
    /// </summary>
    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner.Player) return count;
        return count + Amount;
    }

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext, Owner, DynamicVars["HpLoss"].BaseValue,
            DamageProps.nonCardHpLoss, Owner);
    }
}
