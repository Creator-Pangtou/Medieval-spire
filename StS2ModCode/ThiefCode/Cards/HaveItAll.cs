using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 应有尽有（Have It All）—— 稀有**能力**：2（1）费，
/// **每当你打出一张非黑色的非工具牌，将一张普通工具放入手牌**。
///
/// 与「一应俱全」是配套的两条路：那张是"一次性发一堆稀有工具"，这张是"慢慢攒普通工具"。
/// 触发与判据详见 <see cref="HaveItAllPower"/>（三个判据：非黑色 / 非工具 / 只发普通工具）。
///
/// 它是**能力牌**（打出后一直挂着），所以"生成工具"这件事由 power 的钩子做，
/// 卡自己只负责把 power 挂上并把费用/升级处理好。
/// </summary>
public sealed class HaveItAll : ThiefCard
{
    /// <summary>卡面提到「其他颜色」以外的两个自定义术语 → 挂上「工具」「非黑色」的 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool),
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    public HaveItAll()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<HaveItAllPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：2 费 → 1 费（设计稿的 `2（1）费`）。效果不变。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
