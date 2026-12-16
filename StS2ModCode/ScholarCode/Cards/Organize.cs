using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 整理（Organize）——普通技能：1 费，获得 8（10）点格挡，
/// **选择至多 1（2）张手牌在本回合将其保留**（后半句不变）。
///
/// 选牌 `CardSelectorPrefs(prompt, 0, RetainCount)`：最少 0 张（可以不选/取消），
/// 最多 = 当前 1（2）张；选中的牌打单回合保留标记（`GiveSingleTurnRetain`），回合结束不清除。
/// </summary>
public sealed class Organize : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar("RetainCount", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(CardKeyword.Retain)]);

    public Organize()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        int maxRetain = DynamicVars["RetainCount"].IntValue;
        if (maxRetain <= 0) return;

        LocString prompt = new("cards", Id.Entry + ".selectionScreenPrompt");
        IEnumerable<CardModel> chosen = await CardSelectCmd.FromHand(
            choiceContext,
            owner,
            new CardSelectorPrefs(prompt, 0, maxRetain),
            filter: null,
            source: this);

        foreach (CardModel card in chosen)
        {
            card.GiveSingleTurnRetain();
        }
    }

    protected override void OnUpgrade()
    {
        // 格挡 8 → 10；保留张数 1 → 2（后半句不变）。
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["RetainCount"].UpgradeValueBy(1m);
    }
}
