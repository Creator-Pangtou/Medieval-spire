using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context; // LocalContext
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi; // NGlobalUi / NTopBar
using MegaCrit.Sts2.Core.Nodes.TopBar;   // NTopBarMapButton
using MegaCrit.Sts2.Core.Runs;           // RunState
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 每局在顶栏地图按钮旁插入"香料包"入口按钮。
/// 挂 NGlobalUi.Initialize（每局恰好一次、晚于顶栏子控件 _Ready；run 退出随 NRun 整树销毁）。
/// 右上簇布局为 scene 私有：父是 BoxContainer → 插 Map 之后；否则绝对摆放 → 克隆 Map 几何紧贴其左。
/// </summary>
[HarmonyPatch(typeof(NGlobalUi), "Initialize")]
internal static class TopBarSpiceButtonAttach
{
    private const float Gap = 12f;

    [HarmonyPostfix]
    private static void Attach(NGlobalUi __instance, RunState runState)
    {
        Player? me = LocalContext.GetMe(runState);
        if (me == null)
        {
            GD.PushWarning("[StS2Mod] 香料包按钮: LocalContext.GetMe 返回 null，跳过挂载");
            return;
        }

        //香料收藏是瘟疫医生的专属系统：只有本局选了他的玩家才挂这个入口（判定见 Spices.SpiceAccess）。
        //NGlobalUi.Initialize 每局恰好调用一次，所以这里判一次即可，换角色开局会重新判定。
        //（MP 下 LocalContext.GetMe 拿的是自己，各人按自己的角色显示。）
        if (!SpiceAccess.IsPlagueDoctor(me))
        {
            GD.Print($"[StS2Mod] 香料包按钮: 本局角色为 {me.Character?.GetType().Name ?? "(null)"}（非瘟疫医生），跳过挂载");
            return;
        }

        NTopBar top = __instance.TopBar;
        Control map = top.Map; // NTopBarMapButton（%Map）
        if (map == null)
        {
            GD.PushWarning("[StS2Mod] 香料包按钮: top.Map 为 null，跳过挂载");
            return;
        }

        if (map.GetParent() is not Control parent)
        {
            GD.PushWarning("[StS2Mod] 香料包按钮: 地图按钮无 Control 父节点，跳过挂载");
            return;
        }

        TopBarSpiceButton button = new(me);
        // BoxContainer 布局下无最小尺寸会塌缩成 (0,0)：以地图按钮尺寸为最小尺寸（兜底 48px 方）
        Vector2 minSize = map.Size;
        if (minSize.X <= 0f || minSize.Y <= 0f)
            minSize = new Vector2(48f, 48f);
        button.CustomMinimumSize = minSize;

        if (parent is BoxContainer box)
        {
            box.AddChild(button);
            box.MoveChild(button, Mathf.Clamp(map.GetIndex() + 1, 0, box.GetChildCount() - 1));
            GD.Print($"[StS2Mod] 香料包按钮挂载(Box) parent={parent.Name} idx={button.GetIndex()} size={button.Size}");
        }
        else
        {
            parent.AddChild(button);
            PlaceBeside(button, map);
            GD.Print($"[StS2Mod] 香料包按钮挂载(Anchor) parent={parent.Name} mapSize={map.Size} " +
                     $"buttonPos={button.Position} buttonSize={button.Size} anchors={button.AnchorLeft},{button.AnchorRight}");
        }
    }

    /// <summary>克隆地图按钮的锚线/垂直偏移与宽度，横向紧贴其左侧（+12px 间隙），任何窗口比例都跟随。</summary>
    private static void PlaceBeside(Control button, Control map)
    {
        button.AnchorLeft = map.AnchorLeft;
        button.AnchorRight = map.AnchorRight;
        button.AnchorTop = map.AnchorTop;
        button.AnchorBottom = map.AnchorBottom;
        button.OffsetTop = map.OffsetTop;
        button.OffsetBottom = map.OffsetBottom;

        float w = Mathf.Max(32f, map.Size.X);
        button.OffsetRight = map.OffsetLeft - Gap;
        button.OffsetLeft = button.OffsetRight - w;
    }
}
