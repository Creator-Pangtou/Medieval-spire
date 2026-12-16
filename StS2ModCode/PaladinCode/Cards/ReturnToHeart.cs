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
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 静坐（Return to the Heart，内部 entry 不变）——1 费罕见技能：
/// 抽 3（4）张牌，从**抽到的牌**里选一张本回合保留；被保留的牌本回合无法打出。
///
/// 选择用 `CardSelectCmd.FromHand`（本体 Glimmer 同款：在 OnPlay 里弹手牌选择），
/// 过滤器只放行"这次抽到的、且仍在手牌里的牌"（手牌满时抽牌会溢到弃牌堆，那张选不了）。
/// 保留用 `CardModel.GiveSingleTurnRetain()`——引擎自带的「本回合保留」，
/// 回合结束由 `EndOfTurnCleanup` 自动清掉。
/// "本回合无法打出"由隐藏的 <see cref="MeditationLockPower"/> 通过 `ShouldPlay` 拦截，
/// 该 power 在拥有者回合结束时自灭，下回合恢复可打出。
/// </summary>
public sealed class ReturnToHeart : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public ReturnToHeart()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        IEnumerable<CardModel> drawn = await CardPileCmd.Draw(
            choiceContext, DynamicVars.Cards.BaseValue, Owner);

        // 只对仍留在手牌里的已抽牌生效（手牌满时引擎会把抽到的牌改弃，那张无从选择）。
        HashSet<CardModel> drawnSet = new(drawn, ReferenceEqualityComparer.Instance);
        CardPile hand = PileType.Hand.GetPile(Owner);
        if (!hand.Cards.Any(drawnSet.Contains)) return;

        CardModel? chosen = (await CardSelectCmd.FromHand(
                choiceContext,
                Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, 1),
                drawnSet.Contains,
                this))
            .FirstOrDefault();
        if (chosen is null) return;

        chosen.GiveSingleTurnRetain();

        await PowerCmd.Apply<MeditationLockPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this, silent: true);
        Owner.Creature.GetPower<MeditationLockPower>()?.Lock(chosen);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
