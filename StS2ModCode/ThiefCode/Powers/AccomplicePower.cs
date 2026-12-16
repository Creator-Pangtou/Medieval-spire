using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 共犯的载体：**该玩家在本场战斗中始终拥有 2 点预谋值**（层数无意义，只用 Single 当标记）。
///
/// ## 下限怎么实现 —— 拦"减少"，不重发
/// 预谋的消费是「打出攻击牌后整叠清零」（<see cref="PremeditationPower.AfterCardPlayed"/>
/// 里一句 `ModifyAmount(..., -Amount, ...)`）。本 power 用
/// <see cref="MegaCrit.Sts2.Core.Models.PowerModel.TryModifyPowerAmountReceived"/> 把**每一次减少**
/// 夹到"扣完不低于 2 点"：
///
///     允许的最大扣减 = 2 - 当前值      // 负数
///
/// 比这条线抠得更狠的增减都会被抬回线上（`modifiedAmount = Math.Min(floorDelta, 0m)`）。
/// 为什么**不**用"减完再补一次 `GainAsync`"：那条路会走一遍完整的"获得"流程
/// （钳上限、`AfterPowerAmountChanged` 通知、以及所有"获得预谋时"的钩子）——
/// 重发会多触发一遍这些钩子，还会和「精心谋划」的冻结打架。
/// 拦在源头就只有一个净效果：**他永远花不掉最后 2 点**。
///
/// ⚠️ 只拦**减少**（`amount < 0`）且只拦 <see cref="PremeditationPower"/> 这一个状态
/// —— 别人给队友加预谋、或队友自己攒到 4 点，本 power 一概不碰。
///
/// ⓘ 起手的 2 点由卡的 `OnPlay` 走 `Premeditation.GainAsync` 发放（那里有真正的
/// choiceContext，且"钳上限 + 挂已揭示标记"的活只该有一处实现）。
///
/// ⚠️ 图标按 entry 推导：`images/powers/accomplice_power.png`（缺失时静默回退占位图）。
/// </summary>
public sealed class AccomplicePower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Single：纯标记，重复打出不叠层（"2 点"是常量，不是层数）。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>
    /// 把预谋的每一次"减少"夹在 2 点以上（见类注释）。
    /// 签名与本体 `ArtifactPower` 的同名覆写逐字一致，两个游戏版本都吃得住。
    /// </summary>
    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target,
        decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;

        if (canonicalPower is not PremeditationPower) return false;
        if (target != Owner) return false;
        if (amount >= 0m) return false;                        //只管减少

        decimal current = Owner.GetPower<PremeditationPower>()?.Amount ?? 0m;
        decimal floorDelta = Cards.Accomplice.PremeditationFloor - current;   //能扣的最大幅度（≤0）

        if (amount >= floorDelta) return false;                //没抠穿下限，放行

        modifiedAmount = Math.Min(floorDelta, 0m);
        return true;
    }
}
