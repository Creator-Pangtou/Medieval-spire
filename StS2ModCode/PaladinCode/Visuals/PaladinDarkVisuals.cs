using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Visuals;

/// <summary>
/// 圣骑士「黑化任务线」的战斗立绘换色（白金 → 黑红）。
///
/// ## 触发口径
/// 牌组里出现负线誓言牌（<see cref="Massacre"/> → <see cref="Squander"/> →
/// <see cref="AbandonHolyLight"/> → <see cref="FallenSoul"/>，同一时间只会有其中一张）时，
/// 把 <c>%Visuals</c>(Sprite2D) 的材质换成下面的调色 shader。判定读的是 run 牌组
/// （<c>PileType.Deck.GetPile(player)</c>），存档自带、各端一致，纯视觉、不参与校验和。
///
/// ## 为什么挂在 Sprite2D 上而不是 `Visuals.Modulate`
/// `Modulate` 是乘算：只能压暗/偏色，没法把金色饰条换成红色而保留白甲的黑度。
/// 圣骑士的战斗本体就是一个 Sprite2D（序列帧只改它的 <c>Texture</c>），
/// 给它挂 ShaderMaterial 一次覆盖所有帧，且不覆盖引擎自己写在
/// `Visuals.Modulate` 上的调色/淡出（alpha 与 RGB 都会在 shader 里乘回顶点色）。
///
/// ## 挂载时机
/// `NCreature._Ready`（<see cref="Patches.PaladinDarkVisualsPatch"/>）。角色节点每场战斗
/// 重建，誓言牌只在战斗结束后变化，所以"下一场战斗生效"就够；战斗中途不会变。
/// 死亡残影由 <see cref="Animation.PaladinSequenceAnimator"/> 复制本体 Material 一起上色。
/// </summary>
public static class PaladinDarkVisuals
{
    /// <summary>"这层材质是我们上的"标记（还原时只撤自己上的那次）。</summary>
    private static readonly StringName AppliedMeta = new("sts2mod_paladin_dark_shader");

    /// <summary>上色前的原材质（还原时写回去）。原材质为 null 时不写这个键。</summary>
    private static readonly StringName PrevMaterialMeta = new("sts2mod_paladin_dark_prev_material");

    /// <summary>"这个 UI 节点已经订阅过牌组变化"标记（避免重复订阅）。</summary>
    private static readonly StringName WatchMeta = new("sts2mod_paladin_dark_deck_watch");

    private static ShaderMaterial? _material;

    /// <summary>
    /// 白金 → 黑红的调色 shader（内嵌，不新增资源、不动 pck）。
    ///
    /// 两套色板走**同一种算法**：都用原画亮度驱动一条三色 ramp
    /// （阴影 → 中间调 → 高光，先保留原画的明暗结构），再按像素饱和度在两条 ramp
    /// 之间做 <c>smoothstep</c> 平滑过渡：
    ///  · 低饱和（白甲/银饰/象牙布）→ 黑钢 ramp（近黑 → 暗灰 → 中性灰高光）；
    ///  · 高饱和（金色饰条、日纹）→ 血红 ramp（暗红 → 砖红 → 亮红高光）。
    /// 不能用"饱和度一刀切 + 纯红 × 亮度"：那会把金饰自身的明暗抹平、变成贴纸一样的平涂红。
    /// 顶点色（引擎的 modulate / 淡出）在最后乘回，不会吞掉死亡渐隐等效果。
    /// </summary>
    private const string ShaderCode = """
        shader_type canvas_item;

        uniform float sat_lo : hint_range(0.0, 1.0) = 0.22;
        uniform float sat_hi : hint_range(0.0, 1.0) = 0.36;

        uniform vec3 metal_shadow = vec3(0.030, 0.010, 0.012);
        uniform vec3 metal_mid = vec3(0.100, 0.040, 0.046);
        uniform vec3 metal_light = vec3(0.600, 0.470, 0.490);

        uniform vec3 trim_shadow = vec3(0.090, 0.012, 0.016);
        uniform vec3 trim_mid = vec3(0.300, 0.045, 0.055);
        uniform vec3 trim_light = vec3(0.800, 0.200, 0.220);

        varying vec4 v_color;

        void vertex()
        {
            // 顶点色 × CanvasItem modulate / self_modulate（不含贴图颜色）。
            v_color = COLOR;
        }

        // 亮度 → 三色 ramp：保留原画的明暗层次（阴影/中间调/高光）。
        vec3 ramp(float l, vec3 shadow, vec3 mid, vec3 light)
        {
            if (l < 0.5)
            {
                return mix(shadow, mid, l * 2.0);
            }
            return mix(mid, light, clamp((l - 0.5) * 2.0, 0.0, 1.0));
        }

        void fragment()
        {
            vec4 tex = texture(TEXTURE, UV);
            vec3 rgb = tex.rgb;

            float mx = max(rgb.r, max(rgb.g, rgb.b));
            float mn = min(rgb.r, min(rgb.g, rgb.b));
            float sat = mx > 0.0001 ? (mx - mn) / mx : 0.0;
            float l = dot(rgb, vec3(0.299, 0.587, 0.114));

            vec3 metal = ramp(l, metal_shadow, metal_mid, metal_light);
            vec3 trim = ramp(l, trim_shadow, trim_mid, trim_light);

            // 平滑混合：低饱和黑钢、高饱和血红；布料/折痕不会被误判成金饰。
            float w = smoothstep(sat_lo, sat_hi, sat);
            vec3 out_rgb = mix(metal, trim, w);

            COLOR = vec4(out_rgb * v_color.rgb, tex.a * v_color.a);
        }
        """;

