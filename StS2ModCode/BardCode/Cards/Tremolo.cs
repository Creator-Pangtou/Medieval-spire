using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 练习曲（Etude）——1 费攻击（普通）。对所有敌人造成 5（7）点伤害，并将 1 张琴音放入手牌。
/// **乐曲**：抽到这张牌时自动打出（不支付能量）。
///
/// 它是"抽到就免费打出去"的典型：给全体挂 5 点伤害、放一张琴音进手牌，然后进弃牌堆
/// （不带回声就不会回手）。
/// 自动打出的记账见 <see cref="BardCard.PlayedCost"/>——按牌面费用 1 记进"上一张牌"。
/// </summary>
public sealed class Tremolo : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Melody];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    /// <summary>描述里提到「琴音」——挂它的卡牌悬停。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public Tremolo()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //伤害之后再发牌（与滑弦同口径：先把伤害结算掉，再看琴音飞进手里）。
        //发的永远是**普通琴音**（与律动/滑弦/古琴一致）。
        List<CardModel> notes = [combatState.CreateCard<LuteNote>(Owner)];
        await CardPileCmd.AddGeneratedCardsToCombat(notes, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
