using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;
using AllConvert.App.Services;
using AllConvert.Core.Engines;
using AllConvert.Core.Models;
using AllConvert.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AllConvert.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly ConversionService _conversionService;
    private readonly ExplorerContextMenuService _explorerService;
    private readonly WindowsStartupService _startupService;
    private readonly DispatcherTimer _autoCloseTimer;
    private int _remainingCloseSeconds;
    private bool _launchedFromExplorerBatch;

    [ObservableProperty]
    private ConversionPreset? _selectedPreset;

    [ObservableProperty]
    private double _overallProgress;

    [ObservableProperty]
    private TaskbarItemProgressState _taskbarProgressState = TaskbarItemProgressState.None;

    [ObservableProperty]
    private string _batchSummaryText = string.Empty;

    [ObservableProperty]
    private bool _autoCloseEnabled;

    [ObservableProperty]
    private string _autoCloseCountdownText = string.Empty;

    [ObservableProperty]
    private bool _isExplorerMenuRegistered;

    [ObservableProperty]
    private bool _isFfmpegInstalled;

    [ObservableProperty]
    private string _ffmpegBadgeText = string.Empty;

    [ObservableProperty]
    private string _explorerBadgeText = string.Empty;

    public MainViewModel(
        SettingsService settingsService,
        ConversionService conversionService,
        ExplorerContextMenuService explorerService,
        WindowsStartupService? startupService = null)
    {
        _settingsService = settingsService;
        _conversionService = conversionService;
        _explorerService = explorerService;
        _startupService = startupService ?? new WindowsStartupService();

        var settings = _settingsService.Load();
        LocalizationService.Instance.CurrentLanguage = settings.Language;
        _autoCloseEnabled = settings.AutoCloseWhenAllSucceeded;

        ReloadPresets();
        RefreshEnvironmentBadges();

        _settingsService.SettingsSaved += (_, updated) =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                LocalizationService.Instance.CurrentLanguage = updated.Language;
                ThemeService.ApplyTheme(updated.IsDarkMode);
                OnPropertyChanged(nameof(IsDarkMode));
                _conversionService.UpdateConcurrency(updated.MaxSimultaneousConversions);
                ReloadPresets();
                RefreshEnvironmentBadges();
                NotifyLocalizedTexts();
            });
        };

        ThemeService.ThemeChanged += (_, _) =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                OnPropertyChanged(nameof(IsDarkMode));
            });
        };

        LocalizationService.Instance.LanguageChanged += (_, _) =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                RefreshEnvironmentBadges();
                NotifyLocalizedTexts();
                UpdateProgressMetrics();
            });
        };

        _conversionService.Jobs.CollectionChanged += OnJobsCollectionChanged;
        _conversionService.QueueProgressUpdated += (_, _) => Application.Current?.Dispatcher.Invoke(UpdateProgressMetrics);
        _conversionService.JobCompleted += OnSingleJobCompleted;
        _conversionService.BatchCompleted += (_, _) => Application.Current?.Dispatcher.Invoke(OnBatchCompleted);

        _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _autoCloseTimer.Tick += OnAutoCloseTick;

        UpdateProgressMetrics();
    }

    public ObservableCollection<ConversionJob> Jobs => _conversionService.Jobs;
    public ObservableCollection<ConversionPreset> AvailablePresets { get; } = [];
    public bool IsQueueEmpty => Jobs.Count == 0;

    // Inline Quick PDF Resize bar bindings on MainWindow
    public IReadOnlyList<PdfPageSizeMode> PdfPageSizeModes { get; } = Enum.GetValues<PdfPageSizeMode>();
    public IReadOnlyList<PdfPageOrientation> PdfOrientations { get; } = Enum.GetValues<PdfPageOrientation>();

    public bool IsPdfPresetSelected => SelectedPreset?.OutputType == OutputType.Pdf;
    public bool IsQuickPdfScaleVisible => IsPdfPresetSelected && SelectedPreset?.PdfPageSizeMode == PdfPageSizeMode.ScalePercent;
    public bool IsQuickPdfCustomVisible => IsPdfPresetSelected && SelectedPreset?.PdfPageSizeMode == PdfPageSizeMode.CustomMm;

    public PdfPageSizeMode QuickPdfSizeMode
    {
        get => SelectedPreset?.PdfPageSizeMode ?? PdfPageSizeMode.ScalePercent;
        set
        {
            if (SelectedPreset is null || SelectedPreset.PdfPageSizeMode == value) return;
            SelectedPreset.PdfPageSizeMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsQuickPdfScaleVisible));
            OnPropertyChanged(nameof(IsQuickPdfCustomVisible));
        }
    }

    public int QuickPdfScalePercent
    {
        get => SelectedPreset?.PdfScalePercent ?? 100;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.PdfScalePercent = Math.Clamp(value, 5, 1000);
            OnPropertyChanged();
        }
    }

    public double QuickPdfCustomWidthMm
    {
        get => SelectedPreset?.PdfCustomWidthMm ?? 210.0;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.PdfCustomWidthMm = Math.Max(10.0, value);
            OnPropertyChanged();
        }
    }

    public double QuickPdfCustomHeightMm
    {
        get => SelectedPreset?.PdfCustomHeightMm ?? 297.0;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.PdfCustomHeightMm = Math.Max(10.0, value);
            OnPropertyChanged();
        }
    }

    public PdfPageOrientation QuickPdfOrientation
    {
        get => SelectedPreset?.PdfOrientation ?? PdfPageOrientation.Auto;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.PdfOrientation = value;
            OnPropertyChanged();
        }
    }

    public bool QuickPdfCompressImages
    {
        get => SelectedPreset?.PdfCompressImages ?? true;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.PdfCompressImages = value;
            OnPropertyChanged();
        }
    }

    public int QuickPdfQuality
    {
        get => SelectedPreset?.ImageQuality ?? 85;
        set
        {
            if (SelectedPreset is null) return;
            SelectedPreset.ImageQuality = Math.Clamp(value, 15, 100);
            OnPropertyChanged();
        }
    }

    partial void OnSelectedPresetChanged(ConversionPreset? value)
    {
        OnPropertyChanged(nameof(IsPdfPresetSelected));
        OnPropertyChanged(nameof(IsQuickPdfScaleVisible));
        OnPropertyChanged(nameof(IsQuickPdfCustomVisible));
        OnPropertyChanged(nameof(QuickPdfSizeMode));
        OnPropertyChanged(nameof(QuickPdfScalePercent));
        OnPropertyChanged(nameof(QuickPdfCustomWidthMm));
        OnPropertyChanged(nameof(QuickPdfCustomHeightMm));
        OnPropertyChanged(nameof(QuickPdfOrientation));
        OnPropertyChanged(nameof(QuickPdfCompressImages));
        OnPropertyChanged(nameof(QuickPdfQuality));
    }

    [RelayCommand]
    private void SetQuickPdfScale(string scaleStr)
    {
        if (int.TryParse(scaleStr, out var s))
        {
            QuickPdfSizeMode = PdfPageSizeMode.ScalePercent;
            QuickPdfScalePercent = s;
        }
    }

    // Localized UI properties
    public string WindowTitle => LocalizationService.Instance["AppTitle"];
    public string AddFilesText => LocalizationService.Instance["AddFiles"];
    public string AddFolderText => LocalizationService.Instance["AddFolder"];
    public string PresetLabelText => LocalizationService.Instance["PresetLabel"];
    public string CancelAllText => LocalizationService.Instance["CancelAll"];
    public string ClearFinishedText => LocalizationService.Instance["ClearFinished"];
    public string SettingsBtnText => LocalizationService.Instance["SettingsBtn"];
    public string DiagnosticsBtnText => LocalizationService.Instance["DiagnosticsBtn"];
    public string HelpBtnText => LocalizationService.Instance["HelpBtn"];
    public string DropHintTitleText => LocalizationService.Instance["DropHintTitle"];
    public string DropHintSubtitleText => LocalizationService.Instance["DropHintSubtitle"];
    public string AutoCloseToggleText => LocalizationService.Instance["AutoCloseToggle"];

    public event EventHandler? RequestCloseWindow;
    public event EventHandler? RequestAddFiles;
    public event EventHandler? RequestOpenRadialWheel;
    public event EventHandler<int>? RequestOpenSettingsTab;
    public event EventHandler? RequestOpenDiagnostics;
    public event EventHandler? RequestOpenHelp;

    [RelayCommand]
    private void BrowseAddFiles() => RequestAddFiles?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenRadialWheel() => RequestOpenRadialWheel?.Invoke(this, EventArgs.Empty);

    public void EnqueueFromCliOrIpc(string? presetIdentifier, IReadOnlyList<string> filePaths, bool fromExplorerContext)
    {
        if (fromExplorerContext)
        {
            _launchedFromExplorerBatch = true;
        }

        StopAutoCloseCountdown();

        if (filePaths.Count == 0) return;

        var settings = _settingsService.Load();
        ConversionPreset? preset = null;

        if (!string.IsNullOrWhiteSpace(presetIdentifier))
        {
            preset = settings.Presets.FirstOrDefault(p =>
                string.Equals(p.Id, presetIdentifier, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.Name, presetIdentifier, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.FullDisplayPath, presetIdentifier, StringComparison.OrdinalIgnoreCase));
        }

        preset ??= FindBestPresetForFile(filePaths[0], settings.Presets) ?? SelectedPreset ?? settings.Presets.FirstOrDefault();
        if (preset is null) return;

        SelectedPreset = AvailablePresets.FirstOrDefault(p => p.Id == preset.Id) ?? SelectedPreset;
        _conversionService.EnqueueFiles(filePaths, preset);
    }

    public void EnqueueDroppedPaths(IEnumerable<string> droppedPaths)
    {
        StopAutoCloseCountdown();
        var expandedFiles = new List<string>();

        foreach (var path in droppedPaths)
        {
            if (File.Exists(path))
            {
                expandedFiles.Add(path);
            }
            else if (Directory.Exists(path))
            {
                expandedFiles.AddRange(Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly));
            }
        }

        if (expandedFiles.Count == 0) return;

        var preset = SelectedPreset;
        if (preset is null || !expandedFiles.Any(preset.SupportsExtension))
        {
            var matched = FindBestPresetForFile(expandedFiles[0], AvailablePresets);
            if (matched is not null)
            {
                SelectedPreset = matched;
                preset = matched;
            }
        }

        if (preset is not null)
        {
            _conversionService.EnqueueFiles(expandedFiles, preset);
        }
    }

    [RelayCommand]
    private void CancelJob(ConversionJob? job)
    {
        if (job is not null)
        {
            _conversionService.CancelJob(job);
        }
    }

    [RelayCommand]
    private void RetryJob(ConversionJob? job)
    {
        if (job is not null)
        {
            StopAutoCloseCountdown();
            _conversionService.RetryJob(job);
        }
    }

    [RelayCommand]
    private void OpenOutputFolder(ConversionJob? job)
    {
        if (job is null || string.IsNullOrWhiteSpace(job.OutputFilePath)) return;
        try
        {
            if (File.Exists(job.OutputFilePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{job.OutputFilePath}\"",
                    UseShellExecute = true
                });
            }
            else
            {
                var dir = Path.GetDirectoryName(job.OutputFilePath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
                }
            }
        }
        catch { }
    }

    [RelayCommand]
    private void OpenOutputFile(ConversionJob? job)
    {
        if (job is null || string.IsNullOrWhiteSpace(job.OutputFilePath) || !File.Exists(job.OutputFilePath)) return;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = job.OutputFilePath, UseShellExecute = true });
        }
        catch { }
    }

    [RelayCommand]
    private void CancelAll()
    {
        StopAutoCloseCountdown();
        _conversionService.CancelAll();
    }

    [RelayCommand]
    private void ClearFinished()
    {
        StopAutoCloseCountdown();
        _conversionService.ClearCompleted();
    }

    [RelayCommand]
    private void OpenSettings() => RequestOpenSettingsTab?.Invoke(this, 0);

    [RelayCommand]
    private void OpenSystemSettings() => RequestOpenSettingsTab?.Invoke(this, 1);

    [RelayCommand]
    private void OpenDiagnostics() => RequestOpenDiagnostics?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenHelp() => RequestOpenHelp?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ToggleLanguage()
    {
        var nextLang = LocalizationService.Instance.IsVietnamese ? "en-US" : "vi-VN";
        LocalizationService.Instance.CurrentLanguage = nextLang;
        var currentSettings = _settingsService.Load();
        currentSettings.Language = nextLang;
        _settingsService.Save(currentSettings);
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        var nextDark = !ThemeService.IsDarkMode;
        ThemeService.ApplyTheme(nextDark);
        var currentSettings = _settingsService.Load();
        currentSettings.IsDarkMode = nextDark;
        _settingsService.Save(currentSettings);
        OnPropertyChanged(nameof(IsDarkMode));
    }

    public bool IsDarkMode => ThemeService.IsDarkMode;
    public string CurrentLanguageBadge => LocalizationService.Instance.IsVietnamese ? "VI" : "EN";

    [RelayCommand]
    private void StopAutoCloseCountdown()
    {
        _autoCloseTimer.Stop();
        AutoCloseCountdownText = string.Empty;
    }

    public void RefreshEnvironmentBadges()
    {
        var settings = _settingsService.Load();
        IsExplorerMenuRegistered = _explorerService.IsRegistered();
        var ffmpegPath = FfmpegLocator.ResolveFfmpegPath(settings);
        IsFfmpegInstalled = !string.IsNullOrEmpty(ffmpegPath);

        var isVi = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase);
        ExplorerBadgeText = IsExplorerMenuRegistered
            ? (isVi ? "Đã tích hợp Menu Chuột phải Explorer" : "Explorer Context Menu Active")
            : (isVi ? "Nhấn để bật Menu Chuột phải Explorer" : "Click to enable Explorer Context Menu");

        FfmpegBadgeText = IsFfmpegInstalled
            ? (isVi ? "FFmpeg Sẵn sàng (Audio/Video)" : "FFmpeg Ready (Audio/Video)")
            : (isVi ? "FFmpeg chưa cài (Nhấn để tải 1-click)" : "FFmpeg missing (Click to auto-install)");
    }

    private void ReloadPresets()
    {
        var previousId = SelectedPreset?.Id;
        var settings = _settingsService.Load();
        AvailablePresets.Clear();
        foreach (var preset in settings.Presets)
        {
            AvailablePresets.Add(preset);
        }

        SelectedPreset = AvailablePresets.FirstOrDefault(p => p.Id == previousId)
                         ?? AvailablePresets.FirstOrDefault(p => p.OutputType == OutputType.Png)
                         ?? AvailablePresets.FirstOrDefault();
    }

    private static ConversionPreset? FindBestPresetForFile(string filePath, IEnumerable<ConversionPreset> presets)
    {
        var ext = OutputTypeMetadata.NormalizeExtension(filePath);
        var list = presets.ToList();
        if (ext == "pdf")
        {
            // When dropping a PDF directly, prefer a PDF Resize/Compress preset first
            return list.FirstOrDefault(p => p.OutputType == OutputType.Pdf && p.FolderPath == "PDF Tools")
                   ?? list.FirstOrDefault(p => p.OutputType == OutputType.Pdf && p.SupportsExtension(ext))
                   ?? list.FirstOrDefault(p => p.SupportsExtension(ext));
        }
        return list.FirstOrDefault(p => p.SupportsExtension(ext));
    }

    private void OnJobsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsQueueEmpty));
        UpdateProgressMetrics();
    }

    private void OnSingleJobCompleted(object? sender, ConversionJob job)
    {
        var settings = _settingsService.Load();
        if (!(job.Preset.CopyOutputToClipboard || settings.CopyFilesToClipboardAfterConversion))
        {
            return;
        }

        Application.Current?.Dispatcher.Invoke(() =>
        {
            try
            {
                var doneFiles = Jobs
                    .Where(j => j.State == ConversionState.Done)
                    .SelectMany(j => j.GeneratedFiles)
                    .Where(File.Exists)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (doneFiles.Length > 0)
                {
                    var dropList = new StringCollection();
                    dropList.AddRange(doneFiles);
                    Clipboard.SetFileDropList(dropList);
                }
            }
            catch (Exception ex)
            {
                DiagnosticsLogger.Instance.Warn($"Clipboard copy warning: {ex.Message}");
            }
        });
    }

    private void OnBatchCompleted()
    {
        UpdateProgressMetrics();
        var settings = _settingsService.Load();
        if (!AutoCloseEnabled || !_launchedFromExplorerBatch || Jobs.Count == 0)
        {
            return;
        }

        var allSucceeded = Jobs.All(j => j.State == ConversionState.Done);
        if (!allSucceeded)
        {
            return;
        }

        _remainingCloseSeconds = Math.Clamp(settings.AutoCloseDelaySeconds, 0, 30);
        if (_remainingCloseSeconds <= 0)
        {
            RequestCloseWindow?.Invoke(this, EventArgs.Empty);
            return;
        }

        UpdateCountdownLabel();
        _autoCloseTimer.Start();
    }

    private void OnAutoCloseTick(object? sender, EventArgs e)
    {
        _remainingCloseSeconds--;
        if (_remainingCloseSeconds <= 0)
        {
            _autoCloseTimer.Stop();
            RequestCloseWindow?.Invoke(this, EventArgs.Empty);
            return;
        }
        UpdateCountdownLabel();
    }

    private void UpdateCountdownLabel()
    {
        var isVi = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase);
        AutoCloseCountdownText = isVi
            ? $"Tự động đóng sau {_remainingCloseSeconds}s..."
            : $"Auto-closing in {_remainingCloseSeconds}s...";
    }

    private void UpdateProgressMetrics()
    {
        var total = Jobs.Count;
        if (total == 0)
        {
            OverallProgress = 0;
            TaskbarProgressState = TaskbarItemProgressState.None;
            BatchSummaryText = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
                ? "Sẵn sàng chuyển đổi"
                : "Ready to convert";
            return;
        }

        OverallProgress = _conversionService.OverallProgress;
        var done = Jobs.Count(j => j.State == ConversionState.Done);
        var failed = Jobs.Count(j => j.State == ConversionState.Failed);
        var active = _conversionService.HasActiveJobs;

        if (active)
        {
            TaskbarProgressState = failed > 0 ? TaskbarItemProgressState.Error : TaskbarItemProgressState.Normal;
        }
        else
        {
            TaskbarProgressState = failed > 0 ? TaskbarItemProgressState.Error : TaskbarItemProgressState.None;
        }

        var isVi = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase);
        BatchSummaryText = isVi
            ? $"Hoàn tất {done}/{total} file{(failed > 0 ? $" • {failed} lỗi" : string.Empty)} • {(int)Math.Round(OverallProgress * 100)}%"
            : $"Completed {done}/{total} files{(failed > 0 ? $" • {failed} failed" : string.Empty)} • {(int)Math.Round(OverallProgress * 100)}%";
    }

    private void NotifyLocalizedTexts()
    {
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(CurrentLanguageBadge));
        OnPropertyChanged(nameof(AddFilesText));
        OnPropertyChanged(nameof(AddFolderText));
        OnPropertyChanged(nameof(PresetLabelText));
        OnPropertyChanged(nameof(CancelAllText));
        OnPropertyChanged(nameof(ClearFinishedText));
        OnPropertyChanged(nameof(SettingsBtnText));
        OnPropertyChanged(nameof(DiagnosticsBtnText));
        OnPropertyChanged(nameof(HelpBtnText));
        OnPropertyChanged(nameof(DropHintTitleText));
        OnPropertyChanged(nameof(DropHintSubtitleText));
        OnPropertyChanged(nameof(AutoCloseToggleText));

        // Update queued/completed status labels on existing job items
        foreach (var job in Jobs)
        {
            job.StatusMessage = job.State switch
            {
                ConversionState.Queued => LocalizationService.Instance["Queued"],
                ConversionState.Preparing => LocalizationService.Instance["Preparing"],
                ConversionState.InProgress => LocalizationService.Instance["InProgress"],
                ConversionState.Done => LocalizationService.Instance["Done"],
                ConversionState.Failed => LocalizationService.Instance["Failed"],
                ConversionState.Canceled => LocalizationService.Instance["Canceled"],
                _ => job.StatusMessage
            };
        }
    }
}
