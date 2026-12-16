using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes; // CustomID：entry 逐字取 CustomID 原文，不加模组前缀
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer; // ThrowingPlayerChoiceContext
using MegaCrit.Sts2.Core.Localization;            // LocString
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;           // RegenPower

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 治愈草——M1 唯一香料，开局默认装进神秘香囊槽 1。
/// 按香囊档位给再生层数：神秘档 3 层 / 奇异档 5 层。数值唯一来源 = RegenByGrade + TryGetRegen，
/// 触发与描述行文都从它取值，禁止任何地方另写一份数值。
/// </summary>
[CustomID("healing_herb")] // entry 固定为 "healing_herb"，与 spices.json 键同源
public sealed class HealingHerbSpice : SpiceModel
{
    /// <summary>spices 表键（与 CustomID 原文一致，保持稳定；改名需同步 loc）。</summary>
    public const string TitleKey = "healing_herb.title";
    public const string EffectKey = "healing_herb.effect";

    public override string TitleLocKey => TitleKey;

    /// <summary>档位 → 战斗开始给予的再生层数。唯一数值定义处。</summary>
    private static readonly IReadOnlyDictionary<SachetGrade, decimal> RegenByGrade =
        new Dictionary<SachetGrade, decimal>
        {
            [SachetGrade.Mysterious] = 3m, // 神秘香囊
            [SachetGrade.Strange] = 5m,    // 奇异香囊（欧洛巴斯升级版）
        };

    /// <summary>数值查询唯一入口：触发与行文都走这里。</summary>
    private static bool TryGetRegen(SachetGrade grade, out decimal amount)
    {
        if (RegenByGrade.TryGetValue(grade, out decimal value))
        {
            amount = value;
            return true;
        }
        amount = 0m;
        return false;
    }

    public override bool AppliesToGrade(SachetGrade grade) => TryGetRegen(grade, out _);

    /// <summary>形态一（M3 统一入口）：开战即时 = 治愈草按档位给再生。</summary>
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        TryGetRegen(grade, out decimal amount)
            ? new InstantPowerEffect(SpiceEffectTarget.Self, ModelDb.GetId<RegenPower>(), amount)
            : null;

    /// <summary>
    /// 行文：效果句文本（如 "战斗开始时获得 3 层*再生*。"）。{amount} 占位在模板里，
    /// 数值经 LocString.Add 注入（数值 = TryGetRegen，与触发同源）。
    /// </summary>
    public override string GetEffectText(SachetGrade grade)
    {
        if (!TryGetRegen(grade, out decimal amount))
            return "";

        LocString text = new("spices", EffectKey);
        if (!text.Exists())
            return "";
        text.Add("amount", amount);
        return text.GetFormattedText();
    }

    /// <summary>触发：施加方式沿用旧香囊实现（来源=目标=玩家本体，无额外 source）。</summary>
    public override async Task ApplyCombatStart(Player player, SachetGrade grade)
    {
        if (!TryGetRegen(grade, out decimal amount))
            return;

        await PowerCmd.Apply<RegenPower>(
            new ThrowingPlayerChoiceContext(), player.Creature, amount, player.Creature, null);
    }
}
