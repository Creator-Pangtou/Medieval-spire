using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 卡农（Canon）——1（0）费能力（稀有）。
/// 每个回合开始时，打出**你上一回合最后打出的那张落幕牌的复制品**。
///
/// 参考的是本体的**事件遗物「历史课」**（<c>HistoryCourse</c>）：它在回合开始的前置阶段
/// 查战斗历史，找出"上一回合、属于自己、且不是复制品"的最后一次出牌，然后
/// <c>CardCmd.AutoPlay(上下文, 牌.CreateDupe(), null)</c>。
/// 本牌把那套逻辑收窄成**落幕牌**（带「落幕」关键词的牌），其余一模一样，
/// 所以"上一回合最后一手是什么，这回合就自动再来一遍"。
///
/// 效果落在 <see cref="CanonPower"/> 上（能力牌打完就离开战斗，钩子只能挂在 power 上）。
/// 升级只改费用（1 → 0）。
/// </summary>
public sealed class Canon : BardCard
{
    /// <summary>描述里提到的关键词的 hover 说明（2026-09-25 全面审查补齐）。
    /// 描述里提到「落幕」，但本牌**自己不拥有**该词条（它只复制落幕牌），
    /// 所以引擎不会自动补这条 hover。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Finale)
    ];

    public Canon()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<CanonPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：费用 1 → 0（效果不变）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
