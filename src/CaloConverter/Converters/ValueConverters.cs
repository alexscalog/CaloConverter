using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CaloConverter.Core.Models;

namespace CaloConverter.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            flag = !flag;
        }
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public sealed class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int count = value is int i ? i : 0;
        bool hasItems = count > 0;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            hasItems = !hasItems;
        }
        return hasItems ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StatusToTextBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush PendingBrush = Freeze(Color.FromRgb(161, 161, 181));
    private static readonly SolidColorBrush ConvertingBrush = Freeze(Color.FromRgb(196, 181, 253));
    private static readonly SolidColorBrush CompletedBrush = Freeze(Color.FromRgb(110, 231, 183));
    private static readonly SolidColorBrush FailedBrush = Freeze(Color.FromRgb(252, 165, 165));
    private static readonly SolidColorBrush CanceledBrush = Freeze(Color.FromRgb(156, 163, 175));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ConversionStatus status
            ? status switch
            {
                ConversionStatus.Converting => ConvertingBrush,
                ConversionStatus.Completed => CompletedBrush,
                ConversionStatus.Failed => FailedBrush,
                ConversionStatus.Canceled => CanceledBrush,
                _ => PendingBrush
            }
            : PendingBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}

public sealed class StatusToBgBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush PendingBrush = Freeze(Color.FromRgb(34, 34, 45));
    private static readonly SolidColorBrush ConvertingBrush = Freeze(Color.FromRgb(37, 29, 58));
    private static readonly SolidColorBrush CompletedBrush = Freeze(Color.FromRgb(24, 44, 38));
    private static readonly SolidColorBrush FailedBrush = Freeze(Color.FromRgb(50, 27, 34));
    private static readonly SolidColorBrush CanceledBrush = Freeze(Color.FromRgb(38, 38, 48));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ConversionStatus status
            ? status switch
            {
                ConversionStatus.Converting => ConvertingBrush,
                ConversionStatus.Completed => CompletedBrush,
                ConversionStatus.Failed => FailedBrush,
                ConversionStatus.Canceled => CanceledBrush,
                _ => PendingBrush
            }
            : PendingBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}
