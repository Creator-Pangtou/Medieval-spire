using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 用**自定义音频文件**给本模组的角色配音效（选人 / 黑场 / 攻击 / 施法 / 死亡）。
///
/// 【为什么需要这个补丁】本体这几条音效都是 **FMOD 事件路径**：
/// <c>CharacterModel.CharacterSelectSfx</c> / <c>CharacterTransitionSfx</c> / <c>AttackSfx</c> / <c>CastSfx</c> / <c>DeathSfx</c>
/// 会拼成 <c>event:/sfx/characters/&lt;id小写&gt;/&lt;id小写&gt;_select|_transition|_attack|_cast|_die</c>，
/// 再由 <c>SfxCmd.Play</c> → <c>NAudioManager.PlayOneShot</c> 交给 FMOD。
/// 而游戏的事件全部编译在 <c>banks/desktop/*.bank</c> 里，**mod 加不了新事件** →
/// 我们角色的这些路径不存在（表现为静音）。
///
/// 【改走 Godot 自己的音频通道】本体自己也在用这条通道（pck 里有 52 个 <c>.mp3str</c>），
/// 所以一定响：<c>AudioStreamPlayer</c> + pck 里的 <c>.wav</c>/<c>.ogg</c>
/// （Godot 原生导入，导出时自动进包）。
///
/// 【为什么挂在 <c>NAudioManager.PlayOneShot</c> 而不是 <c>SfxCmd.Play</c>】
/// 最初挂的是 <c>SfxCmd.Play</c>，日志显示补丁确实挂上了（<c>patched: SfxCmd.Play</c>）却**完全不生效**：
/// 调用照旧走到 FMOD（`FMOD event was not found … path=…/sts2mod-plague_doctor/…_select`）。
/// 原因是 Harmony 的 **skipping prefix 会静默跳过同方法上后续所有 prefix**（本工程踩过的老坑，
/// 见动画触发那次的记录）：别的模组（日志里那条 RitsuLib 的 [Audio] 包装）在 <c>SfxCmd.Play</c>
/// 上先返回了 false 并自己转调音频层，于是我们的 prefix 永远轮不到。
///
/// 对策 = **挂到下游漏斗**：<c>SfxCmd.Play</c> 最终都是走
/// <c>NAudioManager.PlayOneShot(path, parameters, volume)</c>（三参重载是真正的入口，
/// 两参重载只是转调它），所以拦在这里既绕开了上游的 skipping，又能连"别人自己转调"的情况一起覆盖。
/// 另外加了 <see cref="Priority.First"/>：万一这一层也被 skipping prefix 盯上，我们也排在最前。
///
/// 【文件约定】放上去即生效，缺文件则该条静默回落到原路径：
/// <code>
/// res://StS2Mod/sounds/&lt;角色&gt;_&lt;音效&gt;.wav   或   .ogg
///   角色 = plague_doctor | bard | thief | scholar | paladin
///   音效 = select | transition | attack | cast | die
/// </code>
/// 例：<c>sounds/plague_doctor_select.wav</c>（瘟疫医生选人音效，由 arts/瘟疫医生.wav
/// 的 0.45~1.00 秒裁出——起音前留 0.2 秒空挡，见 arts/trim_select_sfx.py）。
/// 扩展名先试 <c>.wav</c> 再试 <c>.ogg</c>，两种都行。播放走 <c>SFX</c> 总线（跟随玩家音效音量）。
/// </summary>
[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.PlayOneShot),
    new[] { typeof(string), typeof(Dictionary<string, float>), typeof(float) })]
