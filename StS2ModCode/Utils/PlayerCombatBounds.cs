using System;
using Godot;

namespace StS2Mod.StS2ModCode.Utils;

/// <summary>
/// NHealthBar 和 NCombatRoom.PositionPlayersAndPets 共用 Bounds 宽度。
/// 原版玩家宽度为 210–250。限制横向占位，同时保留角色自身的高度和悬浮偏移。
/// </summary>
internal static class PlayerCombatBounds
{
    internal static void Apply(Control bounds, float width, float height, float lift = 0f)
    {
        width = Math.Clamp(width, 210f, 250f);
        bounds.Size = new Vector2(width, height);
        bounds.Position = new Vector2(-width * 0.5f, -height - lift);
    }
}
