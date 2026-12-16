using Godot;
using StS2Mod.StS2ModCode;

namespace StS2Mod.StS2ModCode.Extensions;

// Mostly utilities to get asset paths. Mirrors the official ModTemplate-StS2 StringExtensions.
public static class StringExtensions
{
    public static string ImagePath(this string path)
    {
        return string.Join('/', MainFile.ResPath, "images", path);
    }

    public static string CardImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "card_portraits", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find card image path: " + path);
        return string.Join('/', MainFile.ResPath, "images", "card_portraits", "card.png");
    }

    public static string BigCardImagePath(this string path)
    {
        string bigPath = string.Join('/', MainFile.ResPath, "images", "card_portraits", "big", path);
        if (ResourceLoader.Exists(bigPath)) return bigPath;

        // 2026-11-11 体积优化：big/ 与普通卡面逐字节相同，已整体去重删除（pck -166 MiB）；
        // 回退到同名普通卡面 —— CardImagePath 自带缺失日志与 card.png 兜底。
        // 仍保留 big 优先探测：第三方或将来单独放回的大图会自动生效。
        return path.CardImagePath();
    }

    public static string PowerImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "powers", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find power image path: " + path);
        return string.Join('/', MainFile.ResPath, "images", "powers", "power.png");
    }

    public static string BigPowerImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "powers", "big", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find big power image path: " + path);
        return string.Join('/', MainFile.ResPath, "images", "powers", "big", "power.png");
    }

    public static string RelicImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "relics", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find relic image path: " + path);
        return string.Join('/', MainFile.ResPath, "images", "relics", "relic.png");
    }

    public static string BigRelicImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "relics", "big", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find big relic image path: " + path);
        return string.Join('/', MainFile.ResPath, "images", "relics", "big", "relic.png");
    }

    public static string CharacterUiPath(this string path)
    {
        return string.Join('/', MainFile.ResPath, "images", "charui", path);
    }

    public static string PotionImagePath(this string path)
    {
        path = string.Join('/', MainFile.ResPath, "images", "potions", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Logger.Info("Could not find potion image path: " + path);
        // 回退原版占位图（游戏本体 pck 内的路径，模组代码可直接引用）。
        return "res://images/packed/potions/potion_placeholder.png";
    }
}