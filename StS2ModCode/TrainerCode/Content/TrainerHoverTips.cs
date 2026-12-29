using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using TrainerMod.Localization;

namespace TrainerMod.Content;

/// <summary>
/// 卡面上**不是关键词**但需要 hover 说明的机制。
///
/// 「指令」是 <c>CardKeyword</c>：带它的牌由 `CardModel.HoverTips` 自动挂提示，
/// **只是在文字里提到它**的牌（观察局势、雷厉风行）必须自己加
/// `HoverTipFactory.FromKeyword(TrainerKeywords.Command)`。
/// </summary>
public static class TrainerHoverTips
{
    public static IHoverTip Position(int rank, bool enhanced = false) => new HoverTip(
        new LocString("cards", TrainerStrings.Prefix + $"TEAM.rank{rank}.title"),
        new LocString("cards", TrainerStrings.Prefix + $"TEAM.rank{rank}{(enhanced ? ".enhanced" : "")}.description"), null);
    public static IHoverTip Instinct => InstinctFor(Powers.BeastCommandPower.DefaultThreshold);
    public static IHoverTip InstinctFor(int cost)
    {
        var description = new LocString("cards", TrainerStrings.Prefix + "INSTINCT.description");
        description.Add("InstinctCost", cost);
        return new HoverTip(
            new LocString("cards", TrainerStrings.Prefix + "INSTINCT.title"),
            description, null);
    }
    public static IHoverTip Command => HoverTipFactory.FromKeyword(TrainerMod.Keywords.TrainerKeywords.Command);
    public static IHoverTip Anyone => new HoverTip(
        new LocString("cards", TrainerStrings.Prefix + "ANYONE.title"),
        new LocString("cards", TrainerStrings.Prefix + "ANYONE.description"), null);
    public static IHoverTip Beasts => new HoverTip(
        new LocString("cards", TrainerStrings.Prefix + "BEASTS.title"),
        new LocString("cards", TrainerStrings.Prefix + "BEASTS.description"), null);

    internal static IHoverTip Ancient(string id) => new HoverTip(
        new LocString("monsters", TrainerStrings.Prefix + id + "_MODEL.name"),
        new LocString("cards", TrainerStrings.Prefix + id + "_ANCIENT.description"), null);

    private static IHoverTip? _wolf;
    private static IHoverTip? _hawk;
    private static IHoverTip? _bear;

    /// <summary>狼的 hover：与身上那个状态 power 用同一段设计稿描述。</summary>
    public static IHoverTip Wolf => _wolf ??= Beast(TrainerStrings.Prefix + "WOLF_COMMAND_POWER");

    /// <summary>鹰的 hover。</summary>
    public static IHoverTip Hawk => _hawk ??= Beast(TrainerStrings.Prefix + "HAWK_COMMAND_POWER");

    /// <summary>熊的 hover。</summary>
    public static IHoverTip Bear => _bear ??= Beast(TrainerStrings.Prefix + "BEAR_COMMAND_POWER");

    /// <summary>野兽 hover = 它身上那个 power 的标题与描述（powers 表）。</summary>
    private static IHoverTip Beast(string key) => new HoverTip(
        new LocString("powers", key + ".title"),
        new LocString("powers", key + ".description"),
        null);
}
