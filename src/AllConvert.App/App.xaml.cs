using System.Windows;
using System.Windows.Threading;
using AllConvert.App.Services;
using AllConvert.App.ViewModels;
using AllConvert.App.Views;
using AllConvert.Core.Services;

namespace AllConvert.App;

public partial class App : Application
{
    private IpcBatchService? _ipcService;
    private GlobalDragTriggerService? _dragTriggerService;
    private TrayIconService? _trayIconService;
    private RadialDonutWindow? _activeDonutWindow;
    private bool _isBackgroundTraySession;
    private bool _explicitExitRequested;

    public SettingsService SettingsService { get; } = new();
    public ExplorerContextMenuService ExplorerService { get; } = new();
    public WindowsStartupService StartupService { get; } = new();
    public ConversionService? ConversionService { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var parsed = CliParser.Parse(e.Args);
        var settings = SettingsService.Load();
        LocalizationService.Instance.CurrentLanguage = settings.Language;
        ThemeService.ApplyTheme(settings.IsDarkMode);

        // Headless Explorer Context Menu Registration CLI modes
        if (parsed.Mode == LaunchMode.RegisterContextMenu)
        {
            var exePath = Environment.ProcessPath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "AllConvert.exe");
            ExplorerService.RegisterPresets(settings.Presets, exePath);
            Shutdown(0);
            return;
        }

        if (parsed.Mode == LaunchMode.UnregisterContextMenu)
        {
            ExplorerService.UnregisterAll();
            Shutdown(0);
            return;
        }

        // Direct Settings launch (--settings from Explorer context menu)
        if (parsed.Mode == LaunchMode.OpenSettings)
        {
            var settingsVm = new SettingsViewModel(SettingsService, ExplorerService, StartupService, initialTab: 0);
            var settingsWin = new SettingsWindow(settingsVm);
            MainWindow = settingsWin;
            settingsWin.Show();
            return;
        }

        _ipcService = new IpcBatchService();

        // Single-instance check for --startup (avoid duplicate background instances)
        if (parsed.Mode == LaunchMode.StartupBackground)
        {
            var alreadyRunning = await _ipcService.TryForwardToPrimaryAsync(
                new BatchConversionMessage("@ping", []));
            if (alreadyRunning)
            {
                _ipcService.Dispose();
                Shutdown(0);
                return;
            }
        }

        // Multi-file Explorer batching (both --convert and --wheel)
        if ((parsed.Mode == LaunchMode.ConvertFiles || parsed.Mode == LaunchMode.OpenRadialWheel) && parsed.FilePaths.Count > 0)
        {
            var presetToken = parsed.Mode == LaunchMode.OpenRadialWheel ? "@wheel" : parsed.PresetIdentifier;
            var forwarded = await _ipcService.TryForwardToPrimaryAsync(
                new BatchConversionMessage(presetToken, [.. parsed.FilePaths]));

            if (forwarded)
            {
                _ipcService.Dispose();
                Shutdown(0);
                return;
            }
        }

        ConversionService = new ConversionService(SettingsService, action =>
        {
            if (Dispatcher.CheckAccess()) action();
            else Dispatcher.BeginInvoke(action);
        });

        // Standalone lightweight Radial Wheel popup (--wheel from Explorer context menu when app wasn't open)
        if (parsed.Mode == LaunchMode.OpenRadialWheel)
        {
            var (cx, cy) = GlobalDragTriggerService.GetCurrentCursorScreenPixels();
            var wheelWin = new RadialDonutWindow(
                SettingsService,
                ConversionService,
                initialFiles: parsed.FilePaths,
                nonActivatingDragMode: false,
                shutdownAppOnClose: true);
            MainWindow = wheelWin;
            wheelWin.ShowAtScreenPixels(cx, cy);
            return;
        }

        _isBackgroundTraySession = parsed.Mode == LaunchMode.StartupBackground && settings.StartMinimizedToTray;
        if (_isBackgroundTraySession)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        var mainVm = new MainViewModel(SettingsService, ConversionService, ExplorerService, StartupService);
        var mainWin = new MainWindow(mainVm, SettingsService, ExplorerService, ConversionService, StartupService);
        MainWindow = mainWin;

        if (_isBackgroundTraySession)
        {
            mainWin.Closing += (_, args) =>
            {
                if (!_explicitExitRequested)
                {
                    args.Cancel = true;
                    mainWin.Hide();
                }
            };
        }

