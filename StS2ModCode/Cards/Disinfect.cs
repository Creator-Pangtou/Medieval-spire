using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 消毒（Disinfect）——2 费技能，稀有卡。消耗。
/// 将手牌中所有的状态牌和诅咒牌变化为伤药（升级为伤药+）。
/// 参考原版压缩（Compact）：IsTransformable + CardType.Status 过滤 + CardCmd.Transform。
/// </summary>
public sealed class Disinfect : StS2Card
{
    private const string _upgradedRemedyKey = "UpgradedRemedy";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        //2026-09-24 hover 审查补：
        HoverTipFactory.Static(StaticHoverTip.Transform),
        // hover 预览生成的伤药（升级版显示伤药+），同调制（Brew）/原版“压缩”。
        HoverTipFactory.FromCard<Remedy>(IsUpgraded)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_upgradedRemedyKey, 0m)
    ];

    public Disinfect()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //手牌中所有可变形的状态/诅咒牌。
        List<CardModel> targets = PileType.Hand.GetPile(Owner).Cards
            .Where(c => c != null && c.IsTransformable &&
                        (c.Type == CardType.Status || c.Type == CardType.Curse))
            .ToList();

        foreach (CardModel target in targets)
        {
            CardModel remedy = combatState.CreateCard<Remedy>(Owner);
            //升级：生成的伤药变为伤药+（DynamicVars——不用 IsUpgraded：模组卡该属性不可靠）。
            if (DynamicVars[_upgradedRemedyKey].BaseValue >= 1m)
            {
                CardCmd.Upgrade(remedy);
            }
            await CardCmd.Transform(target, remedy);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：生成的伤药变为伤药+。
        DynamicVars[_upgradedRemedyKey].UpgradeValueBy(1m);
    }
}
