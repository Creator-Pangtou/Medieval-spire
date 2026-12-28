using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 魔镜（Magic Mirror）——学者专属**稀有**遗物：
/// **战斗开始时，从 3 张随机牌中选择 1 张加入你的手牌，并使其获得保留。**
///
/// 形制照本体先古遗物「抉择悖论」ChoicesParadox（5 选 1 入手）：
///   · 时机 `AfterPlayerTurnStart` + `TurnNumber == 1`——首回合抽完牌后弹选择，
///     不在 `BeforeCombatStart` 弹（那里不能做选择）；
///   · 候选 = `CardFactory.GetDistinctForCombat` 从**本角色卡池**抽 3 张随机牌的战斗克隆，
///     随机流 `Rng.CombatCardGeneration`（多人锁步一致；过滤口径同本体随机造牌，
///     `CanBeGeneratedInCombat == false` 的 Token 等不会入池）；
///   · 选择用 `CardSelectCmd.FromSimpleGrid`（多人同步的通用格栅，选 1 张）；
///   · 保留在**选择前**给三张候选全部挂上（乱序展示、只有选中的那张会入手）；
///   · 选中的牌 `CardPileCmd.AddGeneratedCardToCombat(..., Hand)` 入手。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class MagicMirror : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(3)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Retain)];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner) return;
        if (Owner.PlayerCombatState is not { TurnNumber: 1 }) return;

        Flash();

        List<CardModel> cards = CardFactory.GetDistinctForCombat(
            Owner,
            MedievalCardPool.InStableOrder(Owner.Character.CardPool.GetUnlockedCards(
                Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)),
            DynamicVars.Cards.IntValue,
            Owner.RunState.Rng.CombatCardGeneration).ToList();

        //理论不会为空；真为空就直接跳过，避免卡死在选择界面（照 ChoicesParadox 的防软锁）。
        if (cards.Count == 0) return;

        foreach (CardModel card in cards)
        {
            CardCmd.ApplyKeyword(card, CardKeyword.Retain);
        }

        foreach (CardModel chosen in await CardSelectCmd.FromSimpleGrid(
            choiceContext, cards, Owner,
            new CardSelectorPrefs(L10NLookup("STS2MOD-MAGIC_MIRROR.selectionScreenPrompt"), 1)))
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }
}
