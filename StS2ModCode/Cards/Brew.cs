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

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 调制（Brew）——0 费技能，罕见卡。
/// 从手牌中选择一张牌变为伤药（0 费技能 Token，打出获得 3 层再生，消耗）。消耗。
/// 升级：生成的伤药变为伤药+（4 层再生）。
/// 参考故障机器人“压缩”（选牌变形 + hover 预览生成牌）+“信号弹”自身的消耗。
/// </summary>
public sealed class Brew : StS2Card
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        // hover 预览生成的伤药（升级版显示伤药+），同原版“压缩”→“燃料”。
        HoverTipFactory.FromCard<Remedy>(IsUpgraded)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Brew()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //选择手牌中一张牌变为伤药。
        var selection = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1, 1),
            _ => true,
            this)).ToList();
        if (selection.Count == 0) return;

        CardModel target = selection.First();
        CardPileAddResult? result = await CardCmd.TransformTo<Remedy>(target);
        if (IsUpgraded && result.HasValue)
        {
            CardCmd.Upgrade(result.Value.cardAdded);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：无数值变化（伤药变为伤药+）。
    }
}