using System.IO;
using System.Windows;
using AllConvert.Core.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace AllConvert.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _openMainItem;
    private readonly Forms.ToolStripMenuItem _openWheelItem;
    private readonly Forms.ToolStripMenuItem _openSettingsItem;
    private readonly Forms.ToolStripMenuItem _exitItem;

    public TrayIconService()
    {
        _openMainItem = new Forms.ToolStripMenuItem();
        _openWheelItem = new Forms.ToolStripMenuItem();
        _openSettingsItem = new Forms.ToolStripMenuItem();
        _exitItem = new Forms.ToolStripMenuItem();

        _openMainItem.Click += (_, _) => OpenMainRequested?.Invoke(this, EventArgs.Empty);
        _openWheelItem.Click += (_, _) => OpenWheelRequested?.Invoke(this, EventArgs.Empty);
        _openSettingsItem.Click += (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
        _exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange(
        [
            _openMainItem,
            _openWheelItem,
            new Forms.ToolStripSeparator(),
            _openSettingsItem,
            new Forms.ToolStripSeparator(),
            _exitItem
        ]);

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "AllConvert",
            Icon = LoadAppIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => OpenMainRequested?.Invoke(this, EventArgs.Empty);

        RefreshLocalizedTexts();
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, string e)
    {
        Application.Current?.Dispatcher.BeginInvoke(RefreshLocalizedTexts);
    }

    private void RefreshLocalizedTexts()
    {
        var loc = LocalizationService.Instance;
        _openMainItem.Text = loc["Tray_OpenMain"];
        _openWheelItem.Text = loc["Tray_OpenWheel"];
        _openSettingsItem.Text = loc["Tray_OpenSettings"];
        _exitItem.Text = loc["Tray_Exit"];
    }

    private static Drawing.Icon LoadAppIcon()
    {
        try
        {
            var streamInfo = Application.GetResourceStream(new Uri("pack://application:,,,/AllConvert;component/Assets/AppIcon.ico", UriKind.Absolute));
            if (streamInfo?.Stream is not null)
            {
                return new Drawing.Icon(streamInfo.Stream);
            }
        }
        catch { }

        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null) return extracted;
            }
        }
        catch { }

        return Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    public event EventHandler? OpenMainRequested;
    public event EventHandler? OpenWheelRequested;
    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? ExitRequested;
}
