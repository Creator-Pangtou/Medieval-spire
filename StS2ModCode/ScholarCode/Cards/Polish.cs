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
/// 擦亮（Polish）——普通攻击：1 费，造成 5 点伤害。
/// **随机触发一个手牌中的守藏效果 1（2）次**（升级后 2 次，每次独立随机抽取）。
///
/// 候选 = 手牌里当前拥有任意守藏效果的牌（学者守藏/变形卷轴标记/呵护追加），
/// 每次触发都重新扫一遍手牌（前一次触发可能把牌变形/换掉）。
/// 触发走 <see cref="HoardEffects.TriggerAsync"/>，与保养藏书同一口径。
/// </summary>
public sealed class Polish : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new DynamicVar("Times", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public Polish()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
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
        for (int i = 0; i < times; i++)
        {
            List<CardModel> candidates = PileType.Hand.GetPile(owner).Cards
                .Where(HoardEffects.HasHoardEffect)
                .ToList();
            if (candidates.Count == 0) break;

            CardModel? card = owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (card is null) break;

            await HoardEffects.TriggerAsync(choiceContext, card);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars["Times"].UpgradeValueBy(1m);
}
