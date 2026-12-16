using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 万灵药（Panacea）的 power（2026-12-03 作者重做）：
/// **每回合开始时，失去所有减益效果；每失去一种减益效果，随机获得 1 层增益效果。**
///
/// 口径：
///  · 清除 = 净除卡/口罩同款：按 `IsDebuff()` 取当前所有减益（含负数力量/敏捷、含临时型），
///    逐个 `PowerCmd.Remove`；
///  · "一种" = 按 power 类型计（同类多实例只算一次），先快照再清，清完按种类数抽增益；
///  · 随机增益池与奇异药水/剔除同源（`RandomPowerPools`），RNG 走
///    `RunState.Rng.CombatCardSelection` 共享流，多人 lockstep 一致；
///  · 回合开始时机 = `AfterPlayerTurnStart`（同病入膏肓/口罩）。清除本身是减益的**减少**，
///    `IsDebuffAmount` 不会把它当成施加减益，因此不会反向触发茁壮成长/以毒攻毒。
///
/// StackType = Counter：**可叠加**，层数即倍率——叠加后每失去一种减益，
/// 随机获得 Amount 层同一增益（2 张 = 每失去一种给 2 层）。
/// </summary>
public sealed class PanaceaPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner) return;
        if (Owner.CombatState?.RunState is not { } runState) return;

        List<PowerModel> debuffs = Owner.Powers.Where(p => p.IsDebuff()).ToList();
        if (debuffs.Count == 0) return;

        // "每失去一种"：按类型计；先快照，避免清除过程中列表变化。
        int types = debuffs.Select(p => p.GetType()).Distinct().Count();

        Flash();
        foreach (PowerModel debuff in debuffs)
        {
            await PowerCmd.Remove(debuff);
        }

        for (int i = 0; i < types; i++)
        {
            int buff = runState.Rng.CombatCardSelection.NextInt(RandomPowerPools.BuffPoolSize);
            //每失去一种减益：随机一种增益，层数 = 本 power 层数（可叠加，2 张 = 2 层）。
            //applier 必须是自身施法者（勒杀/湮灭等会解引用 Applier）；非出牌来源传 null cardSource。
            await RandomPowerPools.ApplyBuff(choiceContext, Owner, buff, Amount, Owner, null);
        }
    }
}
