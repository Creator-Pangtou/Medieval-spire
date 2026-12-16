using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 让「不绝」（<see cref="UnceasingPower"/>）也能拦住**活力**的消耗。
///
/// 韵律是我们自己的 power（<see cref="CadencePower"/>），直接在它内部加一道判断就行；
/// 但活力是**本体**的 <c>VigorPower</c>，改不动源码，只好挂 Harmony。
///
/// 本体活力的结算链：<c>BeforeAttack</c>（武装 + 记起始层数）→ <c>ModifyDamageAdditive</c>（加成）
/// → <c>AfterAttack</c>（<c>PowerCmd.ModifyAmount(-起始层数)</c> 整叠扣除）。
/// 唯一真要跳过的是最后那一步，所以只拦 <c>AfterAttack</c>——前面的武装与加成照常发生
/// （这正是我们要的：**加成给，但不扣**）。
///
/// ⚠️⚠️ **这里是本工程踩过的最隐蔽的一个坑：prefix 返回 false 跳过 async 方法必须补 __result。**
///
/// <c>VigorPower.AfterAttack</c> 的签名是 <c>async Task</c>，而引擎是这样调它的：
/// <code>
/// await model.AfterAttack(choiceContext, command);      // Hook.AfterAttack
/// </code>
/// Harmony 跳过方法体时，返回值取 <c>__result</c> 的**默认值**——对引用类型就是 <c>null</c>。
/// 于是那行 <c>await</c> 拿到的是 **null Task** → NullReferenceException → 异常抛在
/// <c>Hook.AfterAttack</c> 的遍历里 → **这次出牌动作永远走不完，游戏卡死**。
/// 现象就是"身上有不绝、打一张攻击牌就卡住"——因为只有攻击牌会触发 AfterAttack。
///
/// 所以前缀里**必须**随手塞一个已完成的 Task：
/// <code>
/// __result = Task.CompletedTask;
/// return false;
/// </code>
/// 规则：**凡是要跳过的方法，先看它是不是 async Task / ValueTask**。是的话就得给 __result，
/// 否则调用方那一侧的 await 必炸。同步 void 方法（如 BeatCostChangePatch 拦的那五个改费入口）
/// 没有这个问题。
///
/// 判据是"owner 身上有没有不绝"。不绝是我们模组的 power，本体永远不会有，
/// 所以这条补丁对原版玩法零影响。
/// </summary>
[HarmonyPatch(typeof(VigorPower), "AfterAttack")]
internal static class VigorNoConsumeWhileUnceasingPatch
{
    [HarmonyPrefix]
    private static bool Prefix(VigorPower __instance, ref Task __result)
    {
        if (!UnceasingPower.ProtectsConsumption(__instance.Owner))
        {
            return true;   // 没有不绝，正常跑原方法
        }

        //⚠️ 必须给 __result：原方法是 async Task，跳过时不塞值就是 null，调用方 await 必崩。
        __result = Task.CompletedTask;

        //⚠️ 还**必须**把"正在改的那次攻击"槽位清掉——否则加成会整体失效。
        //
        //本体这个 Data 只有**一个**槽位，而 BeforeAttack 里有 `if (commandToModify != null) return;`
        //这道闸：武装过一次就不再武装。原版**从不主动清空它**——它靠"打完这一下扣到 0 层 →
        //power 被移除 → 下次重新施加时拿到全新的 Data"来重置。
        //
        //我们跳过 AfterAttack 就等于不扣层 → 层数永远不降 → power 永远不消失 → 槽位永远停在
        //第一次攻击上。于是 ModifyDamageAdditive 里那道
        //`cardSource != commandToModify.ModelSource → return 0m` 会把**之后每一次攻击**都挡掉，
        //表现就是"身上有不绝时，活力只对第一张攻击牌生效，后面全没加成"。
        __instance.GetInternalData<VigorPower.Data>().commandToModify = null;

        return false;
    }
}
