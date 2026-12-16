using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 未竟之路（Unfinished Path）——圣骑士的**第二张初始牌**，誓言/任务牌。
///
/// 三局两胜式的分叉：战斗结束时按最终荣耀方向累计对应分支的胜场，
/// 任一方先累计 2 场即变化为对应牌（**没有额外回血/加最大生命值**）：
///   · 正荣耀累计 2 场 → 变化为「磨炼」；
///   · 负荣耀累计 2 场 → 变化为「屠杀」；
///   · 荣耀 = 0 → 两边都不累计。
///
/// 两个分支各自独立计数（正负混着打时谁先到 2 谁生效）。
/// 挂在 `AfterCombatEnd`：这是 power 尚未被清除的最后一个窗口，能读到最终荣耀；
/// 只处理**牌组里的本体卡**（`Pile.Type == Deck`），战斗克隆不参与，避免双触发。
/// </summary>
public sealed class UnfinishedPath : PaladinVowCard
{
    private const int RequiredWins = 2;

    private int _positiveWins;
    private int _negativeWins;

    /// <summary>衍生牌 hover：两条分支的下一张（磨炼 / 屠杀）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GloryTip,
        HoverTipFactory.FromCard<Tempering>(),
        HoverTipFactory.FromCard<Massacre>()
    ];

    /// <summary>卡面括号里的剩余场数（2 - 对应分支已累计胜场）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("PositiveRemaining", RequiredWins),
        new DynamicVar("NegativeRemaining", RequiredWins)
    ];

    [SavedProperty]
    public int StS2Mod_PositiveWins
    {
        get => _positiveWins;
        set
        {
            AssertMutable();
            _positiveWins = value;
            RefreshRemaining();
        }
    }

    [SavedProperty]
    public int StS2Mod_NegativeWins
    {
        get => _negativeWins;
        set
        {
            AssertMutable();
            _negativeWins = value;
            RefreshRemaining();
        }
    }

    private void RefreshRemaining()
    {
        if (DynamicVars.ContainsKey("PositiveRemaining"))
        {
            DynamicVars["PositiveRemaining"].BaseValue =
                Math.Max(0m, (decimal)(RequiredWins - _positiveWins));
        }

        if (DynamicVars.ContainsKey("NegativeRemaining"))
        {
            DynamicVars["NegativeRemaining"].BaseValue =
                Math.Max(0m, (decimal)(RequiredWins - _negativeWins));
        }
    }

    /// <summary>过房间/读档后刷新卡面剩余场数（SavedProperty 恢复顺序的兜底）。</summary>
    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (IsInDeck) RefreshRemaining();
        return Task.CompletedTask;
    }

    /// <summary>战斗开始时再刷一次，保证战斗内的牌组视图显示正确。</summary>
    public override Task BeforeCombatStart()
    {
        if (IsInDeck) RefreshRemaining();
        return Task.CompletedTask;
    }

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        if (!IsInDeck || Owner.Creature.IsDead) return;

        int glory = Owner.Creature.GetPower<GloryPower>()?.Amount ?? 0;

        if (glory > 0)
        {
            StS2Mod_PositiveWins++;
            if (StS2Mod_PositiveWins < RequiredWins) return;

            var result = await CardCmd.TransformTo<Tempering>(this);
            if (result?.cardAdded is PaladinVowCard next) next.SkipVictoryThisCombat = true;
        }
        else if (glory < 0)
        {
            StS2Mod_NegativeWins++;
            if (StS2Mod_NegativeWins < RequiredWins) return;

            var result = await CardCmd.TransformTo<Massacre>(this);
            if (result?.cardAdded is PaladinVowCard next) next.SkipVictoryThisCombat = true;
        }
    }
}
