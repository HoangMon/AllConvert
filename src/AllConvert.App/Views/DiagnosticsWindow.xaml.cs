using System.Diagnostics;
using System.Text;
using System.Windows;
using AllConvert.Core.Engines;
using AllConvert.Core.Services;

namespace AllConvert.App.Views;

public partial class DiagnosticsWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly ExplorerContextMenuService _explorerService;

    public DiagnosticsWindow(SettingsService settingsService, ExplorerContextMenuService explorerService)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _explorerService = explorerService;

        PopulateSummary();
        PopulateLogs();

        DiagnosticsLogger.Instance.EntryLogged += OnEntryLogged;
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) =>
        {
            DiagnosticsLogger.Instance.EntryLogged -= OnEntryLogged;
            LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        };
    }

    private void OnLanguageChanged(object? sender, string e)
        => Dispatcher.BeginInvoke(PopulateSummary);

    private void PopulateSummary()
    {
        var loc = LocalizationService.Instance;
        var settings = _settingsService.Load();
        var ffmpeg = FfmpegLocator.ResolveFfmpegPath(settings) ?? loc["Diag_NotInstalled"];
        var menuState = _explorerService.IsRegistered() ? loc["Diag_Registered"] : loc["Diag_NotRegistered"];

        var sb = new StringBuilder();
        sb.AppendLine($"{loc["Diag_SettingsXml"]} : {_settingsService.SettingsFilePath}");
        sb.AppendLine($"{loc["Diag_LogFile"]} : {DiagnosticsLogger.Instance.LogFilePath}");
        sb.AppendLine($"{loc["Diag_FfmpegPath"]} : {ffmpeg}");
        sb.AppendLine($"{loc["Diag_ExplorerMenu"]} : {menuState}");
        sb.Append($"{loc["Diag_LoadedPresets"]} : {settings.Presets.Count}  |  .NET {Environment.Version} ({Environment.OSVersion})");
        EnvSummaryText.Text = sb.ToString();
    }

    private void PopulateLogs()
    {
        var lines = DiagnosticsLogger.Instance.GetEntries().Select(e => e.ToString());
        LogTextBox.Text = string.Join(Environment.NewLine, lines);
        LogTextBox.ScrollToEnd();
    }

    private void OnEntryLogged(object? sender, DiagnosticEntry e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            LogTextBox.AppendText((LogTextBox.Text.Length > 0 ? Environment.NewLine : string.Empty) + e);
            LogTextBox.ScrollToEnd();
        });
    }

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        var dir = System.IO.Path.GetDirectoryName(DiagnosticsLogger.Instance.LogFilePath);
        if (!string.IsNullOrEmpty(dir) && System.IO.Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
    }

    private void CopyLogs_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(EnvSummaryText.Text + Environment.NewLine + Environment.NewLine + LogTextBox.Text);
    }

    private void ClearLogs_Click(object sender, RoutedEventArgs e)
    {
        DiagnosticsLogger.Instance.Clear();
        LogTextBox.Clear();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
