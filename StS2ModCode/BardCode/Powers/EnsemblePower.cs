using System;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Vfx;
using StS2Mod.StS2ModCode;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 合奏形态（Ensemble Form）——纯标记 power，本身不挂任何钩子。
///
/// 作用方式：升调 / 降调 / 落幕的**结算次数**由
/// <see cref="StS2Mod.BardCode.Utils.MelodyHelper.GetTriggerTicks"/> 读取本 power 的
/// 层数决定（基础 1 次，每层 +1）。StackType 为 Counter，所以打多张会叠加。
///
/// 这是照瘟疫医生「精益求精」的范式（RefinementPower + MasteryHelper.GetTicks）：
/// 机制不集中在某个钩子里，而是每张卡在自己的 OnPlay 里循环消费触发次数。
/// </summary>
// ⚠️ 类名必须避开本体同名能力（0.113/0.114 本体新增 Models.Powers.EnsemblePower）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-ENSEMBLE_POWER
// （能力图标路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-ENSEMBLE_POWER")]
public sealed class BardEnsemblePower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>合奏形态的左右虚影（纯本地视觉；能力移除时淡出）。</summary>
    private EnsembleEchoFx? _fx;

    /// <summary>
    /// 首次施加时创建虚影。层数增加不会重复走这里；若旧节点已被外部释放则补建一次。
    /// </summary>
    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (_fx is not null && GodotObject.IsInstanceValid(_fx))
            return Task.CompletedTask;

        try
        {
            _fx = EnsembleEchoFx.TryCreate(Owner);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影启动失败: {e.Message}");
        }
        return Task.CompletedTask;
    }

    /// <summary>能力移除（战斗结束/驱散）时让两侧虚影淡出并自毁。</summary>
    public override Task AfterRemoved(Creature oldOwner)
    {
        try
        {
            _fx?.Stop();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影停止失败: {e.Message}");
        }
        _fx = null;
        return Task.CompletedTask;
    }
}
