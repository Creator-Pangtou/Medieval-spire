using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using StS2Mod.StS2ModCode;

namespace StS2Mod.StS2ModCode.Utils;

/// <summary>
/// 出牌动画的**兜底触发**：动画/音效失败绝不能连坐卡牌效果。
///
/// 背景（2026-12-06 玩家反馈「打出猛毒后无任何效果」的排查）：
/// 本模组大量卡牌（49 处）在 <c>OnPlay</c> 的第一行写
/// <c>await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", ...)</c>。
/// 引擎的 TriggerAnim 内部会走 <c>NCreature.SetAnimationTrigger</c>（BaseLib/第三方移植都会介入）
/// 和 <c>SfxCmd.Play</c>（角色施法音效）——**其中任何一步抛异常，await 都会把异常带回 OnPlay，
/// 后面的 PowerCmd.Apply / 伤害全部不执行**，玩家看到的就是"牌打出去了但什么都没发生"
/// （第三方安卓移植上贴图/音频管线出问题的概率尤其高）。
///
/// 这里把动画触发包成 best-effort：失败只记一条 Warn，卡牌照常结算。
/// 成功路径与直接 await 完全一致（等待时长不变）。
/// </summary>
internal static class SafeAnim
{
    public static async Task Trigger(Creature creature, string trigger, float waitTime)
    {
        try
        {
            await CreatureCmd.TriggerAnim(creature, trigger, waitTime);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 动画触发失败（已忽略，卡牌效果照常结算）: {trigger} {e.GetType().Name}: {e.Message}");
        }
    }
}
