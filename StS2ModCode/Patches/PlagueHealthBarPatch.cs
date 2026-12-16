using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 给「疫病」画一条血条覆盖层（青色），样式与本体中毒（绿）/ 灾厄（紫）一致。
///
/// ## 本体怎么画（0.107 / 0.111 两版 sts2.dll 的私有成员名已逐条核对，完全一致）
/// `NHealthBar.RefreshForeground()` 在血量条上叠了三块 `NinePatchRect`（同一个白色贴图
/// `health_bar_fill.png`，颜色全由 `self_modulate` 给）：
///  · `HpForeground`（红；有格挡时蓝）＝ [0, 当前HP]；
///  · `PoisonForeground`（绿）＝ 贴住当前HP的**右端** [当前HP-下回合中毒, 当前HP]，
///    红条被它向左挤掉相应长度；
///  · `DoomForeground`（紫）＝ 永远从**最左端**起铺，长度 = 灾厄层数 / 最大生命，
///    直接盖在红条上面（与当前HP无关）。
/// 三者都是 `HpBarContainer/HpForegroundContainer/Mask` 的子节点，靠 `offset_left/
/// offset_right` 定位；`RefreshForeground` 每次刷新都从头重算，我们只能在它之后补写。
/// 本体同时有毒/灾厄时：普通情况 = 紫(左) + 红(中) + 绿(右)；灾厄进入斩杀线 = 红隐藏、
/// 紫铺到中毒前的分界线；中毒致死 = 只显示铺满的绿条。
///
/// ## 我们做什么
/// 在 `RefreshForeground` 之后补一步（postfix）：
///  1. 克隆一个 `PoisonForeground`（形状、patch margin、裁剪设置全都一样），改名
///     `PlagueForeground`、染成青色，插在 `DoomForeground` **之前**（灾厄永远最上层）。
///     **红条与绿条的位置、可见性、子节点顺序全部保持本体原样**，一个都不动。
///  2. **位置：与灾厄邻接，默认夹在紫色和红色之间**（作者口径）—— 青条左缘接紫条右缘
///     （没有灾厄时就从血条最左端起），向右铺「有效疫病伤害」那么长，**盖在红条上面**
///     （和紫条盖红条是同一种做法，不收缩红条）。节点按需创建，没有疫病的生物不产生额外 UI。
///  3. **扣掉格挡**：疫病伤害是 `ValueProp.Unpowered`（**可被格挡抵消**），而中毒是
///     `Unblockable` —— 青条只画「实际会掉的血」＝ max(0, 疫病层数 - 当前格挡)；
///     格挡完全挡住时不显示。
///  4. 本体特殊分支里不存在"紫与红之间"的空间（中毒致死：只显示绿条；灾厄进入斩杀线：
///     紫条已经铺满红条整段）时，青条不画。
///
/// ⓘ 刷新入口是 `RefreshValues()`（顺序 BlockUi → Foreground → Middleground → Text），
///   疫病层数、格挡、战斗状态任何变化都会触发重算。
/// ⓘ 只是本地显示层：不修改任何战斗状态、不消耗随机数，多人下每个客户端都按已同步的
///   HP/格挡/层数各自渲染出同样的条。
/// </summary>
[HarmonyPatch(typeof(NHealthBar), nameof(NHealthBar.RefreshForeground))]
internal static class PlagueHealthBarPatch
{
    private const string _nodeName = "PlagueForeground";

    /// <summary>青色：比中毒的绿更偏蓝、比灾厄的紫更亮，三色在深色血条上不打架。</summary>
    private static readonly Color _plagueColor = new(0.24f, 0.83f, 0.80f);

    /// <summary>刷新是每帧级别的调用 —— 异常只报一次，避免日志刷屏。</summary>
    private static bool _loggedError;

    [HarmonyPostfix]
    private static void Postfix(NHealthBar __instance)
    {
        //UI 补丁绝不能把战斗流程带崩：异常只打日志，血条退回本体原样。
        try
        {
            Update(__instance);
        }
        catch (Exception e)
        {
            if (!_loggedError)
            {
                _loggedError = true;
                GD.PushError($"[StS2Mod] 疫病血条刷新异常（后续同类异常不再重复打印）: {e}");
            }
        }
    }

    private static void Update(NHealthBar bar)
    {
        Creature? creature = bar._creature;
        if (creature == null) return;

        NinePatchRect? plagueBar = bar._poisonForeground.GetParent().GetNodeOrNull<NinePatchRect>(_nodeName);

        int plague = creature.GetPower<PlaguePower>()?.Amount ?? 0;
        if (plague <= 0 || creature.CurrentHp <= 0 || creature.HpDisplay.IsInfinite())
        {
            if (plagueBar != null) plagueBar.Visible = false;
            return;
        }

        plagueBar ??= CreateBar(bar);

        //格挡可抵消疫病（中毒是 Unblockable，不扣）——只画真的会掉的血。
        int effective = Math.Max(0, plague - creature.Block);
        if (effective <= 0)
        {
            plagueBar.Visible = false;
            return;
        }

        int poison = creature.GetPower<PoisonPower>()?.CalculateTotalDamageNextTurn() ?? 0;

        //中毒致死（本体只显示绿条）或灾厄进入斩杀线（本体让紫条铺满红条整段）时，
        //紫与绿之间没有"红条"这段空间，青条无处可放。
        if (bar.IsPoisonLethal(poison)
            || bar.IsDoomLethal(creature.GetPowerAmount<DoomPower>(), poison))
        {
            plagueBar.Visible = false;
            return;
        }

        float maxFgWidth = bar.MaxFgWidth;

        //灾厄（紫）永远从最左端起铺；青条紧接它的右缘（没有灾厄就从最左端开始）。
        //用紫条节点**当前的** offset 取右缘，灾厄的可见性/长度一律以本体算好的为准。
        float doomRight = bar._doomForeground.Visible
            ? maxFgWidth + bar._doomForeground.OffsetRight
            : 0f;
        doomRight = Math.Max(0f, doomRight);

        //左缘多留一个 patch margin，让两个圆角自然衔接（与本体中毒段的写法同款）。
        int patchMarginLeft = ((NinePatchRect)bar._poisonForeground).PatchMarginLeft;
        float left = Math.Max(0f, doomRight - patchMarginLeft);
        float right = Math.Min(maxFgWidth, left + bar.GetFgWidth(effective));

        plagueBar.OffsetLeft = left;
        plagueBar.OffsetRight = right - maxFgWidth;
        plagueBar.Visible = right > left;
    }

    /// <summary>克隆中毒条（同一张贴图 / patch margin / 裁剪设置），染青色，插到灾厄条前面。</summary>
    private static NinePatchRect CreateBar(NHealthBar bar)
    {
        var poisonBar = (NinePatchRect)bar._poisonForeground;
        var clone = (NinePatchRect)poisonBar.Duplicate();
        clone.Name = _nodeName;
        //复制品不要抢场景的 unique name 注册（%PoisonForeground / %DoomForeground 等按名字查）。
        clone.UniqueNameInOwner = false;
        clone.SelfModulate = _plagueColor;
        clone.Visible = false;

        Node parent = poisonBar.GetParent();
        parent.AddChild(clone);

        //⚠️ 绘制顺序 = 子节点顺序（后面的盖前面的）。**不动本体的红条/绿条顺序**（绿条仍在红条下面），
        //   只把青条插在最后那个节点（灾厄）之前 ⇒ 青条压过红条、但灾厄永远在最上层。
        parent.MoveChild(clone, bar._doomForeground.GetIndex());
        return clone;
    }
}
