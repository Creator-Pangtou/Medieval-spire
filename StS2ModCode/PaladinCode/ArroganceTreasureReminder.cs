using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.PaladinCode.Cards;

namespace StS2Mod.PaladinCode;

/// <summary>
/// 堕落线圣骑士进入宝箱房时，在屏幕右上角贴一张「傲慢」提醒。
///
/// 只在**本机玩家**的牌组里有「傲慢」（<see cref="Squander"/>）时显示；多人各看各的，
/// 纯本地视觉，不发网络消息、不改任何模型状态（不参与校验和）。
///
/// 显示/清理时机：由 <see cref="Squander.AfterRoomEntered"/> 在每次进房时调用——
///  · 进宝箱房且本机牌组有傲慢 → 显示；
///  · 进其他房间 → 清理。
/// 因此读档回到宝箱房会重新显示，离开宝箱房（进入下一个房间）会清掉。
/// </summary>
internal static class ArroganceTreasureReminder
{
    /// <summary>卡面缩放（2026-12-01 作者反馈 0.55 太小，放大一档；0.8 ≈ 240×338 设计像素）。</summary>
    private const float CardScale = 0.8f;
    private const float RightMargin = 24f;

    /// <summary>
    /// 顶栏兜底底边（设计坐标，1080p）。正常会从场景里的 <see cref="NTopBar"/> 实时量；
    /// 量不到（节点还没布局等）才用这个值——必须大于顶栏高度，保证**不遮住顶边栏**。
    /// </summary>
    private const float DefaultTopBarBottom = 176f;

    /// <summary>卡片与顶栏之间留的间距。</summary>
    private const float GapBelowTopBar = 16f;

    private static NCard? _card;

    /// <summary>由 <see cref="Squander.AfterRoomEntered"/> 调用（每张傲慢各调一次，幂等）。</summary>
    public static void OnRoomEntered(AbstractRoom room, Squander card)
    {
        if (room.RoomType != RoomType.Treasure)
        {
            Hide();
            return;
        }

        //本机玩家自己的傲慢才显示；远端玩家的傲慢只会在它自己的客户端弹。
        //（调用方 Squander.AfterRoomEntered 已经先做过 IsInDeck 检查。）
        if (!LocalContext.IsMine(card)) return;

        Show();
    }

    private static void Show()
    {
        if (_card != null && GodotObject.IsInstanceValid(_card) && _card.IsInsideTree()) return;

        Hide();
        if (NRun.Instance is not { } run) return;
        if (run.GlobalUi is not { } globalUi) return;

        NCard? card = NCard.Create(ModelDb.Card<Squander>());
        if (card == null) return;

        //挂进本体的全局 UI（NGlobalUi，和顶栏、版本号同一个 Control 坐标系、同一套分辨率缩放）。
        //**不要用 CanvasLayer**：CanvasLayer 的坐标不跟 UI 的 content-scale 走，窗口一缩放（4K 等）
        //卡片就会和顶栏错位——2026-12-01 作者两次反馈"遮住顶边栏"的根因。
        globalUi.AddChild(card);

        //插在顶栏后面：画在顶栏之上，但地图/牌组/子菜单等排在后面的覆盖层仍能盖住它
        //（与本体 AboveTopBarVfxContainer / CardPreviewContainer 同一条绘制顺序约定）。
        try
        {
            globalUi.MoveChild(card, globalUi.TopBar.GetIndex() + 1);
        }
        catch
        {
            //索引异常不影响提示显示：留在最后（仍在顶栏之上）。
        }

        card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
        card.Scale = Vector2.One * CardScale;
        MakeNonInteractive(card);

        _card = card;

        //等一帧再摆位：NCard 的 Size 在 UpdateVisuals 后有时还是 0，
        //直接用 0 算右上角会把它放到屏幕外；延迟一帧拿到的才是最终尺寸。
        Callable.From(() => Place(card)).CallDeferred();
    }

    private static void Place(NCard card)
    {
        if (!GodotObject.IsInstanceValid(card) || !card.IsInsideTree()) return;
        if (card.GetParent() is not Control parent) return;

        //⚠️ 卡面以**节点原点为中心**展开：`card.tscn` 根节点 Size=0，Frame 的 offsets 是
        //-150..150 / -211..211（300×422 的卡，见 <see cref="NCard.defaultSize"/>）。
        //所以定位必须补回半个卡面，否则整张卡会向上、向左偏半张——2026-12-01 实机「卡飞出屏幕顶部」的原因。
        float scale = card.Scale.X <= 0f ? CardScale : card.Scale.X;
        Vector2 half = NCard.defaultSize * scale * 0.5f;

        //全部在 UI 坐标系（NGlobalUi 的全局矩形）里算——与顶栏、版本号同一空间，分辨率缩放由引擎统一处理。
        Rect2 ui = parent.GetGlobalRect();
        float x = ui.End.X - RightMargin - half.X;                      //视觉右边缘距屏幕右缘 RightMargin
        float y = ResolveTopBarBottom() + GapBelowTopBar + half.Y;      //视觉上边缘在顶栏下方 GapBelowTopBar
        //兜底：别把卡片推出屏幕底部（极小窗口）。
        y = Mathf.Min(y, Mathf.Max(GapBelowTopBar + half.Y, ui.End.Y - RightMargin - half.Y));
        card.GlobalPosition = new Vector2(Mathf.Max(RightMargin + half.X, x), y);
    }

    /// <summary>
    /// 实时量顶栏的**视觉底边**（UI 设计坐标，与提醒同一坐标系）。
    /// ⚠️ **不要量 <see cref="NTopBar"/> 根节点**——它是满屏锚点的 Control（run.tscn 里全是 0/1 锚点），
    /// 量出来的是整屏高度；顶栏的实际高度由背景图 <c>BgImage</c>（100 设计像素）决定。
    /// 量不到或尺寸异常（未布局）时用 <see cref="DefaultTopBarBottom"/>。
    /// </summary>
    private static float ResolveTopBarBottom()
    {
        try
        {
            if (NRun.Instance?.GlobalUi?.TopBar is { } topBar
                && topBar.GetNodeOrNull<TextureRect>("%BgImage") is { } bg
                && bg.IsInsideTree())
            {
                Rect2 rect = bg.GetGlobalRect();
                //合理性检查：顶栏背景高度应在 40~400 设计像素之间，避免拿到 0 尺寸/异常容器。
                if (rect.Size.Y >= 40f && rect.Size.Y <= 400f)
                {
                    return rect.End.Y;
                }
            }
        }
        catch
        {
            //场景结构异常也不能影响提示显示：走兜底常量。
        }

        return DefaultTopBarBottom;
    }

    public static void Hide()
    {
        if (_card != null && GodotObject.IsInstanceValid(_card))
            _card.QueueFreeSafely();

        _card = null;
    }

    /// <summary>提醒只是视觉：整棵卡面都不吃鼠标，避免挡住右上角的遗物/地图按钮。</summary>
    private static void MakeNonInteractive(Node node)
    {
        if (node is Control control)
        {
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
            control.FocusMode = Control.FocusModeEnum.None;
        }

        foreach (Node child in node.GetChildren())
            MakeNonInteractive(child);
    }
}
