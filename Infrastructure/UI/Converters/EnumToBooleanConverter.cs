using System.Globalization;
using System.Windows.Data;

namespace WordOptimization.Infrastructure.UI.Converters;

/// <summary>Binds a group of RadioButtons to one enum property (ConverterParameter = the enum member name).</summary>
public sealed class EnumToBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string name
            ? Enum.Parse(targetType, name)
            : Binding.DoNothing;
}
