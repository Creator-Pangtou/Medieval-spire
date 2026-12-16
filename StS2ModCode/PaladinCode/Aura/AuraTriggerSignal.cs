using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.PaladinCode.Relics;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 「一次**真实**光环触发」的全局信号 —— 口径与「光环余波」完全一致：
/// 只在 <see cref="PaladinAuraCard.TriggerAuraAndNotify"/> 与 <see cref="GenericAura.Trigger"/>
/// 的 `notifyAsTrigger` 分支里发出。也就是：
///   · 算：回合开始的光环堆触发、冲击的额外次数、神圣新星 / 审判光环的主动触发、通用光环的触发；
///   · 不算：打出光环牌时"结算一次卡牌本身的效果"（v0.9.11 口径）。
///
/// ⚠️ **不能**用「遗物构造函数里订阅静态事件」的写法：游戏里的遗物是
/// `canonical.ToMutable()` 的 `MemberwiseClone` 副本，**构造函数只对 canonical 跑一次**，
/// 订阅落在 canonical 上；玩家背包里的可变副本永远收不到（处理器还会因 `IsMutable` 直接 return）
/// ——玩家看到的就是「圣钉计数一直显示 8」。这里改为按玩家身上的**可变遗物实例**直接派发。
///
/// 用 <c>Task</c> 而不是 <c>Action</c>：触发链里要 **await** 监听方，
/// 避免异步抽牌和后续触发交错。
/// </summary>
internal static class AuraTriggerSignal
{
    public static async Task RaiseAsync(PlayerChoiceContext choiceContext, Player owner)
    {
        //ToList：处理器里可能抽牌/触发别的效果，迭代期间牌组列表可能变化。
        foreach (HolyNail nail in owner.Relics.OfType<HolyNail>().ToList())
        {
            await nail.OnAuraTriggeredAsync(choiceContext, owner);
        }
    }
}