    /// <summary>
    /// 战斗立绘：按玩家此刻是否在黑化任务线上，给 `%Visuals` 挂/撤调色材质。
    /// **幂等**：状态没变时什么都不做。
    /// </summary>
    public static void Sync(NCreature? node)
    {
        try
        {
            if (node is null || !GodotObject.IsInstanceValid(node)) return;
            if (node.Entity is not { IsPlayer: true } creature) return;
            if (creature.Player is not { } player) return;
            if (player.Character is not Paladin) return;
            if (node.Visuals is not { } visuals || !GodotObject.IsInstanceValid(visuals)) return;
            if (visuals.GetNodeOrNull<Sprite2D>("%Visuals") is not { } body) return;

            SyncCanvasItem(body, IsDarkPaladin(player));
        }
        catch (Exception e)
        {
            // 视觉效果绝不能把战斗拖垮：出问题最多只是不换色。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 圣骑士黑化换色同步失败（该角色保持原色）: {e.Message}");
        }
    }

    /// <summary>
    /// 头像类 UI（顶栏肖像、地图标记、多人玩家面板）：把根节点及其子节点里的
    /// TextureRect / Sprite2D 全部按玩家状态上色。**幂等**。
    /// </summary>
    public static void SyncPortrait(Node? root, Player player)
    {
        SyncPortraitNode(root, IsDarkPaladin(player));
    }

    private static void SyncPortraitNode(Node? node, bool dark)
    {
        if (node is null || !GodotObject.IsInstanceValid(node)) return;

        if (node is TextureRect or Sprite2D)
        {
            SyncCanvasItem((CanvasItem)node, dark);
        }

        foreach (Node child in node.GetChildren())
        {
            SyncPortraitNode(child, dark);
        }
    }

    /// <summary>给任意 CanvasItem 挂/撤调色材质（幂等；只撤自己上的那次）。</summary>
    public static void SyncCanvasItem(CanvasItem item, bool dark)
    {
        if (item is null || !GodotObject.IsInstanceValid(item)) return;

        bool applied = item.HasMeta(AppliedMeta);
        if (dark == applied) return;   // 已经是对的状态，不折腾

        if (dark) Apply(item);
        else Restore(item);
    }

    /// <summary>玩家是否走在黑化线（圣骑士 + 牌组里有负线誓言牌）。</summary>
    public static bool IsDarkPaladin(Player? player) =>
        player is { } p && p.Character is Paladin && HasDarkVow(p);

    /// <summary>
    /// 让一个**长驻** UI 节点在牌组变化时刷新外观。
    /// 顶栏肖像/地图标记这类节点整局不重建，而誓言牌是在战斗结束时变化的，
    /// 只靠初始化那一次会一直停在原色（战斗立绘不受影响——角色节点每场重建）。
    /// 每个节点只订阅一次，随节点出树自动退订。
    /// </summary>
    public static void WatchDeck(Node owner, Player player, Action refresh)
    {
        if (player.Character is not Paladin) return;   // 只有圣骑士需要订阅
        if (!GodotObject.IsInstanceValid(owner) || owner.HasMeta(WatchMeta)) return;
        owner.SetMeta(WatchMeta, true);

        CardPile deck = player.Deck;
        Action<CardModel> handler = _ => refresh();

        deck.CardAdded += handler;
        deck.CardRemoved += handler;
        owner.TreeExiting += () =>
        {
            deck.CardAdded -= handler;
            deck.CardRemoved -= handler;
        };
    }

    /// <summary>牌组里是否有负线誓言牌（黑化任务线从此开始）。</summary>
    private static bool HasDarkVow(Player player)
    {
        if (PileType.Deck.GetPile(player) is not { } deck) return false;

        foreach (CardModel card in deck.Cards)
        {
            if (card is Massacre or Squander or AbandonHolyLight or FallenSoul) return true;
        }

        return false;
    }

    private static void Apply(CanvasItem item)
    {
        if (item.Material is { } prev)
        {
            item.SetMeta(PrevMaterialMeta, prev);
        }

        item.Material = GetMaterial();
        item.SetMeta(AppliedMeta, true);
    }

    private static void Restore(CanvasItem item)
    {
        item.Material = item.HasMeta(PrevMaterialMeta)
            ? item.GetMeta(PrevMaterialMeta).As<Material>()
            : null;

        item.RemoveMeta(PrevMaterialMeta);
        item.RemoveMeta(AppliedMeta);
    }

    /// <summary>共享一份材质（所有黑化圣骑士用同一套参数）。</summary>
    private static ShaderMaterial GetMaterial()
    {
        if (_material != null) return _material;

        _material = new ShaderMaterial
        {
            Shader = new Shader { Code = ShaderCode },
        };
        return _material;
    }
}
