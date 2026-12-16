using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 暂歇（Respite）——1 费技能，罕见卡。
/// 抽 3（5）张牌并在本回合将其保留，然后结束回合。
/// 参考虚空形态的主动结束回合（EndTurn）+ 计划妥当的单回合保留。
/// </summary>
public sealed class Respite : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public Respite()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //记录打牌前的手牌（快照！Cards 是引用——Draw 会修改同一列表，引用会导致
        //handBefore.Count 同步增长 → 保留循环 0 次 → 保留从未添加）。
        List<CardModel> handBefore = PileType.Hand.GetPile(Owner).Cards.ToList();

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);

        //新抽的牌本回合保留（回合结束不被弃置）。
        var pile = PileType.Hand.GetPile(Owner);
        for (int i = handBefore.Count; i < pile.Cards.Count; i++)
        {
            pile.Cards[i].GiveSingleTurnRetain();
        }

        //结束自己的回合（参考虚空形态：canBackOut=false，无后续回调）。
        PlayerCmd.EndTurn(Owner, false, null);
    }

    protected override void OnUpgrade()
    {
        //升级：抽牌 3→5。
        DynamicVars.Cards.UpgradeValueBy(2);
    }
}
