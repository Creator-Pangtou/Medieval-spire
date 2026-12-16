using System.Threading.Tasks;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 多重抵御的载体：**所有玩家**打出"可以获得格挡的牌"时，那张牌获得的格挡额外 +<see cref="PowerModel.Amount"/>，
/// 并且那张牌**获得熟练** —— **每打出一次，它获得的格挡再永久 +Amount**（本场战斗，精益求精按次数放大）。
/// （2026-10-19 作者报"只有一次性 +1、熟练成长不触发"后补上成长：初值仍 +Amount，之后每次打出再 +Amount×熟练次数。）
///
/// ## 判据只有两条
///  · `cardSource.GainsBlock` —— 引擎自带的"**这张牌能获得格挡**"标记（本体 `Melancholy` 等就是覆写它
///    来声明"我会给格挡"）。用这个标记而不是"看有没有 BlockVar"，配上了设置/变化类效果也照样认得；
///  · `cardSource != null` —— 只要**卡牌**给的格挡，怪物招式（`cardSource == null`）不算。
///
/// "**所有人的**"= **不看卡的主人是谁**：队友的防御牌一样吃这份加成（这是设计稿明写的多人向效果）。
///
/// ## 为什么挂 power 而不是挂卡
/// 加算钩子挂在**单实例 power** 上，不存在本工程那个"牌堆里 N 张同名牌 = 2^N"的乘算陷阱
/// （那个陷阱只属于挂在卡牌模型上的**乘法**钩子）。重复打出本卡会叠层 → 每次 +Amount。
///
/// ⚠️ 图标按 entry 推导：`images/powers/layered_defenses_power.png`（缺失静默回退占位图）。
/// </summary>
public sealed class LayeredDefensesPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：重复打出「多重抵御」会叠层（每次多 +1）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 这张牌已经通过「熟练」累计涨了多少格挡（本场战斗）。
    /// 用 <see cref="SavedSpireField{TKey,TVal}"/>（同「练习」的 Practiced）：战斗中途存档读档不丢；
    /// 战斗实例每场都是新的 clone → 自然只在本场有效。int 是 BaseLib 明确支持的原生存档类型。
    /// </summary>
    public static readonly SavedSpireField<CardModel, int> MasteryGrowth =
        new((CardModel _) => 0, "LayeredDefensesGrowth");

    /// <summary>
    /// 某张牌当前能多吃几点格挡 —— **看的是那张牌主人的那份 power**。
    /// （本卡会给**每个玩家**各挂一份，而钩子只认自己主人的牌，所以"每人看到自己那份"才是对的口径。
    /// 描述追加行用它；写法与本体 `OneForAllPower` 的 owner 判据一致。）
    ///
    /// ⚠️ **典范模型（canonical）一律返回 0**：图鉴/卡牌奖励这类界面渲染的是不可变的那一份模型，
    /// 对它取 `Owner` 不是"拿到 null"而是**抛 `CanonicalModelException`**（本体 `AbstractModel.AssertMutable`），
    /// 而描述补齐的补丁跑在 `NCardGrid` 的建格循环里 → 异常把那一格卡面的描述整段打断，
    /// 卡上只剩本体兜底占位符「If you can read this, there is a bug.」（2026-10-14 图鉴实机踩到）。
    /// 典范模型本来也吃不到这份加成（它是"每场战斗里挂在玩家身上"的东西）。
    /// </summary>
    public static int AmountFor(CardModel card)
    {
        if (card.IsCanonical) return 0;
        return card.Owner?.Creature?.GetPower<LayeredDefensesPower>()?.Amount ?? 0;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (Amount <= 0) return 0m;

        //只认**卡牌**给的格挡，且那张牌得是"能获得格挡"的牌。
        if (cardSource is null || !cardSource.GainsBlock) return 0m;

        //⚠️ 只加**自己主人的**牌：本卡会给每个玩家各挂一份（见卡的 OnPlay），
        //   不加这道判据的话，队友格挡时场上每份 power 都会各加一次 → +N×人数。
        //   （判据与本体「一心化万」OneForAllPower 一字不差。）
        if (cardSource.Owner?.Creature != Owner) return 0m;

        //基础加成 + 该牌自己的熟练成长（每次打出累加，见 AfterCardPlayed）。
        return Amount + MasteryGrowth[cardSource];
    }

    /// <summary>
    /// **熟练成长**：拥有者每打出一张"能获得格挡的牌"，那张牌获得的格挡**永久 +Amount**
    /// （精益求精在场时 × 熟练触发次数）。
    ///
    /// 钩子放在 `AfterCardPlayed` ⇒ **本次打出用的是成长前的数值**，下一次打出才吃新值 ——
    /// 与本体熟练卡 OnPlay 里"先结算、后成长"的口径一致（「制造疾病」「长此以往」都是先打伤害再 +）。
    /// 判据与 <see cref="ModifyBlockAdditive"/> 完全一致（卡给的格挡、且牌是这位 power 主人的）。
    ///
    /// 显示侧不用做任何事：卡面的格挡数字走 `BlockVar` 预览 → 同样经过 `ModifyBlockAdditive`，
    /// 所以打完一次、牌回到手里时显示的就是新数值（= 基础 + Amount + 累计成长）。
    /// </summary>
    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0) return Task.CompletedTask;
        if (cardPlay?.Card is not { } card) return Task.CompletedTask;
        if (!card.GainsBlock) return Task.CompletedTask;
        if (card.Owner?.Creature != Owner) return Task.CompletedTask;

        int ticks = MasteryHelper.GetTicks(Owner);
        if (ticks > 0) MasteryGrowth[card] += Amount * ticks;
        return Task.CompletedTask;
    }
}

/// <summary>
/// 复制品继承「多重抵御」的熟练累计成长：音乐盒等用 <see cref="CardModel.CreateClone"/>
/// 复制打出的牌时，引擎只复制本地关键词，不会复制 <see cref="LayeredDefensesPower.MasteryGrowth"/>
/// 这个 SpireField。不补的话，复制品的格挡会从 0 成长重新开始。
/// <c>CreateDupe</c> 内部也走 <c>CreateClone</c>，因此一并覆盖。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.CreateClone))]
internal static class LayeredDefensesClonePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, CardModel __result)
    {
        if (object.ReferenceEquals(__instance, __result)) return;
        if (__result.IsCanonical) return;

        int growth = LayeredDefensesPower.MasteryGrowth[__instance];
        if (growth == 0) return;

        LayeredDefensesPower.MasteryGrowth[__result] = growth;
    }
}
