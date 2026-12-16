using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 准备工作（Preparation）——2 费技能，罕见卡。
/// 获得 8 点格挡；本回合从手牌中选择 1（2）张保留，这些牌下次打出时费用 -1。
/// 参考猎手“计划妥当”的保留选择 + “沉睡精髓”的下次打出降费。
/// </summary>
public sealed class Preparation : StS2Card
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new CardsVar(1)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public Preparation()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        //选择手牌保留（不能选已经保留的）。
        var selection = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 0, DynamicVars.Cards.IntValue),
            card => !card.ShouldRetainThisTurn,
            this)).ToList();

        foreach (CardModel card in selection)
        {
            card.GiveSingleTurnRetain();
        }

        //延迟减费：选中牌**下回合**费用 -1（本回合费用正常；打出后/下下回合恢复），
        //由 PreparationPower 按"打出回合号"标记（仅标记回合的下一回合生效，多次打出互不污染）。
        if (await PowerCmd.Apply<PreparationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this) is { } prepPower)
        {
            int currentTurn = Owner.PlayerCombatState?.TurnNumber ?? 0;
            foreach (CardModel card in selection)
            {
                PreparationPower.MarkedTurn[card] = currentTurn;
            }
        }
    }

    protected override void OnUpgrade()
    {
        //升级：选牌 1→2。
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}