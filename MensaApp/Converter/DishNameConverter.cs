using System.Globalization;
using MensaPortable;

namespace MensaApp.Converter;

public sealed class DishNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Dish dish ? dish.GetLocalizedName(CultureInfo.CurrentUICulture) : string.Empty;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
