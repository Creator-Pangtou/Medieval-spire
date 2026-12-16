using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 口罩（Mask）——瘟疫医生的罕见遗物。
/// 第 6 回合开始时，清除自身所有减益效果。
///
/// 实现要点：
///  - 计数按每场战斗重置（普通字段 + BeforeCombatStart 清零），即每场战斗的第 6 回合。
///  - 触发时机 = AfterPlayerTurnStart（己方回合开始，同 PreparationPower/TerminalIllnessPower）。
///  - 清除减益 = 净除卡同款：TypeForCurrentAmount == PowerType.Debuff + PowerCmd.Remove
///    （含临时型减益，如延缓的减力）。
///  - 一次性触发（第 6 回合）；若想改成"每 6 回合循环"，把 _turns == 6 改为 _turns % 6 == 0。
///  - **遗物角标显示当前回合数**（同本体「历石」StoneCalendar 的写法）：战斗中显示 1~5，
///    触发后/战斗外隐藏；每回合与战斗结束各刷一次 `InvokeDisplayAmountChanged()`。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class Mask : StS2Relic
{
    /// <summary>触发回合数。</summary>
    private const int TriggerTurn = 6;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    /// <summary>本场战斗已开始的回合数（每场战斗重置，不跨战斗保留）。</summary>
    private int _turns;

    /// <summary>显示当前回合数（像「历石」）；触发后或战斗外不显示角标。</summary>
    public override bool ShowCounter => DisplayAmount > -1;

    public override int DisplayAmount
    {
        get
        {
            if (!CombatManager.Instance.IsInProgress) return -1;
            if (IsCanonical) return -1;
            if (Owner is not { } owner || owner.PlayerCombatState is not { } combat) return -1;

            int turn = combat.TurnNumber;
            if (turn <= 0 || turn >= TriggerTurn) return -1;
            return turn;
        }
    }

    public override Task BeforeCombatStart()
    {
        _turns = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        _turns++;
        InvokeDisplayAmountChanged();
        if (_turns != TriggerTurn) return;

        Flash();

        //清除所有减益（含临时型——如延缓的减力，它们也是负面效果）。净除卡同款逻辑。
        List<PowerModel> debuffs = Owner.Creature.Powers
            .Where(p => p.IsDebuff())
            .ToList();

        foreach (PowerModel debuff in debuffs)
        {
            await PowerCmd.Remove(debuff);
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        //战斗结束后角标要立刻消失（DisplayAmount 战斗外返回 -1）。
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }
}
