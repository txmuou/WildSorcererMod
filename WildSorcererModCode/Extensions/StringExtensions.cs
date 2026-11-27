using Godot;

namespace WildSorcererMod.WildSorcererModCode.Extensions;

public static class StringExtensions
{
    public static string ImagePath(this string path)
    {
        return $"{MainFile.ResPath}/images/{path}";
    }

    public static string CardImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/card_portraits/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return $"{MainFile.ResPath}/images/card_portraits/card.png";
    }

    public static string BigCardImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/card_portraits/big/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return $"{MainFile.ResPath}/images/card_portraits/big/card.png";
    }

    public static string PowerImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/powers/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return $"{MainFile.ResPath}/images/powers/power.png";
    }

    public static string BigPowerImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/powers/big/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return $"{MainFile.ResPath}/images/powers/big/power.png";
    }

    public static string RelicImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/relics/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return path.EndsWith("_outline.png", StringComparison.OrdinalIgnoreCase)
            ? $"{MainFile.ResPath}/images/relics/relic_outline.png"
            : $"{MainFile.ResPath}/images/relics/relic.png";
    }

    public static string BigRelicImagePath(this string path)
    {
        var fullPath = $"{MainFile.ResPath}/images/relics/big/{path}";
        if (ResourceLoader.Exists(fullPath)) return fullPath;

        return $"{MainFile.ResPath}/images/relics/big/relic.png";
    }

    public static string CharacterUiPath(this string path)
    {
        return $"{MainFile.ResPath}/images/charui/{path}";
    }
}
