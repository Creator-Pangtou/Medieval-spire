using System.Reflection;
using BaseLib.Config.UI;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace StS2Mod.ThiefCode.Config;

/// <summary>
/// 中古尖塔四个角色的开关键。
///
/// 玩家在 Mod Configuration 里取消勾选某个角色后，**重启游戏**时
/// <see cref="CharacterContentFilter"/> 会在 `ModelDb.Init` 之前把该角色的 AbstractModel
/// 类型从 `ModelDb.AllAbstractModelSubtypes` 里过滤掉：角色本体、卡池、卡牌、遗物、药水、
/// 香料（瘟疫医生）都不再实例化/注册，选人、随机角色、图鉴、卡牌奖励里都不会出现。
///
/// 两个刻意的例外：
///  · 盗贼的 <c>FinessePower</c>/<c>WeakpointPower</c> 保留——瘟疫医生的随机药水/听诊器池
///    会引用它们；它们不会作为可选角色内容出现，只会在别的角色的随机效果里被施加。
///  · 被关闭角色的 **patch 类**仍会挂载（不能安全热卸载），但相关 ModelDb 查找已加守卫。
///
/// ⚠️ 改动必须**重启**才彻底生效（ModelDb 只在启动时建一次）。
/// ⚠️ **多人**：过滤会改变 `ModelIdSerializationCache.Hash`，游戏在 `InitialGameInfoMessage`
/// 里比对两端 hash，不一致直接以 `VersionMismatch` 拒绝加入。所以所有玩家的角色开关必须
/// 与主机完全一致——这正好把"开关不同步"挡在开局之前。
/// ⚠️ 已有存档若引用了被关闭的角色，可能因模型不存在而无法读取；需要时重新勾选并重启。
/// </summary>
internal static class CharacterToggles
{
    public const string PlagueDoctorEntry = "STS2MOD-PLAGUE_DOCTOR";
    public const string BardEntry = "STS2MOD-BARD";
    public const string ThiefEntry = "STS2MOD-THIEF";
    public const string PaladinEntry = "STS2MOD-PALADIN";
    public const string TrainerEntry = "TRAINERMOD-TRAINER";
    public const string ScholarEntry = "STS2MOD-SCHOLAR";

    public static bool AnyDisabled =>
        !ThiefConfig.EnablePlagueDoctor || !ThiefConfig.EnableBard
        || !ThiefConfig.EnableThief || !ThiefConfig.EnablePaladin
        || !ThiefConfig.EnableScholar || !ThiefConfig.EnableTrainer;

    public static bool IsEnabled(string entry) => entry switch
    {
        PlagueDoctorEntry => ThiefConfig.EnablePlagueDoctor,
        BardEntry => ThiefConfig.EnableBard,
        ThiefEntry => ThiefConfig.EnableThief,
        PaladinEntry => ThiefConfig.EnablePaladin,
        TrainerEntry => ThiefConfig.EnableTrainer,
        ScholarEntry => ThiefConfig.EnableScholar,
        _ => true,
    };
}

internal partial class ThiefConfig
{
    // ── 六个角色开关（默认 true：老玩家行为完全不变）────────────────────────────
    public static bool EnablePlagueDoctor { get; set; } = true;
    public static bool EnableBard { get; set; } = true;
    public static bool EnableThief { get; set; } = true;
    public static bool EnablePaladin { get; set; } = true;
    public static bool EnableTrainer { get; set; } = true;
    public static bool EnableScholar { get; set; } = true;

    private static readonly (string Entry, string PropertyName)[] CharacterRows =
    [
        (CharacterToggles.PlagueDoctorEntry, nameof(EnablePlagueDoctor)),
        (CharacterToggles.BardEntry, nameof(EnableBard)),
        (CharacterToggles.ThiefEntry, nameof(EnableThief)),
        (CharacterToggles.PaladinEntry, nameof(EnablePaladin)),
        (CharacterToggles.ScholarEntry, nameof(EnableScholar)),
        (CharacterToggles.TrainerEntry, nameof(EnableTrainer)),
    ];

    /// <summary>
    /// 在配置页顶部生成「角色开关」区。行是动态生成的（六个固定行；BaseLib 的自动 UI
    /// 只认静态属性，但我们的 <see cref="SetupConfigUI"/> 已经整体接管，所以这里手动建行）。
    /// </summary>
    private void SetupCharacterToggleUI(Control optionContainer)
    {
        optionContainer.AddChild(CreateSectionHeader("Characters"));
        optionContainer.AddChild(CreateRawLabelControl(GetLabelText("CharactersHint"), 20));
        //多人硬约束单独一行，避免长提示里被忽略。
        optionContainer.AddChild(CreateRawLabelControl(GetLabelText("CharactersMpHint"), 20));

        foreach ((string entry, string propertyName) in CharacterRows)
        {
            PropertyInfo? property = typeof(ThiefConfig).GetProperty(
                propertyName, BindingFlags.Public | BindingFlags.Static);
            if (property == null) continue;

            //角色被关闭后模型不在 ModelDb 里，不能用 ModelDb.AllCharacters 取标题；
            //characters 本地化表始终随 pck 加载，直接用 entry 查标题。
            string labelText = LocString.GetIfExists("characters", entry + ".title")?.GetFormattedText() ?? entry;

            Control label = CreateRawLabelControl(labelText, 20);
            Control tickbox = CreateRawTickboxControl(property);
            NConfigOptionRow row = new(ModPrefix, propertyName, label, tickbox);
            row.AddCustomHoverTip(null, ModPrefix + "CHARACTERS.hover.desc");
            optionContainer.AddChild(row);
        }
    }
}
