using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 迸发（Surge）——0 费能力（罕见）。升级后获得**固有**（设计稿里的 `（固有）`）。
/// 本场战斗中，你的**琴音**的数值额外 +1（可叠加：打两张就是 +2）。
///
/// 2026-10-30 与「变奏曲」**对调了效果**：原本"升调/降调 → 回合末获得活力/韵律"那套
/// 搬去了变奏曲，迸发改成这条新效果。
///
/// 实现全在 <see cref="SurgePower"/>：它覆写 <c>ModifyPowerAmountGivenAdditive</c>，
/// 对"由琴音（<see cref="LuteNote"/>）施加的活力 / 韵律 / 琴音+ 的 ±力量"各 +Amount。
/// 这条 hook **同时**服务于卡面预览（<c>PowerVar&lt;T&gt;.UpdateCardPreview</c>）与实战施加
/// （<c>PowerCmd.Apply</c>）——所以已获得的琴音卡面会实时变、实际结算也一致，
/// 不需要手动改任何卡牌的 DynamicVars。
///
/// 描述里提到「琴音」，标金 + 挂卡牌悬停（照本体储君「迫降」对碎屑的做法）。
/// </summary>
public sealed class Surge : BardCard
{
    /// <summary>描述里提到「琴音」——挂它的卡牌悬停。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public Surge()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<SurgePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿里的 `（固有）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
