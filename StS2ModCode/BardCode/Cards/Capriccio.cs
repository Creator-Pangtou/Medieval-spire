using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 随想（Capriccio）——0 费技能（罕见）。消耗（升级后去掉）。
/// 获得 2 点能量；把**手牌中所有牌**的耗能随机化（0~3 费均匀）。
///
/// 与「拨弦」用的是同一套随机化（照本体「异蛇之眼」ConfusedPower 的口径）：
/// 随机流走 <c>Rng.CombatEnergyCosts</c>——专门给费用用的那条，多人同步。
///
/// 它是纯粹的赌：便宜牌变贵、贵牌变便宜，0 费换一次"洗牌"；2 点能量是固定收益，
/// 升级只去掉消耗、不再改能量数值。名字是"随想曲"：结构自由、兴之所至的体裁。
///
/// 三处不参与随机化的牌（与拨弦同一套筛子）：X 费牌、不可打出的牌、
/// 以及费用被锁定的牌（完美谢幕）——最后一类写进去的值读取时会被钉回去，
/// 白占一次随机名额还会往修饰符链里留垃圾。
///
/// 升级**去掉消耗**（设计稿里的「（升级后去掉消耗）」），其余不变。
/// </summary>
public sealed class Capriccio : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    public Capriccio()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        Rng rng = owner.RunState.Rng.CombatEnergyCosts;

        //先快照再遍历——改费会让卡面刷新，别抱着实时视图。
        foreach (CardModel card in PileType.Hand.GetPile(owner).Cards.ToList())
        {
            if (card.EnergyCost.CostsX) continue;
            if (card.EnergyCost.Canonical < 0) continue;
            if (card is BardCard bard && bard.HasFixedCost) continue;

            card.EnergyCost.SetThisCombat(rng.NextInt(4));
            NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
        }

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, owner);
    }

    /// <summary>升级：去掉消耗（设计稿里的 `（升级后去掉消耗）`）。</summary>
    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
