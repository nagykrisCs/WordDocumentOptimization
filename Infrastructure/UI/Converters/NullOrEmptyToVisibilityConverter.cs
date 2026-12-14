using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WordOptimization.Infrastructure.UI.Converters;

/// <summary>Collapsed for null or empty text, so optional lines take no space.</summary>
public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
