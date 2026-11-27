using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AllConvert.App.Services;
using AllConvert.Core.Models;
using AllConvert.Core.Services;

namespace AllConvert.App.Converters;

public sealed class LocalizedOptionMultiConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is null || values.Length == 0 || values[0] == DependencyProperty.UnsetValue)
        {
            return string.Empty;
        }

        return LocalizationService.Instance.FormatOption(values[0]);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class StateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush QueuedLight = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
    private static readonly SolidColorBrush QueuedDark = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
    private static readonly SolidColorBrush ActiveLight = Freeze(new SolidColorBrush(Color.FromRgb(37, 99, 235)));
    private static readonly SolidColorBrush ActiveDark = Freeze(new SolidColorBrush(Color.FromRgb(96, 165, 250)));
    private static readonly SolidColorBrush DoneLight = Freeze(new SolidColorBrush(Color.FromRgb(4, 120, 87)));
    private static readonly SolidColorBrush DoneDark = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 153)));
    private static readonly SolidColorBrush FailedLight = Freeze(new SolidColorBrush(Color.FromRgb(220, 38, 38)));
    private static readonly SolidColorBrush FailedDark = Freeze(new SolidColorBrush(Color.FromRgb(248, 113, 113)));
    private static readonly SolidColorBrush CanceledLight = Freeze(new SolidColorBrush(Color.FromRgb(180, 83, 9)));
    private static readonly SolidColorBrush CanceledDark = Freeze(new SolidColorBrush(Color.FromRgb(251, 191, 36)));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var dark = ThemeService.IsDarkMode;
        return value is ConversionState state
            ? state switch
            {
                ConversionState.InProgress or ConversionState.Preparing => dark ? ActiveDark : ActiveLight,
                ConversionState.Done => dark ? DoneDark : DoneLight,
                ConversionState.Failed => dark ? FailedDark : FailedLight,
                ConversionState.Canceled => dark ? CanceledDark : CanceledLight,
                _ => dark ? QueuedDark : QueuedLight
            }
            : (dark ? QueuedDark : QueuedLight);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
}

public sealed class StateToSoftBgConverter : IValueConverter
{
    private static readonly SolidColorBrush QueuedLightBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly SolidColorBrush QueuedDarkBg = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
    private static readonly SolidColorBrush ActiveLightBg = Freeze(new SolidColorBrush(Color.FromRgb(239, 246, 255)));
    private static readonly SolidColorBrush ActiveDarkBg = Freeze(new SolidColorBrush(Color.FromRgb(30, 58, 95)));
    private static readonly SolidColorBrush DoneLightBg = Freeze(new SolidColorBrush(Color.FromRgb(236, 253, 245)));
    private static readonly SolidColorBrush DoneDarkBg = Freeze(new SolidColorBrush(Color.FromRgb(6, 78, 59)));
    private static readonly SolidColorBrush FailedLightBg = Freeze(new SolidColorBrush(Color.FromRgb(254, 242, 242)));
    private static readonly SolidColorBrush FailedDarkBg = Freeze(new SolidColorBrush(Color.FromRgb(69, 26, 26)));
    private static readonly SolidColorBrush CanceledLightBg = Freeze(new SolidColorBrush(Color.FromRgb(255, 251, 235)));
    private static readonly SolidColorBrush CanceledDarkBg = Freeze(new SolidColorBrush(Color.FromRgb(69, 43, 9)));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var dark = ThemeService.IsDarkMode;
        return value is ConversionState state
            ? state switch
            {
                ConversionState.InProgress or ConversionState.Preparing => dark ? ActiveDarkBg : ActiveLightBg,
                ConversionState.Done => dark ? DoneDarkBg : DoneLightBg,
                ConversionState.Failed => dark ? FailedDarkBg : FailedLightBg,
                ConversionState.Canceled => dark ? CanceledDarkBg : CanceledLightBg,
                _ => dark ? QueuedDarkBg : QueuedLightBg
            }
            : (dark ? QueuedDarkBg : QueuedLightBg);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
}

/// <summary>
/// File-Type Color Coding aligned with ui-ux-pro-max #118 (PDF orange, Image purple, Audio teal, Video rose).
/// </summary>
public sealed class OutputTypeToBadgeBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush AudioBrush = Freeze(new SolidColorBrush(Color.FromRgb(13, 148, 136)));
    private static readonly SolidColorBrush VideoBrush = Freeze(new SolidColorBrush(Color.FromRgb(219, 39, 119)));
    private static readonly SolidColorBrush ImageBrush = Freeze(new SolidColorBrush(Color.FromRgb(124, 58, 237)));
    private static readonly SolidColorBrush DocBrush = Freeze(new SolidColorBrush(Color.FromRgb(234, 88, 12)));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is OutputType outputType)
        {
            return OutputTypeMetadata.GetCategory(outputType) switch
            {
                OutputCategory.Audio => AudioBrush,
                OutputCategory.Video => VideoBrush,
                OutputCategory.Image => ImageBrush,
                OutputCategory.Document => DocBrush,
                _ => ImageBrush
            };
        }
        return ImageBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
}

public sealed class BoolToVisibilityExConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is true;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility.Visible != Invert;
}

public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var hasText = value is string s && !string.IsNullOrWhiteSpace(s);
        if (Invert) hasText = !hasText;
        return hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class JobActionVisibilityConverter : IValueConverter
{
    public string Mode { get; set; } = "Done";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ConversionState state) return Visibility.Collapsed;

        var visible = Mode switch
        {
            "Done" => state == ConversionState.Done,
            "Cancel" => state is ConversionState.Queued or ConversionState.Preparing or ConversionState.InProgress,
            "Retry" => state is ConversionState.Failed or ConversionState.Canceled,
            _ => false
        };

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
