using System.IO;
using System.Windows;
using AllConvert.App.ViewModels;
using AllConvert.App.Views;
using AllConvert.Core.Services;
using Microsoft.Win32;

namespace AllConvert.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly SettingsService _settingsService;
    private readonly ExplorerContextMenuService _explorerService;
    private readonly ConversionService _conversionService;
    private readonly WindowsStartupService _startupService;

    public MainWindow(
        MainViewModel viewModel,
        SettingsService settingsService,
        ExplorerContextMenuService explorerService,
        ConversionService conversionService,
        WindowsStartupService? startupService = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settingsService = settingsService;
        _explorerService = explorerService;
        _conversionService = conversionService;
        _startupService = startupService ?? new WindowsStartupService();
        DataContext = _viewModel;

        RefreshHomeDonut(null);
        HomeDonutWheel.SliceInvoked += OnHomeDonutSliceInvoked;
        LocalizationService.Instance.LanguageChanged += (_, _) => Dispatcher.BeginInvoke(() => RefreshHomeDonut(null));

        _viewModel.RequestCloseWindow += (_, _) => Close();
        _viewModel.RequestAddFiles += (_, _) => PromptAddFiles();
        _viewModel.RequestOpenRadialWheel += (_, _) =>
        {
            if (Application.Current is App app)
            {
                app.OpenInteractiveRadialWheel();
            }
        };
        _viewModel.RequestOpenSettingsTab += (_, tabIndex) => OpenSettingsDialog(tabIndex);
        _viewModel.RequestOpenDiagnostics += (_, _) => OpenDiagnosticsDialog();
        _viewModel.RequestOpenHelp += (_, _) => OpenHelpDialog();
    }

    private void RefreshHomeDonut(IReadOnlyList<string>? draggedFiles)
    {
        var settings = _settingsService.Load();
        var faces = DonutProfileSelector.BuildFaces(draggedFiles ?? [], settings.Presets);
        HomeDonutWheel.SetFaces(faces);
    }

    private void OnHomeDonutSliceInvoked(object? sender, DonutSliceDescriptor slice)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = $"{LocalizationService.Instance["AddFiles"]} → {slice.Title}",
            Filter = "All Supported Files|*.*"
        };

        if (dlg.ShowDialog(this) == true && dlg.FileNames.Length > 0)
        {
            _conversionService.EnqueueFiles(dlg.FileNames, slice.Preset);
        }
    }

    private void AddFiles_Click(object sender, RoutedEventArgs e) => PromptAddFiles();

    private void PromptAddFiles()
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = LocalizationService.Instance["AddFiles"],
            Filter = "All Supported Files|*.*"
        };

        if (dlg.ShowDialog(this) == true && dlg.FileNames.Length > 0)
        {
            _viewModel.EnqueueDroppedPaths(dlg.FileNames);
        }
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = LocalizationService.Instance["AddFolder"]
        };

        if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
        {
            _viewModel.EnqueueDroppedPaths([dlg.FolderName]);
        }
    }

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (_viewModel.IsQueueEmpty && e.Data.GetData(DataFormats.FileDrop) is string[] rawPaths && rawPaths.Length > 0)
            {
                var expanded = ExpandDraggedPaths(rawPaths);
                RefreshHomeDonut(expanded);
            }
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (_viewModel.IsQueueEmpty && HomeDonutWheel.IsVisible)
            {
                var pt = e.GetPosition(HomeDonutWheel);
                HomeDonutWheel.UpdatePointerPosition(pt);
            }
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        if (_viewModel.IsQueueEmpty)
        {
            HomeDonutWheel.ClearHover();
            RefreshHomeDonut(null);
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] dropped || dropped.Length == 0)
        {
            return;
        }

        // If dropped directly onto a slice of the embedded Home Donut Wheel, convert using that slice's preset!
        if (_viewModel.IsQueueEmpty && HomeDonutWheel.IsVisible)
        {
            var pt = e.GetPosition(HomeDonutWheel);
            var hit = HomeDonutWheel.UpdatePointerPosition(pt);
            if (hit.Kind == DonutHitKind.Slice && HomeDonutWheel.HoveredSlice is { } targetSlice)
            {
                var files = ExpandDraggedPaths(dropped);
                HomeDonutWheel.ClearHover();
                RefreshHomeDonut(null);
                _conversionService.EnqueueFiles(files, targetSlice.Preset);
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
                return;
            }

            HomeDonutWheel.ClearHover();
            RefreshHomeDonut(null);
        }

        _viewModel.EnqueueDroppedPaths(dropped);
    }

    private static List<string> ExpandDraggedPaths(IEnumerable<string> paths)
    {
        var list = new List<string>();
        foreach (var p in paths)
        {
            if (File.Exists(p))
            {
                list.Add(p);
            }
            else if (Directory.Exists(p))
            {
                list.AddRange(Directory.EnumerateFiles(p, "*.*", SearchOption.TopDirectoryOnly));
            }
        }
        return list;
    }

    public void OpenSettingsFromTray() => OpenSettingsDialog(1);

    private void OpenSettingsDialog(int initialTab)
    {
        var vm = new SettingsViewModel(_settingsService, _explorerService, _startupService, initialTab);
        var win = new SettingsWindow(vm) { Owner = this };
        win.ShowDialog();
        _viewModel.RefreshEnvironmentBadges();
        RefreshHomeDonut(null);
    }

    private void OpenDiagnosticsDialog()
    {
        var win = new DiagnosticsWindow(_settingsService, _explorerService) { Owner = this };
        win.ShowDialog();
    }

    private void OpenHelpDialog()
    {
        var win = new HelpWindow { Owner = this };
        win.ShowDialog();
    }
}
