using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环触发时的**金色扩散圆环**（纯表现，不参与任何结算）。
///
/// 触发点是光环系统的两个唯一入口（都过了 <see cref="AuraTriggerGuard"/> 之后）：
///   · <see cref="PaladinAuraCard.TriggerAuraAndNotify"/> —— 原生光环；
///   · <see cref="GenericAura.Trigger"/> —— 「神授之术」授予的通用光环。
/// 所以回合开始、替换同名光环的即时触发、以及「冲击」的额外触发都会响一次。
///
/// 落点：
///   · 中心取 <c>NCreature.VfxSpawnPosition</c>（= <c>%CenterPos</c>，角色胸口），
///     即"以角色为中心"；圣骑士立绘在 <c>Paladin.CreateCustomVisuals</c> 里把这个点设在
///     身高 60% 处，和原版角色同一口径。
///   · 挂到 <c>NCombatRoom.CombatVfxContainer</c>（ZIndex = -9，在角色之后方），
///     所以环是从角色身后扩散出来，不会盖住脸和卡面。
///
/// 为什么不用 pck 里的美术：本工程源码树不含 images/，环的贴图在运行时用
/// <see cref="Image.CreateEmpty"/> 画一张（亮环 + 内侧柔光），零新增资源依赖。
///
/// 多人：只有本机玩家自己的光环会响（<see cref="LocalContext.IsMe(Player?)"/>），
/// 队友的光环不在自己屏幕上弹。
///
/// 同一次触发链（审判光环/神圣新星连续触发其他光环）在
/// <see cref="MinIntervalMsec"/> 内只保留一个环，避免刷屏。
/// </summary>
internal static class AuraRingVfx
{
    /// <summary>贴图边长（像素）。环的最终直径 = 这个值 × <see cref="EndScale"/>。</summary>
    private const int TextureSize = 256;

    /// <summary>一次扩散的时长（秒）。会被游戏的动画速度缩放。</summary>
    private const float Duration = 0.55f;

    /// <summary>
    /// 起始缩放：一团刚冒出角色胸口的小金环。
    /// 半径口径：贴图 256px（半边长 128px）× 缩放，1.35 ≈ 173px 半径。
    /// </summary>
    private const float StartScale = 1.35f;

    /// <summary>
    /// 结束缩放：半径 = 128px × 5.25 ≈ 672px，约为角色身高（285px）的 2.4 倍，
    /// 铺开接近半个屏幕宽。相比初版（1.75）整体放大 3 倍。
    /// </summary>
    private const float EndScale = 5.25f;

    /// <summary>同一玩家的两次脉冲最小间隔（毫秒），用于合并连锁触发。</summary>
    private const ulong MinIntervalMsec = 120;

    private const string RingName = "AuraRingVfx";

    private static Texture2D? _ringTexture;

    private static readonly Dictionary<ulong, ulong> LastPulseMsec = [];

    /// <summary>在角色中心放一次金色的扩散圆环。任何异常都吞掉——表现层不能影响战斗流程。</summary>
    public static void Show(Player? player)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return;
        try
        {
            if (player?.Creature is not { } creature) return;

            // 多人只响自己的光环；LocalContext.NetId 未初始化时（单机/图鉴）不做过滤，
            // 否则 IsMe 恒为 false，环永远不会出现。
            if (LocalContext.NetId.HasValue && !LocalContext.IsMe(player)) return;
            if (NCombatRoom.Instance?.CombatVfxContainer is not { } container) return;
            if (creature.GetCreatureNode() is not { } creatureNode) return;
            if (RingTexture() is not { } texture) return;

            // 连锁触发（A 触发 B、冲击多段）在极短时间内会连续调到这里，只留第一发。
            ulong now = Time.GetTicksMsec();
            if (LastPulseMsec.TryGetValue(player.NetId, out ulong last) && now - last < MinIntervalMsec)
            {
                return;
            }

            LastPulseMsec[player.NetId] = now;

            var ring = new Sprite2D
            {
                Name = RingName,
                Texture = texture,
                // 加法混合：金色叠在场景上会发亮，接近"圣光"的观感。
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Scale = Vector2.One * StartScale,
                Modulate = new Color(1f, 1f, 1f, 0.9f),
            };

            container.AddChildSafely(ring);
            ring.GlobalPosition = creatureNode.VfxSpawnPosition;

            TaskHelper.RunSafely(AnimateAsync(ring));
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] aura ring vfx failed: {e.Message}");
        }
    }

    /// <summary>放大 + 淡出，结束后自行释放。</summary>
    private static async Task AnimateAsync(Sprite2D ring)
    {
        Tween tween = ring.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(ring, "scale", Vector2.One * EndScale, Duration)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(ring, "modulate:a", 0f, Duration)
            .SetEase(Tween.EaseType.In);

        await Cmd.CustomScaledWait(Duration, Duration);

        if (GodotObject.IsInstanceValid(ring))
        {
            ring.QueueFreeSafely();
        }
    }

    /// <summary>运行时生成的环贴图（只做一次，之后复用）。失败返回 null，只是没有特效。</summary>
    private static Texture2D? RingTexture()
    {
        if (_ringTexture != null) return _ringTexture;

        try
        {
            Image image = Image.CreateEmpty(TextureSize, TextureSize, false, Image.Format.Rgba8);
            float half = TextureSize / 2f;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha = 0f;
                    if (distance <= 1f)
                    {
                        // 0.80 处是那圈亮边，0.58 附近是内侧柔光；
                        // 最外 6% 羽化，免得方图在缩放后被看出硬边。
                        float band = Mathf.Exp(-Mathf.Pow((distance - 0.80f) / 0.055f, 2f));
                        float halo = Mathf.Exp(-Mathf.Pow((distance - 0.58f) / 0.28f, 2f)) * 0.35f;
                        alpha = Mathf.Clamp(band + halo, 0f, 1f)
                                * Mathf.Clamp((1f - distance) / 0.06f, 0f, 1f);
                    }

                    image.SetPixel(x, y, new Color(1f, 0.86f, 0.46f, alpha));
                }
            }

            _ringTexture = ImageTexture.CreateFromImage(image);
            return _ringTexture;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] aura ring texture failed: {e.Message}");
            return null;
        }
    }
}
