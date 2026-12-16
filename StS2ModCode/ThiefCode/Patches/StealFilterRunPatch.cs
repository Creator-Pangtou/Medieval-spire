using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;                          // MainFile

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 开局：清上一局残留 + 把本机屏蔽表广播出去 —— **必须打在 `RunManager.InitializeNewRun`**。
///
/// 本体在大厅点"开始"时 `NetService.SetBufferMessages(true)`（`RunManager.BeginRunLocally` /
/// `LobbyListener.BeginRun`），直到 `RunStarted` 触发**之前**才释放缓冲
/// （`SetBufferMessages(false)` 紧接着就是 `RunStarted?.Invoke(State)`）。
/// 因此在这段窗口里发出的消息在**每个客户端都于 RunStarted 之前送达**，且按同一条序列处理
/// → 各端的"远端屏蔽表"内容与时机完全一致 → <see cref="StealFilterSave.Bake"/> 的结果一致 ✓。
///
/// ⚠️ 早先的实现是**懒发**（第一次查卡池才发），落在缓冲窗口之外 —— 消息到得比候选集计算还晚，
/// 于是"随机造牌"类效果（白噪声/攻击药水/即兴表演/烟雾弹）在两端算出不同候选集，
/// 校验和不一致 → 卡崩（2026-10-12 玩家日志里 7 次 State divergence 全是这一类）。
///
/// 顺序**不能反**：先清上一局（<see cref="StealFilter.ResetForRun"/> / <see cref="StealFilterSave.Clear"/>），
/// 再广播 —— 反过来会把刚收到的开场广播清掉。
/// </summary>
[HarmonyPatch(typeof(RunManager), "InitializeNewRun")]
internal static class StealFilterRunPatch
{
    [HarmonyPostfix]
    private static void ResetAndBroadcastInsideBufferWindow()
    {
        try
        {
            StealFilter.ResetForRun();
            StealFilterSave.Clear();
            EscapedCombatSave.Clear();   //黑雾的"逃离楼层"记账（同一处生命周期清理）
            SeekRewards.Clear();         //寻觅的"待发奖励张数"账本（同上）
            StealFilter.BroadcastMineLoose();
        }
        catch (System.Exception e)
        {
            //同步失败绝不能拖垮开局：本机仍按自己的设置跑。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 跨角色取牌：开局广播失败: {e.Message}");
        }
    }
}
