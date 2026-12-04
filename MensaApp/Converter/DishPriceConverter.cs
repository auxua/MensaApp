using System.Globalization;
using MensaPortable;

namespace MensaApp.Converter;

public class DishPriceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Dish dish)
            return null;

        decimal? price;
        switch (App.PriceGroup)
        {
            case 1:
                price = dish.StaffPrice;
                break;
            case 2:
                price = dish.GuestPrice;
                break;
            default:
                price = dish.StudentPrice;
                break;
        }

        if (price.HasValue)
            return $"{price.Value.ToString("0.00", culture)} €";

        // Old cached dishes only have the legacy price string.
        return App.PriceGroup == 0 && dish.StudentPrice is null && dish.StaffPrice is null && dish.GuestPrice is null
            ? dish.Price
            : null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
