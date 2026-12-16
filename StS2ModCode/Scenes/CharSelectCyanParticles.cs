using Godot;

namespace StS2Mod.StS2ModCode.Scenes;

/// <summary>
/// 选人背景青色粒子：按父容器尺寸动态铺满发射区。
/// 原实现是 GDScript（<c>StS2Mod/scenes/char_select_cyan_particles.gd</c>），2026-12-11 起改为 C#：
/// Godot 导出时会把 .gd 编译成 **.gdc 字节码**打进 pck，而创意工坊审核的扫描器读不了字节码
/// （规则 3「mod 运行的代码必须能被扫描」）→ 整个提交被拒。改成 C# 后 pck 里只剩 .cs 占位，
/// 代码本体在可扫描的托管 DLL 里。
/// 逻辑与原 GDScript 逐行等价：父容器 Size（无效时退回视口尺寸）→ 居中 + 发射区按比例铺满。
/// </summary>
public partial class CharSelectCyanParticles : CpuParticles2D
{
    public override void _Ready()
    {
        Vector2 size = GetParent() is Control { } parent && parent.Size.X > 0f && parent.Size.Y > 0f
            ? parent.Size
            : GetViewportRect().Size;

        Position = size * new Vector2(0.5f, 0.5f);
        EmissionRectExtents = size * new Vector2(0.5f, 0.55f);
    }
}
