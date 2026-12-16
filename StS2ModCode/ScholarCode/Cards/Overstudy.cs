using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 透支学习（Overstudy）——稀有**能力**：0 费。
/// **获得 3 点能量。抽 2（3）张牌。在你的回合开始时，随机使一张手牌在本回合无法被打出。**
/// （可叠加：打出 2 张就会锁 2 张手牌——层数 = 每回合锁的张数。）
///
/// 锁牌在 <see cref="OverstudyPower"/>：回合开始（抽牌后）随机给手牌加 `Unplayable` 关键词，
/// 回合结束时移除；关键词变化走 `CardCmd.ApplyKeyword / RemoveKeyword`（会触发卡面刷新）。
/// 持续副作用是负面效果，power 按 Debuff（红）显示。
/// </summary>
public sealed class Overstudy : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public Overstudy()
        : base(0, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PlayerCmd.GainEnergy(3, owner);

        int draw = DynamicVars.Cards.IntValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }

        await PowerCmd.Apply<OverstudyPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Cards.UpgradeValueBy(1m);
}
