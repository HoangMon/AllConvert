using System.Windows;

namespace AllConvert.App.Services;

public static class ThemeService
{
    private const string LightUri = "pack://application:,,,/AllConvert;component/Themes/LightTheme.xaml";
    private const string DarkUri = "pack://application:,,,/AllConvert;component/Themes/DarkTheme.xaml";

    public static bool IsDarkMode { get; private set; }

    public static void ApplyTheme(bool darkMode)
    {
        IsDarkMode = darkMode;
        var app = Application.Current;
        if (app is null) return;

        var merged = app.Resources.MergedDictionaries;
        var existingTheme = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        var nextDict = new ResourceDictionary
        {
            Source = new Uri(darkMode ? DarkUri : LightUri, UriKind.Absolute)
        };

        if (existingTheme is not null)
        {
            var idx = merged.IndexOf(existingTheme);
            merged[idx] = nextDict;
        }
        else
        {
            merged.Insert(0, nextDict);
        }

        foreach (Window win in app.Windows)
        {
            win.InvalidateVisual();
        }

        ThemeChanged?.Invoke(null, darkMode);
    }

    public static event EventHandler<bool>? ThemeChanged;
}
