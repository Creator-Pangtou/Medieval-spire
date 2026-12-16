using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 古老法典：**战斗结束后，随机升级拥有者牌组中的 N 张牌**（N = 层数，每次打出 +2）。
///
/// 做法照本体先古遗物**「战锤」WarHammer**（作者 2026-11-30 指定）的取牌 / 随机 / 升级口径：
///   · 随机用 `PileType.Deck.GetPile(player).Cards` 里筛 `IsUpgradable` →
///     `StableShuffle(EngineCompat.NonCombatGenerationRng(player))` → `Take(N)`（多人一致）。
///     ⚠️ 随机流按版本取：0.113+ 是每玩家 `PlayerRng.NonCombatGeneration`；0.111 没有这条流，
///     退回 `RunState.Rng.Niche`（0.111 的战锤就是这么写的）——主树按 0.111 编译、同一份 dll 跑 0.114；
///   · 升级用 `CardCmd.Upgrade`（`IsInProgress = false` 之后，不会被挡）。
///
/// ⚠️ **钩子必须用 `AfterCombatEnd`，不能用 `AfterCombatVictory`**（2026-12-02 作者实机反馈"不触发"）：
/// `CombatManager.EndCombatInternal` 的顺序是
/// `Hook.AfterCombatEnd` →（各玩家）`Player.AfterCombatEnd()` → `Hook.AfterCombatVictory`，
/// 而 `Player.AfterCombatEnd()` 里就调了 `Creature.RemoveAllPowersInternalExcept()`
/// —— **分发 AfterCombatVictory 时 power 已经从生物身上移除了**，power 上的
/// `AfterCombatVictory` 永远收不到（战锤是**遗物**，遗物不随这个清理移除，所以它用哪条都行）。
/// `AfterCombatEnd` 是"power 还在"的最后一个窗口（本模组 MilitaryPay / ForbiddenBookPower 同款）。
///
/// **可见 power**（2026-11-30 作者补了 `arts/古老法典-power.PNG` 后改为进 buff 栏，
/// 层数 = 战斗结束时升级的张数；本体「禁忌魔典」`ForbiddenGrimoirePower` 同样可见）。
/// </summary>
public sealed class ElderCodexPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        // 过图/结算的零容错窗口：异常一律吞掉并记日志（同 SheetMusic/象牙梳）。
        try
        {
            UpgradeRandomDeckCards();
        }
        catch (Exception e)
        {
            Godot.GD.PushError($"[ScholarMod] 古老法典升级牌组失败（已吞掉，避免影响过图）: {e}");
        }

        return Task.CompletedTask;
    }

    private void UpgradeRandomDeckCards()
    {
        if (Owner.Player is not { } player) return;

        int count = (int)Amount;
        if (count <= 0) return;

        IEnumerable<CardModel> cards = PileType.Deck.GetPile(player).Cards
            .Where(c => c.IsUpgradable)
            .ToList()
            .StableShuffle(EngineCompat.NonCombatGenerationRng(player))
            .Take(count);

        foreach (CardModel card in cards)
        {
            CardCmd.Upgrade(card);
        }
    }
}
