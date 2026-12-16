using System.Reflection;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 练习（Practice）的"熟练"标记与描述追加。
/// 被"练习"影响的卡牌，其描述后自动追加一段金色文本：熟练：本牌费用 -1。
///
/// 机制：
/// - SpireField 给 CardModel 附加模组自定义标记（练习打出时设置）
/// - postfix 私有方法 CardModel.GetDescriptionForPile（所有描述渲染的统一出口），
///   被标记的卡在描述末尾追加本地化文本（STS2MOD-PRACTICE.masteryText，中英各一份）
/// </summary>
public static class PracticeMastery
{
    /// <summary>
    /// 被「练习」赋予熟练的卡标记（本场战斗内有效；战斗实例为 mutable clone，标记不跨场）。
    /// 用 SavedSpireField：普通 SpireField 不进存档 → 战斗中存档读档后「熟练：费用 -1」会丢。
    /// </summary>
    public static readonly SavedSpireField<CardModel, bool> Practiced = new((CardModel _) => false, "Practiced");
}

[HarmonyPatch]
internal static class PracticeMasteryTextPatch
{
    //GetDescriptionForPile 的第二个参数 DescriptionPreviewType 是 CardModel 的 private 嵌套枚举，
    //无法在特性里直接引用类型，改为 TargetMethods 动态解析。
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CardModel), "GetDescriptionForPile",
            new[] { typeof(PileType), AccessTools.Inner(typeof(CardModel), "DescriptionPreviewType"), typeof(Creature) });
    }

    [HarmonyPostfix]
    private static void AppendMasteryText(CardModel __instance, ref string __result)
    {
        if (string.IsNullOrEmpty(__result)) return;
        if (!PracticeMastery.Practiced[__instance]) return;

        LocString text = new("cards", "STS2MOD-PRACTICE.masteryText");
        if (!text.Exists()) return;

        //⚠️ 这一段是在 GetDescriptionForPile **格式化完之后**才拼上去的，所以文本里的占位符
        //不会有人再展开——必须在这里自己把引擎给卡牌描述注册的变量补上。
        //具体是能量图标：BaseLib SimpleLoc 在 LoadTable 时会把 `[E]` 转成
        //`{energyPrefix:energyIcons(1)}`（`[EE]/[EEE]` 同理，数字是长度），
        //而 `energyPrefix` 是引擎在 CardModel.GetDescriptionForPile 里加的：
        //    description.Add("energyPrefix", EnergyIconHelper.GetPrefix(this))
        //少了这一步，卡面上会直接显示字面的 `{energyPrefix:energyIcons(1)}`（玩家报过）。
        text.Add("energyPrefix", EnergyIconHelper.GetPrefix(__instance));

        __result += "\n" + text.GetFormattedText();
    }
}

/// <summary>
/// 练习的"熟练：本牌费用 -1"实际执行：被标记的卡**打出后**触发熟练（每次打出费用 -1 × 精通次数，
/// 本场永久叠加）。练习本身不再立刻减费。
/// </summary>
[HarmonyPatch(typeof(Hook), "AfterCardPlayed")]
internal static class PracticeMasteryCostPatch
{
    [HarmonyPostfix]
    private static void ReduceCostOnPlay(CardPlay cardPlay)
    {
        try
        {
            if (cardPlay?.Card is not { } card) return;
            if (!PracticeMastery.Practiced[card]) return;
            if (card.Owner?.Creature is not { } ownerCreature) return;

            //熟练：每次打出费用 -1（精益求精则 -2），本场永久叠加（减到 0 为止）。
            card.EnergyCost.AddThisCombat(-MasteryHelper.GetTicks(ownerCreature));
        }
        catch (System.Exception e)
        {
            //熟练减费不允许异常泄漏（会炸掉打出流程）。
            Godot.GD.PushError($"[StS2Mod] PracticeMasteryCostPatch 异常: {e}");
        }
    }
}

/// <summary>
/// 复制品继承「练习」的熟练标记：音乐盒等效果用 <see cref="CardModel.CreateClone"/> 复制打出的牌，
/// 克隆会复制本地关键词与牌面数据，但**不会复制 <see cref="PracticeMastery.Practiced"/> 这个 SpireField**。
/// 不补的话，复制品不会显示「熟练：本牌费用 -1」，打出时也不会触发减费。
/// <c>CreateDupe</c> 内部也调用 <c>CreateClone</c>，因此一并覆盖。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.CreateClone))]
internal static class PracticeMasteryClonePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, CardModel __result)
    {
        if (object.ReferenceEquals(__instance, __result)) return;
        if (__result.IsCanonical) return;
        if (!PracticeMastery.Practiced[__instance]) return;

        PracticeMastery.Practiced[__result] = true;
    }
}
