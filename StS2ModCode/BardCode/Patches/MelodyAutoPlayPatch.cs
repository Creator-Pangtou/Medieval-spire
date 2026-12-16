using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Patches;

/// <summary>
/// 让**任何**牌带上「乐曲」后都能"抽到自动打出"——不限吟游自家的卡。
///
/// 【为什么需要这个补丁】抽到自动打出原先只写在 <see cref="Cards.BardCard.AfterCardDrawnEarly"/> 这个
/// **覆写**里（引擎的 <c>CardModel.AfterCardDrawnEarly</c> 基类实现是空的、什么都不做）。
/// 于是它只对继承 BardCard 的牌生效：**创作**把乐曲贴给一张**非吟游卡**（万花筒 / 棱彩宝石 /
/// 事件拿来的本体牌、别的模组的牌、状态牌…）时，词条正常显示、抽到手却不会自动打出——
/// 玩家报的就是这个（"只是在卡牌上添加了乐曲词条"）。
///
/// 【为什么拦基类就够、且不会重复触发】Harmony patch 的是**方法实现**：
///  · 吟游自家的牌覆写了本方法、且**不调 base** → 走的是它们自己那份，根本到不了这里；
///  · 其余所有牌（本体牌、别的模组的牌）用的都是基类那份空实现 → 被本补丁接管。
/// 所以每张牌只会被处理一次。下面那条 <c>is BardCard</c> 判断只是防御性的：
/// 万一将来 BardCard 那份改成调 base，也不会重复自动打出。
///
/// 【为什么是 prefix 而不是 postfix】抽到自动打出必须**在本次抽牌的流程里 await 完成**
/// （引擎是 <c>await model.AfterCardDrawnEarly(...)</c> 逐个监听者串行等的）；
/// postfix 跑在方法返回之后、拿不到可等待的时机，只能"发射后不管"，会与后续结算抢跑。
/// 这里直接顶掉基类实现并把我们的 Task 交回去，时序与 BardCard 那份完全一致。
///
/// ⚠️ **跳方法必须补 <c>__result</c>**：不补的话方法返回 null Task，引擎 await 它当场炸
/// ——本工程在别处踩过这个坑（见 [[sts2mod-harmony-async-prefix]]）。
///
/// ⚠️⚠️ **目标类型必须写"声明该方法的那个类"（<see cref="AbstractModel"/>），不能写继承它的
/// <c>CardModel</c>**——写成 <c>typeof(CardModel)</c> 能**编译过**（C# 认继承来的成员），
/// 但运行时会抛 <c>ArgumentException: Undefined target method for patch method …</c>。
/// 2026-09-27 用 `/e/tmp/resolve_check` 把三种写法都实跑过一遍：
/// <code>
/// typeof(CardModel), nameof(...)            → 解析失败（复现实机那条异常）
/// typeof(CardModel), nameof(...), 3 个参数类型 → 也失败（Type.GetMethod 带参数类型时不搜基类）
/// typeof(AbstractModel), nameof(...)        → 成功 ✓
/// </code>
/// 规律：**注解里的类型就是 GetMethod 的接收者，继承链不会被自动遍历**。
/// 目标方法写在哪个类上，注解就得写哪个类。
/// 更糟的是这个异常在 <c>harmony.PatchAll</c> 里抛 → **整个 PatchAll 中断、本模组所有补丁连坐失效**
/// （实机表现：游戏照常能玩，但"不绝不挡活力"等一堆机制静默失灵）。
/// 现在 MainFile 已改成逐类 try/catch 挂载，坏掉的只有这一个；判据是日志里的
/// <c>补丁类挂载失败（该机制不会生效）</c>。
/// </summary>
[HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.AfterCardDrawnEarly))]
internal static class MelodyAutoPlayPatch
{
    /// <summary>
    /// 参数用**位置绑定**（<c>__0/__1</c>）而不是按名字绑定：按名字猜错只会在运行时静默失效。
    /// 基类签名 = <c>AfterCardDrawnEarly(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)</c>。
    ///
    /// 注意 <c>__instance</c> 是 <see cref="AbstractModel"/>：钩子监听者里除卡牌外还有 power /
    /// 遗物 / 怪物 / 药水，它们也都声明在同一基类上、都会收到这条通知 → 先按类型挡掉非卡牌的。
    /// </summary>
    [HarmonyPrefix]
    private static bool Prefix(AbstractModel __instance, PlayerChoiceContext __0, CardModel __1, ref Task __result)
    {
        if (__instance is not CardModel card) return true;

        //每个钩子监听者都会收到这条通知，抽到的不是"自己"就直接放行（绝大多数调用走这条）。
        if (__1 != card) return true;

        //吟游自家的牌走 BardCard 那份覆写（不调 base → 到不了这里）；这条是防御性的。
        if (card is Cards.BardCard) return true;

        if (!MelodyHelper.HasLocalKeyword(card, BardKeywords.Melody)) return true;

        __result = MelodyHelper.AutoPlayDrawnMelody(__0, card);
        return false;
    }
}
