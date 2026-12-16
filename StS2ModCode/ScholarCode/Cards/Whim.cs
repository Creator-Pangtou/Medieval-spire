using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 奇思（Whim）——**稀有**能力：1 费，**获得 1 点智慧**；升级添加**固有**（2026-11-29 作者改稿：
/// 原来是 1（2）点智慧，升级 +1 层智慧 → 现在智慧固定 1 点，升级改为固有）。
///
/// 这是「智慧」目前唯一的产出入口：层数挂在 <see cref="WisdomPower"/> 上，
/// 之后所有法术牌里标蓝的数值（魔弹术段数、跃迁术抽牌、炎爆术费用）都会跟着变。
///
/// 用 <see cref="PowerVar{T}"/> 而不是裸 <see cref="DynamicVar"/>：这样卡面数字会走
/// `ModifyPowerAmountGiven` 的预览钩子（将来若有"施加的层数 +1"类效果也能显示），
/// 并且能自动挂 power 的 hover。
/// </summary>
public sealed class Whim : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WisdomPower>("Wisdom", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)]);

    public Whim()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<WisdomPower>(
            choiceContext, owner.Creature, DynamicVars["Wisdom"].BaseValue, owner.Creature, this);
    }

    /// <summary>升级添加「固有」（设计稿 2026-11-29：智慧固定 1 点，升级不再 +1）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
