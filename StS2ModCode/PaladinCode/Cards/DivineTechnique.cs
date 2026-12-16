using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Patches;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神授之术（Divine Technique）——2 费稀有技能，消耗；升级后 1 费。
/// 获得 5 点格挡（升级不再提高）；然后选择手牌中的一张技能/攻击牌，为其添加「光环」和「消耗」。
///
/// 被选中的牌会变成通用光环：打出时**照常走正常出牌流程**（原牌自己 OnPlay，吃活力/
/// 附魔/荆棘反伤），结算后进光环牌堆；之后每个回合开始用反射执行原牌效果
/// （随机目标；需要选牌的效果仍会弹出）。
/// </summary>
public sealed class DivineTechnique : PaladinCard
{
    /// <summary>卡面提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    public DivineTechnique()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 设计稿：先获得格挡，再选牌。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            CanBeInfused,
            this)).FirstOrDefault();

        if (chosen == null) return;

        await GenericAura.EnsureManager(choiceContext, Owner);

        // 原生光环牌自己会走 PaladinAuraCard.OnPlay/替换/冲击逻辑，不需要通用状态。
        // ⚠️ 这里**不再**改被选中牌的 TargetType：手动打出光环牌必须和普通牌一样选目标；
        // 只有光环堆触发（GenericAura.Trigger）才由那条路径自己随机选目标（2026-11-20 作者口径）。
        if (chosen is not PaladinAuraCard)
        {
            GenericAura.Mark(chosen);
        }

        CardCmd.ApplyKeyword(chosen, PaladinKeywords.Aura, CardKeyword.Exhaust);
    }

    private bool CanBeInfused(CardModel card)
    {
        if (card == this) return false;
        if (card.Type is not (CardType.Skill or CardType.Attack)) return false;
        if (card.Keywords.Contains(CardKeyword.Unplayable)) return false;
        if (card.Keywords.Contains(PaladinKeywords.Aura)) return false;
        if (card.EnergyCost.CostsX || card.HasStarCostX) return false;
        if (card.TargetType is TargetType.Osty or TargetType.TargetedNoCreature) return false;

        if (Owner.RunState.Players.Count <= 1
            && card.TargetType is TargetType.AnyAlly or TargetType.AllAllies)
        {
            return false;
        }

        return true;
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
