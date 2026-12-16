using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 撬锁器（Lockpick）—— 罕见工具 token：**1 费**能力，获得 5（8）层赃物。由「一应俱全」放入手牌。
///
/// 六种工具里"产资源"的那一件：赃物会在战斗结束时按层数换成金币奖励
/// （载体是 <see cref="LootPower"/>，见它的类注释里那条 `AfterCombatEnd` 的时序）。
///
/// ⚠️ **费用是 1 不是 0**（2026-10-05 用户改）：它是六件工具里唯一要花能量的，
/// 因为"5（8）层赃物"直接等于金币收益，0 费会让「一应俱全」一发就白赚一大笔。
/// 升级不改费用（设计稿的 `1费` 没有括号），收益是层数 5 → 8。
///
/// 卡面用 `{Loot:diff()}`（普通 DynamicVar）而不是 `PowerVar&lt;LootPower&gt;`：
/// 与「窃取」「剽窃」保持同一套 key 口径（赃物是 power 不是关键词，hover 得自己挂）。
/// </summary>
public sealed class Lockpick : ThiefTool
{
    /// <summary>给了目标的资源层数：基础 5，升级 8（设计稿的 `5（8）`）。</summary>
    private const string LootKey = "Loot";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(LootKey, 5m)
    ];

    /// <summary>赃物是 power 不是关键词，卡面 hover 自己挂（与窃取/剽窃同款）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LootPower>()
    ];

    public Lockpick()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LootPower>(
            choiceContext, Owner.Creature, DynamicVars[LootKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：5 → 8（设计稿的 `5（8）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[LootKey].UpgradeValueBy(3m);
    }
}
