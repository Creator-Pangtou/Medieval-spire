using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics; // RelicModel
using MegaCrit.Sts2.Core.Localization;   // LocString
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香囊描述动态行变量：模板里的 {SpiceLines} 渲染为"每槽一行：香料名：效果"。
/// 渲染点 = ToString()（每次 GetFormattedText 都重新调用，天然支持实例状态与语言切换）。
///
/// 防御：_owner 由 DynamicVarSet.InitializeWithOwner 注入（RelicModel.DynamicVars 惰性构建时）。
/// canonical/图鉴/无主实例一律返回空串（先查 IsMutable 再碰 Owner，避免 canonical 抛异常），
/// 描述退化为 "#你可以在休息处调香。"。整体 try/catch：描述渲染绝不允许抛异常炸 UI。
/// </summary>
public sealed class SpiceLinesVar : DynamicVar
{
    /// <summary>行拼接模板键（spices 表，中英各自标点，如 "{title}：{effect}"）。</summary>
    private const string LineFormatKey = "line_format";

    /// <summary>复制型药材的附注模板键（中英括号不同，如 "（{line}）"）。</summary>
    private const string CopyNoteFormatKey = "copy_note_format";

    /// <summary>变化型药材的剩余场数附注模板键（如 "（还剩{n}场战斗）"）。</summary>
    private const string TransformNoteFormatKey = "transform_remaining_format";

    public SpiceLinesVar()
        : base("SpiceLines", 0m) // 数值无意义；Name 必须与描述模板占位 {SpiceLines} 一致
    {
    }

    public override string ToString()
    {
        try
        {
            // 1) 必须挂在玩家背包里的可变香囊实例上才有意义（canonical/预览 → 空）
            if (_owner is not ISachetModel sachet)
                return "";
            if (_owner is not RelicModel relic || !relic.IsMutable || relic.Owner is not Player player)
                return "";

            // 2) 按本型号槽数逐格取已装香料
            SpiceLoadout loadout = SpiceLoadout.Get(player);
            List<string> lines = new();
            for (int slot = 0; slot < sachet.SlotCount && slot < loadout.Equipped.Count; slot++)
            {
                ModelId? id = loadout.Equipped[slot];
                if (id == null)
                    continue;

                // 失效/未知 id（旧存档脏数据）防御性跳过
                if (ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice)
                    continue;
                if (!spice.AppliesToGrade(sachet.Grade))
                    continue;

                string effect = spice.GetEffectText(sachet.Grade);
                if (string.IsNullOrEmpty(effect))
                    continue;

                //复制型（千足虫浆液）：在其效果后附注右侧相邻药材的"标题：效果"。
                if (spice.CopiesRightSlot(sachet.Grade))
                    effect += BuildCopyNote(loadout, slot, sachet);

                //变化型（闪光果）：附注距离变化还剩几场战斗。
                if (spice.GetTransformAfterCombat(sachet.Grade) is { } transform)
                    effect += BuildTransformNote(player, id, transform);

                if (BuildLine(spice.TitleLocKey, effect) is { Length: > 0 } line)
                    lines.Add(line);
            }
            return string.Join("\n", lines);
        }
        catch (Exception e)
        {
            // 描述渲染绝不允许抛异常（会炸界面）：当无香料行处理并记录。
            Godot.GD.PushError($"[StS2Mod] SpiceLinesVar 渲染异常: {e}");
            return "";
        }
    }

    /// <summary>组装 "标题：效果"（冒号标点按语言取自 line_format 模板；两段均已完成本地化）。</summary>
    private static string? BuildLine(string titleKey, string effect)
    {
        LocString title = new("spices", titleKey);
        LocString format = new("spices", LineFormatKey);
        if (!title.Exists() || !format.Exists())
            return null;

        // 值以纯文本注入：标题/效果已是格式化结果，不会再参与二次格式化。
        // 子模板（spices 表内）不得包含 {SpiceLines}，避免嵌套动态变量。
        format.Add("title", title.GetFormattedText());
        format.Add("effect", effect);
        return format.GetFormattedText();
    }

    /// <summary>
    /// 复制型药材的附注：取右侧相邻一格实际药材的「标题：效果」，
    /// 按 copy_note_format 套上语言对应的括号；右侧为空/不适用/也是复制型时返回空串。
    /// </summary>
    private static string BuildCopyNote(SpiceLoadout loadout, int slot, ISachetModel sachet)
    {
        int rightSlot = slot + 1;
        if (rightSlot >= sachet.SlotCount || rightSlot >= loadout.Equipped.Count)
            return "";
        if (loadout.Equipped[rightSlot] is not { } rightId)
            return "";
        if (ModelDb.GetByIdOrNull<SpiceModel>(rightId) is not { } rightSpice)
            return "";
        if (!rightSpice.AppliesToGrade(sachet.Grade) || rightSpice.CopiesRightSlot(sachet.Grade))
            return "";

        string rightEffect = rightSpice.GetEffectText(sachet.Grade);
        if (string.IsNullOrWhiteSpace(rightEffect))
            return "";
        if (BuildLine(rightSpice.TitleLocKey, rightEffect) is not { Length: > 0 } line)
            return "";

        LocString format = new("spices", CopyNoteFormatKey);
        if (!format.Exists())
            return "";
        format.Add("line", line);
        return format.GetFormattedText();
    }

    /// <summary>变化型药材的剩余场数附注（读玩家级 Counters，不广播、只用于描述）。</summary>
    private static string BuildTransformNote(Player player, ModelId id, TransformAfterCombatEffect transform)
    {
        int remaining = Math.Max(0, transform.Combats - SpiceLoadout.GetCounter(player, id));
        LocString format = new("spices", TransformNoteFormatKey);
        if (!format.Exists())
            return "";
        format.Add("n", remaining);
        return format.GetFormattedText();
    }
}
