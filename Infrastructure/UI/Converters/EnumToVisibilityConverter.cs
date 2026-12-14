using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WordOptimization.Infrastructure.UI.Converters;

/// <summary>Visible when the bound enum equals ConverterParameter (e.g. the current screen).</summary>
public sealed class EnumToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString() ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