        // System Tray icon (allows instant access to MainWindow, Radial Wheel, Settings & Exit)
        _trayIconService = new TrayIconService();
        _trayIconService.OpenMainRequested += (_, _) => Dispatcher.Invoke(() => BringMainWindowToFront(mainWin));
        _trayIconService.OpenWheelRequested += (_, _) => Dispatcher.Invoke(() => OpenInteractiveRadialWheel());
        _trayIconService.OpenSettingsRequested += (_, _) => Dispatcher.Invoke(() =>
        {
            BringMainWindowToFront(mainWin);
            mainWin.OpenSettingsFromTray();
        });
        _trayIconService.ExitRequested += (_, _) => Dispatcher.Invoke(() =>
        {
            _explicitExitRequested = true;
            Shutdown(0);
        });

        // Wire global Ctrl + Drag Radial Donut trigger (KnifeLemon/Filee workflow)
        _dragTriggerService = new GlobalDragTriggerService(SettingsService);
        _dragTriggerService.CtrlDragDetected += (_, pos) =>
        {
            Dispatcher.Invoke(() => OpenOverlayDonutForDrag(pos.ScreenX, pos.ScreenY));
        };
        _dragTriggerService.EscapePressedDuringDrag += (_, _) =>
        {
            Dispatcher.Invoke(() => _activeDonutWindow?.SafeClose());
        };
        _dragTriggerService.TabPressedDuringDrag += (_, _) =>
        {
            Dispatcher.Invoke(() => _activeDonutWindow?.FlipDonutFace());
        };
        _dragTriggerService.DragMouseReleased += async (_, _) =>
        {
            await Task.Delay(140);
            Dispatcher.Invoke(() =>
            {
                if (_activeDonutWindow is { DropHandled: false })
                {
                    _activeDonutWindow.SafeClose();
                }
            });
        };
        _dragTriggerService.Start();

        _ipcService.BatchReceived += (_, batch) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (string.Equals(batch.PresetIdentifier, "@ping", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (string.Equals(batch.PresetIdentifier, "@wheel", StringComparison.OrdinalIgnoreCase))
                {
                    OpenInteractiveRadialWheel(batch.FilePaths);
                    return;
                }

                BringMainWindowToFront(mainWin);
                mainVm.EnqueueFromCliOrIpc(batch.PresetIdentifier, batch.FilePaths, fromExplorerContext: true);
            });
        };
        _ipcService.StartServer();

        if (!_isBackgroundTraySession)
        {
            mainWin.Show();
        }
        else
        {
            DiagnosticsLogger.Instance.Info("Started AllConvert in Windows startup background tray mode (--startup).");
        }

        if (parsed.FilePaths.Count > 0)
        {
            if (_isBackgroundTraySession)
            {
                BringMainWindowToFront(mainWin);
            }
            mainVm.EnqueueFromCliOrIpc(
                parsed.PresetIdentifier,
                parsed.FilePaths,
                fromExplorerContext: parsed.Mode == LaunchMode.ConvertFiles);
        }
    }

    private static void BringMainWindowToFront(Window win)
    {
        if (!win.IsVisible)
        {
            win.Show();
        }
        if (win.WindowState == WindowState.Minimized)
        {
            win.WindowState = WindowState.Normal;
        }
        win.Activate();
    }

    public void OpenInteractiveRadialWheel(IReadOnlyList<string>? files = null)
    {
        if (ConversionService is null) return;
        _activeDonutWindow?.SafeClose();

        var (cx, cy) = GlobalDragTriggerService.GetCurrentCursorScreenPixels();
        _activeDonutWindow = new RadialDonutWindow(
            SettingsService,
            ConversionService,
            initialFiles: files,
            nonActivatingDragMode: false,
            shutdownAppOnClose: false);
        _activeDonutWindow.Closed += (_, _) => _activeDonutWindow = null;
        _activeDonutWindow.ShowAtScreenPixels(cx, cy);
    }

    private void OpenOverlayDonutForDrag(int screenX, int screenY)
    {
        if (ConversionService is null || _activeDonutWindow is not null) return;

        _activeDonutWindow = new RadialDonutWindow(
            SettingsService,
            ConversionService,
            initialFiles: null,
            nonActivatingDragMode: true,
            shutdownAppOnClose: false);

        _activeDonutWindow.Closed += (_, _) =>
        {
            _dragTriggerService?.NotifyOverlayClosed();
            _activeDonutWindow = null;
        };

        _dragTriggerService?.NotifyOverlayOpenedForDrag();
        _activeDonutWindow.ShowAtScreenPixels(screenX, screenY);
    }

    private void App_OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        DiagnosticsLogger.Instance.Error($"Unhandled UI exception: {e.Exception}");
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIconService?.Dispose();
        _dragTriggerService?.Dispose();
        _ipcService?.Dispose();
        base.OnExit(e);
    }
}