[HarmonyPriority(Priority.First)]
internal static class CharacterSfxPatch
{
    /// <summary>角色 id 的小写形式（= <c>Id.Entry.ToLowerInvariant()</c>）→ 我们音频文件名里的角色段。</summary>
    private static readonly Dictionary<string, string> _characters = new()
    {
        ["sts2mod-plague_doctor"] = "plague_doctor",
        ["sts2mod-bard"] = "bard",
        ["sts2mod-paladin"] = "paladin",
        //盗贼：2026-10-12 并入主模组时**漏了这一格**——盗贼自己的那份补丁在
        //ThiefMod/ThiefModCode/Patches/（不在被搬运的 ThiefCode/ 里），合并清单没覆盖到，
        //表现为选人界面**静音**（wav 已在 pck 里，但没人把 sts2mod-thief 映射到它）。
        ["sts2mod-thief"] = "thief",
        //学者：2026-11-30 并入主模组。学者自己的那份补丁（ScholarMod 树）随合并删除，
        //映射必须补在这里——与盗贼当年漏格导致选人静音是同一个坑。
        ["sts2mod-scholar"] = "scholar",
    };

    /// <summary>事件后缀（<c>&lt;id&gt;_xxx</c> 的 xxx）→ 音频文件名里的音效段。</summary>
    private static readonly HashSet<string> _suffixes = ["select", "transition", "attack", "cast", "die"];

    /// <summary>缺文件只记一次日志，免得每次调用都刷屏。</summary>
    private static readonly HashSet<string> _warned = [];

    [HarmonyPrefix]
    private static bool Prefix(string path)
    {
        if (!TryResolve(path, out string file)) return true;   // 不是我们的音效 → 原样放行

        if (ResourceLoader.Load<AudioStream>(file) is not { } stream)
        {
            if (_warned.Add(file))
            {
                MainFile.Logger.Info($"[{MainFile.ModId}] 音效文件缺失，该条保持静音: {file}");
            }

            return true;   //没文件就别拦：原路径是个不存在的 FMOD 事件，本来就静音
        }

        if (Engine.GetMainLoop() is not SceneTree tree) return true;

        //一次性播放：挂到场景根，播完自毁（不常驻任何节点）。
        var player = new AudioStreamPlayer { Stream = stream, Bus = "SFX" };
        tree.Root.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();

        return false;   //已用我们的音频播过 → 跳过原 FMOD 调用
    }

    /// <summary>本模组音效路径的固定前缀（其后是 <c>&lt;id&gt;/&lt;id&gt;_&lt;后缀&gt;</c>）。</summary>
    private const string _prefix = "event:/sfx/characters/";

    /// <summary>
    /// 把 <c>event:/sfx/characters/&lt;id&gt;/&lt;id&gt;_&lt;后缀&gt;</c> 映射到我们的 <c>res://</c> 音频路径。
    ///
    /// ⚠️ 解析方式：**先剥掉固定前缀、再按 '/' 切**（剩下正好 [id, 尾部] 两段）。
    /// 不要改用"整串 Split 后按下标取"——那样要数清 <c>event:</c> 与 <c>sfx/characters</c> 占几段，
    /// 极易 off-by-one（初版就是这么写的：整串切成 5 段却判 <c>&lt; 6</c> 直接放行，
    /// 表现为"补丁挂上了但完全没拦到"）。
    /// </summary>
    private static bool TryResolve(string sfx, out string path)
    {
        path = "";
        if (string.IsNullOrEmpty(sfx) || !sfx.StartsWith(_prefix, System.StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = sfx[_prefix.Length..].Split('/');   // [id, "<id>_<后缀>"]
        if (parts.Length < 2) return false;

        if (!_characters.TryGetValue(parts[0], out string? who)) return false;

        string tail = parts[1];
        int cut = tail.LastIndexOf('_');   //角色 id 自己带下划线，所以取**最后**一个
        if (cut < 0 || !_suffixes.Contains(tail[(cut + 1)..])) return false;

        string what = tail[(cut + 1)..];
        foreach (string ext in (string[])["wav", "ogg"])
        {
            string candidate = $"{MainFile.ResPath}/sounds/{who}_{what}.{ext}";
            if (ResourceLoader.Exists(candidate))
            {
                path = candidate;
                return true;
            }
        }

        path = $"{MainFile.ResPath}/sounds/{who}_{what}.wav";   //都不存在：返回约定路径，供日志提示
        return true;
    }
}
