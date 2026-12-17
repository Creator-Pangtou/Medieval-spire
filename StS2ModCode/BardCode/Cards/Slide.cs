using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

using MedievalSpire.CardEffects;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 滑弦（Slide）——1 费攻击（罕见）。
/// 造成 6（9）点伤害。随机触发一张[gold]手牌[/gold]中的[gold]升调[/gold]、
/// [gold]降调[/gold]或[gold]落幕[/gold]效果。
///
/// 选中的牌**不会被打出**：只执行它的对应旋律效果文本（不检查费用/能量条件），
/// 牌留在手里。需要目标的牌由本牌按 <c>Rng.CombatTargets</c> 随机选敌；
/// 依赖该牌主效果数值的旋律（如叙事曲的"未被格挡伤害"）按卡面伤害值近似。
///
/// 效果本身走 <see cref="BardCard.ForceTriggerMelody"/>：和真实触发一样吃「合奏形态」的
/// 额外次数，并逐次广播给手鼓/余音绕梁/休止符/变奏曲等联动方。
///
/// 升级：伤害 6 → 9（不再涉及琴音张数）。
/// </summary>
public sealed class Slide : BardCard
{
    /// <summary>三个可触发的旋律关键词（顺序固定，随机候选表两端一致）。</summary>
    private static readonly CardKeyword[] TriggerableKeywords =
    [
        BardKeywords.Upbeat,
        BardKeywords.Downbeat,
        BardKeywords.Finale
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    /// <summary>描述里提到三个旋律关键词 → 各挂一个 hover（本牌自身不带这些关键词）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Upbeat),
        HoverTipFactory.FromKeyword(BardKeywords.Downbeat),
        HoverTipFactory.FromKeyword(BardKeywords.Finale)
    ];

    public Slide()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        Godot.Vector2? impact = null;
        if (cardPlay.Target is { } target)
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
                .Volley(Motif.Slide, remember: p => impact = p)
                .Execute(choiceContext);
        }

        // 候选 = 手牌里每一张带升调/降调/落幕的牌 × 每个它拥有的关键词。
        // 手牌顺序 + 固定关键词顺序 → 两端候选表一致；随机流走 CombatCardSelection。
        List<(BardCard Card, CardKeyword Keyword)> candidates = [];
        foreach (CardModel card in PileType.Hand.GetPile(owner).Cards)
        {
            if (card is not BardCard bardCard) continue;
            foreach (CardKeyword keyword in TriggerableKeywords)
            {
                if (MelodyHelper.HasLocalKeyword(card, keyword))
                {
                    candidates.Add((bardCard, keyword));
                }
            }
        }

        if (candidates.Count == 0) return;

        (BardCard chosen, CardKeyword chosenKeyword) =
            owner.RunState.Rng.CombatCardSelection.NextItem(candidates);

        // 旋律效果需要目标时随机选一个；没有合法目标就只结算伤害。
        Creature? effectTarget = chosen.TargetType switch
        {
            TargetType.AnyEnemy => owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies),
            TargetType.AnyAlly => owner.RunState.Rng.CombatTargets.NextItem(
                combatState.PlayerCreatures.Where(c => c.IsAlive && c != owner.Creature).ToList()),
            TargetType.AnyPlayer => owner.RunState.Rng.CombatTargets.NextItem(
                combatState.PlayerCreatures.Where(c => c.IsAlive).ToList()),
            _ => null
        };

        if ((chosen.TargetType is TargetType.AnyEnemy or TargetType.AnyAlly or TargetType.AnyPlayer)
            && effectTarget is null)
        {
            return;
        }

        // 假 CardPlay：牌不出手、不扣能量；EnergyValue 仍按牌面费用记，供效果里可能读到的费用口径使用。
        int cost = chosen.EnergyCost.GetAmountToSpend();
#if BETA
        var play = new CardPlay
        {
            Card = chosen,
            Player = owner,
            Target = effectTarget,
            ResultPile = PileType.None,
            Resources = new ResourceInfo
            {
                EnergySpent = 0,
                EnergyValue = cost,
                StarsSpent = 0,
                StarValue = 0
            },
            IsAutoPlay = true,
            PlayIndex = 0,
            PlayCount = 1
        };
#else
        var play = new CardPlay
        {
            Card = chosen,
            Target = effectTarget,
            ResultPile = PileType.None,
            Resources = new ResourceInfo
            {
                EnergySpent = 0,
                EnergyValue = cost,
                StarsSpent = 0,
                StarValue = 0
            },
            IsAutoPlay = true,
            PlayIndex = 0,
            PlayCount = 1
        };
#endif

        int pitch = chosenKeyword == BardKeywords.Upbeat ? 1 : chosenKeyword == BardKeywords.Downbeat ? -1 : 0;
        await CombatFlourish.ReturnNote(owner.Creature, impact, chosen, pitch);
        await chosen.ForceTriggerMelody(choiceContext, chosenKeyword, play);
    }

    /// <summary>升级：伤害 6 → 9。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
