using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using AllConvert.Core.Services;

namespace AllConvert.App.Services;

/// <summary>
/// Live WPF Localization binding source.
/// Usage in XAML: {Binding [KeyName], Source={x:Static svc:Loc.Instance}}
/// Automatically refreshes every bound XAML element across all open windows on language change.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private Loc()
    {
        LocalizationService.Instance.LanguageChanged += (_, _) =>
        {
            void Raise()
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
            {
                Raise();
            }
            else
            {
                dispatcher.BeginInvoke(Raise);
            }
        };
    }

    public string CurrentLanguage
    {
        get => LocalizationService.Instance.CurrentLanguage;
        set => LocalizationService.Instance.CurrentLanguage = value;
    }

    public string this[string key] => LocalizationService.Instance[key];

    public event PropertyChangedEventHandler? PropertyChanged;
}
