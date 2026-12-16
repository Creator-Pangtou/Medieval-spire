using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 勤学（Diligence）——稀有技能：2 费，**消耗**。
/// **本回合你不会获得枯竭。** **升级添加保留**（「（保留）」）。
/// （2026-12-05 作者改版：旧版是「用书签填满你的手牌」，改为当回合枯竭免疫。）
///
/// 免疫走 <see cref="DiligencePower"/>：在 `Hook.ModifyPowerAmountReceived` 上把
/// `DepletionPower` 的加层改成 0（透支、其他卡/药水等所有来源同一入口）；
/// power 在**自己回合结束**时移除，对应「本回合」。
/// </summary>
public sealed class Diligence : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]);

    public Diligence()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<DiligencePower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
