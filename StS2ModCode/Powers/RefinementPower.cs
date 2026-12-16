using System.Linq;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Patches;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 精益求精：拥有此 buff 时，你的熟练（Mastery）卡在打出后会多触发一次熟练效果。
/// 熟练卡通过 <see cref="MasteryHelper.GetTicks(MegaCrit.Sts2.Core.Entities.Creatures.Creature)"/> 查询本 buff 决定执行次数。
/// </summary>
public sealed class RefinementPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    /// <summary>
    /// Counter：**每打出一张「精益求精」就多一次**（2026-10-17 作者报「无法叠加」）。
    /// 层数 = 额外触发次数；`Single` 时引擎只留一层、且 `MasteryHelper.GetTicks` 只判有无 → 永远 2 次 ✗。
    /// </summary>
    public override PowerStackType StackType => PowerStackType.Counter;
}

/// <summary>熟练工具：触发次数 + 熟练牌判定。</summary>
public static class MasteryHelper
{
    /// <summary>
    /// 本次打出应执行的熟练次数 = **1（基础）+ 精益求精的层数**（默认 1；每多一张「精益求精」多一次）。
    /// ⚠️ 必须按 `Amount` 算，不能只判「有没有这个 power」——那样叠到 N 层也只有 2 次（2026-10-17 作者报）。
    /// </summary>
    public static int GetTicks(Creature owner)
    {
        return 1 + (owner.GetPower<RefinementPower>()?.Amount ?? 0);
    }

    /// <summary>
    /// 该牌是否"带有熟练"：原生熟练卡、被「练习」赋予熟练的卡，或被「多重抵御」赋予熟练的格挡牌
    /// （口径与医用手套一致——它统计熟练触发时也含后两者）。
    /// </summary>
    public static bool IsMasteryCard(CardModel card)
    {
        return card.CanonicalKeywords.Contains(PlagueDoctorKeywords.Mastery)
            || PracticeMastery.Practiced[card]
            || HasGrantedMastery(card);
    }

    /// <summary>
    /// 「多重抵御」赋予的熟练：**能获得格挡的牌**，在其主人身上有 <see cref="LayeredDefensesPower"/> 时算带熟练
    /// （2026-10-20 作者裁定：被多重抵御赋能的格挡牌也算熟练牌，内啡肽/医用手套都该认）。
    ///
    /// 这类牌本身不写关键词——它是一条"持续生效的规则"，卡面由 LayeredDefensesTextPatch 追加熟练行，
    /// 成长由 LayeredDefensesPower.AfterCardPlayed 累计。**精益求精的放大**由调用方照旧走
    /// <see cref="GetTicks"/>（医用手套的每次 4 点、成长累计都已经乘过）。
    ///
    /// ⚠️ 典范模型直接 false：对它取 Owner 会抛 CanonicalModelException（不是返回 null）。
    /// </summary>
    public static bool HasGrantedMastery(CardModel card)
    {
        if (card.IsCanonical) return false;
        if (!card.GainsBlock) return false;
        return (card.Owner?.Creature?.GetPower<LayeredDefensesPower>()?.Amount ?? 0) > 0;
    }
}