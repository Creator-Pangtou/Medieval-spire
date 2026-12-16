using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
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
/// 保养藏书（Maintain Library）——罕见技能：1 费，获得 5（8）点格挡，
/// **触发所有手牌的守藏效果**。
///
/// 只触发**真的有守藏效果**的手牌（守藏词条 / 变形卷轴标记），不做"是否被保留"的判定
/// ——这是主动整理藏书，等于当场结算一次所有人的守藏。
/// 遍历前先快照手牌列表：变形卷轴的守藏会把牌换掉，不能边遍历边改。
/// </summary>
public sealed class MaintainLibrary : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public MaintainLibrary()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        List<CardModel> hand = PileType.Hand.GetPile(owner).Cards.ToList();
        foreach (CardModel card in hand)
        {
            if (!HoardEffects.HasHoardEffect(card)) continue;
            await HoardEffects.TriggerAsync(choiceContext, card);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(3m);
}
