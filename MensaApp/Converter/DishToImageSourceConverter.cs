using System;
using System.Globalization;
using MensaPortable;
using Microsoft.Maui.Graphics;

namespace MensaApp.Converter;

// Motifs describe menu categories only; names never imply a particular dish image.
public class DishToImageSourceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Dish dish)
            return "glow_neutral.png";

        var kind = (dish.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (kind == "info") return "glow_info.png";
        if (dish.IsSideDish)
            return kind.Contains("nebenbeilage") ? "glow_side_small.png" : "glow_side.png";

        if (kind.StartsWith("wok")) return "glow_wok.png";
        if (kind.StartsWith("tellergericht")) return "glow_main.png";
        if (kind.StartsWith("sondermenü") || kind.StartsWith("sondermenu")) return "glow_special.png";
        if (kind.StartsWith("pasta")) return "glow_pasta.png";
        if (kind.StartsWith("empfehlung")) return "glow_main.png";
        if (kind.StartsWith("klassiker")) return "glow_classic.png";
        if (kind.StartsWith("vegetarisches menü") || kind.StartsWith("vegetarisches menu")) return "glow_vegetarian.png";
        if (kind.StartsWith("burger")) return "glow_burger.png";
        if (kind.StartsWith("ofenkartoffel")) return "glow_potato.png";
        if (kind.StartsWith("pizza")) return "glow_pizza.png";
        return "glow_neutral.png";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class DishToAccentColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Dish dish || string.Equals(dish.Kind?.Trim(), "Info", StringComparison.OrdinalIgnoreCase))
            return Color.FromArgb("#D6CCE9");
        return Color.FromArgb(dish.IsSideDish ? "#CAB6FF" : "#FFB98D");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
