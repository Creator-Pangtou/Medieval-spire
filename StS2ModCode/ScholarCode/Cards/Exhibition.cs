using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 展览（Exhibition）——稀有攻击：2 费，**消耗**。
/// 造成 15 点伤害；**触发所有手牌的守藏效果 2（3）次。**
///
/// · 伤害固定 15（升级只加次数）；
/// · 手牌先快照一次，再对每张有守藏效果的牌**连触发 N 次**（每次触发都走
///   <see cref="HoardEffects.TriggerAsync"/>：学者守藏 + 呵护标记统一口径，
///   触发时也会闪白光）；变形卷轴这类"触发后自身变化"的牌，后续触发按变化后的牌再判。
/// </summary>
public sealed class Exhibition : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        new DynamicVar("Times", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public Exhibition()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        int times = DynamicVars["Times"].IntValue;
        List<CardModel> hand = PileType.Hand.GetPile(owner).Cards.ToList();
        for (int round = 0; round < times; round++)
        {
            foreach (CardModel card in hand)
            {
                if (!HoardEffects.HasHoardEffect(card)) continue;
                await HoardEffects.TriggerAsync(choiceContext, card);
            }
        }
    }

    protected override void OnUpgrade()
        => DynamicVars["Times"].UpgradeValueBy(1m);
}
