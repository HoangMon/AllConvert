using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using AllConvert.Core.Models;
using AllConvert.Core.Services;
using Microsoft.Win32;

namespace AllConvert.App.Views;

/// <summary>
/// Cursor-centered non-activating Radial Donut overlay window.
/// Supports both global Explorer Ctrl+Drag drop mode (WS_EX_NOACTIVATE so Explorer's drag continues seamlessly)
/// and interactive click/keyboard mode (--wheel or Header Radial Wheel button).
/// </summary>
public partial class RadialDonutWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    private readonly SettingsService _settingsService;
    private readonly ConversionService _conversionService;
    private readonly bool _nonActivatingDragMode;
    private readonly bool _shutdownAppOnClose;

    private List<string> _loadedFiles = [];
    private bool _dropHandled;
    private bool _conversionRunning;

    public RadialDonutWindow(
        SettingsService settingsService,
        ConversionService conversionService,
        IReadOnlyList<string>? initialFiles = null,
        bool nonActivatingDragMode = false,
        bool shutdownAppOnClose = false)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _conversionService = conversionService;
        _nonActivatingDragMode = nonActivatingDragMode;
        _shutdownAppOnClose = shutdownAppOnClose;
        ShowActivated = !nonActivatingDragMode;

        if (initialFiles is { Count: > 0 })
        {
            _loadedFiles = ExpandPaths(initialFiles);
        }

        RefreshSlices();

        DonutWheel.SliceInvoked += OnSliceInvoked;
        DonutWheel.DismissRequested += (_, _) => SafeClose();
    }

    public bool DropHandled => _dropHandled;

    public void ShowAtScreenPixels(int physicalX, int physicalY)
    {
        // First show off-screen or compute DPI transform to center accurately on PerMonitorV2 displays
        Show();

        var source = PresentationSource.FromVisual(this);
        var transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var dipPt = transform.Transform(new Point(physicalX, physicalY));

        var workArea = SystemParameters.WorkArea;
        var left = dipPt.X - Width * 0.5;
        var top = dipPt.Y - Height * 0.5;

        // Keep entire Donut wheel visible inside screen bounds
        Left = Math.Clamp(left, workArea.Left + 8, Math.Max(workArea.Left + 8, workArea.Right - Width - 8));
        Top = Math.Clamp(top, workArea.Top + 8, Math.Max(workArea.Top + 8, workArea.Bottom - Height - 8));

        if (!_nonActivatingDragMode)
        {
            Activate();
            DonutWheel.Focus();
        }
    }

    public void FlipDonutFace() => DonutWheel.FlipFace();

    public void SafeClose()
    {
        if (_conversionRunning) return;
        try { Close(); } catch { }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (_nonActivatingDragMode && OperatingSystem.IsWindows())
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_shutdownAppOnClose)
        {
            Application.Current?.Shutdown(0);
        }
    }

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] rawPaths && rawPaths.Length > 0)
            {
                var expanded = ExpandPaths(rawPaths);
                if (!SequenceEqualsIgnoreCase(_loadedFiles, expanded))
                {
                    _loadedFiles = expanded;
                    RefreshSlices();
                }
            }
            e.Effects = DragDropEffects.Copy; // Never Move so Explorer never deletes source files
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var pt = e.GetPosition(DonutWheel);
        var hit = DonutWheel.UpdatePointerPosition(pt);
        e.Effects = hit.Kind == DonutHitKind.Slice ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        DonutWheel.ClearHover();
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var pt = e.GetPosition(DonutWheel);
        DonutWheel.UpdatePointerPosition(pt);
        var targetSlice = DonutWheel.HoveredSlice;

        if (targetSlice is null)
        {
            SafeClose();
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is string[] rawPaths && rawPaths.Length > 0)
        {
            _loadedFiles = ExpandPaths(rawPaths);
        }

        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        _dropHandled = true;

        await ExecuteSliceConversionAsync(targetSlice);
    }

    private async void OnSliceInvoked(object? sender, DonutSliceDescriptor slice)
    {
        if (_conversionRunning) return;

        if (_loadedFiles.Count == 0)
        {
            var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Title = $"{LocalizationService.Instance["AddFiles"]} → {slice.Title}",
                Filter = "All Supported Files|*.*"
            };

            if (dlg.ShowDialog(this) != true || dlg.FileNames.Length == 0)
            {
                return;
            }

            _loadedFiles = [.. dlg.FileNames];
        }

        _dropHandled = true;
        await ExecuteSliceConversionAsync(slice);
    }

    private async Task ExecuteSliceConversionAsync(DonutSliceDescriptor slice)
    {
        if (_loadedFiles.Count == 0)
        {
            SafeClose();
            return;
        }

        _conversionRunning = true;
        DonutWheel.SetProgressState(0.05, slice.Title);

        var createdJobs = _conversionService.EnqueueFiles(_loadedFiles, slice.Preset);
        if (createdJobs.Count == 0)
        {
            _conversionRunning = false;
            SafeClose();
            return;
        }

        void OnJobPropChanged(object? s, PropertyChangedEventArgs args)
        {
            Dispatcher.BeginInvoke(() =>
            {
                var avg = createdJobs.Average(j => j.State is ConversionState.Done or ConversionState.Failed or ConversionState.Canceled ? 1.0 : j.Progress);
                DonutWheel.SetProgressState(avg, slice.Title);
            });
        }

        foreach (var j in createdJobs)
        {
            j.PropertyChanged += OnJobPropChanged;
        }

        try
        {
            while (createdJobs.Any(j => j.State is ConversionState.Queued or ConversionState.Preparing or ConversionState.InProgress))
            {
                await Task.Delay(50);
            }

            var anyFailed = createdJobs.Any(j => j.State == ConversionState.Failed);
            DonutWheel.SetProgressState(
                1.0,
                anyFailed ? LocalizationService.Instance["Failed"] : slice.Title,
                completed: !anyFailed);

            await Task.Delay(anyFailed ? 1400 : 750);
        }
        finally
        {
            foreach (var j in createdJobs)
            {
                j.PropertyChanged -= OnJobPropChanged;
            }
            _conversionRunning = false;
        }

        SafeClose();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if (!_nonActivatingDragMode && !_conversionRunning && !_dropHandled)
        {
            // Keep open if file dialog is currently shown as child
            if (OwnedWindows.Count == 0)
            {
                SafeClose();
            }
        }
    }

    private void RefreshSlices()
    {
        var settings = _settingsService.Load();
        var faces = DonutProfileSelector.BuildFaces(_loadedFiles, settings.Presets);
        DonutWheel.SetFaces(faces);
    }

    private static List<string> ExpandPaths(IEnumerable<string> paths)
    {
        var result = new List<string>();
        foreach (var p in paths)
        {
            if (File.Exists(p))
            {
                result.Add(p);
            }
            else if (Directory.Exists(p))
            {
                result.AddRange(Directory.EnumerateFiles(p, "*.*", SearchOption.TopDirectoryOnly));
            }
        }
        return result;
    }

    private static bool SequenceEqualsIgnoreCase(List<string> a, List<string> b)
        => a.Count == b.Count && a.Zip(b).All(pair => string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);
}
