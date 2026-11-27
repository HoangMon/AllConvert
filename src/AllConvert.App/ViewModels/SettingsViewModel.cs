using System.Collections.ObjectModel;
using System.IO;
using AllConvert.App.Services;
using AllConvert.Core.Engines;
using AllConvert.Core.Models;
using AllConvert.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AllConvert.App.ViewModels;

public partial class ExtensionSelectionItem : ObservableObject
{
    private readonly Action _onChanged;

    [ObservableProperty]
    private bool _isSelected;

    public ExtensionSelectionItem(string extension, bool isSelected, Action onChanged)
    {
        Extension = extension;
        _isSelected = isSelected;
        _onChanged = onChanged;
    }

    public string Extension { get; }
    public string DisplayLabel => "." + Extension;

    partial void OnIsSelectedChanged(bool value) => _onChanged();
}

public partial class ExtensionCategoryGroup : ObservableObject
{
    public ExtensionCategoryGroup(string categoryName, IEnumerable<ExtensionSelectionItem> items)
    {
        CategoryName = categoryName;
        Items = new ObservableCollection<ExtensionSelectionItem>(items);
    }

    public string CategoryName { get; }
    public ObservableCollection<ExtensionSelectionItem> Items { get; }
    public string LocalizedCategoryName => LocalizationService.Instance[$"Cat_{CategoryName}"];

    public bool? IsAllSelected
    {
        get
        {
            if (Items.Count == 0) return false;
            var selectedCount = Items.Count(x => x.IsSelected);
            if (selectedCount == 0) return false;
            if (selectedCount == Items.Count) return true;
            return null;
        }
        set
        {
            var target = value ?? false;
            foreach (var item in Items)
            {
                item.IsSelected = target;
            }
            OnPropertyChanged();
        }
    }

    public void RefreshHeaderState() => OnPropertyChanged(nameof(IsAllSelected));
    public void RefreshLocalizedCategory() => OnPropertyChanged(nameof(LocalizedCategoryName));
}

public partial class PresetEditorItem : ObservableObject
{
    public PresetEditorItem(ConversionPreset model)
    {
        Model = model;
        RefreshSummary();
    }

    public ConversionPreset Model { get; }

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _folderPath = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private string _validationTooltip = string.Empty;

    public bool HasFolder => !string.IsNullOrWhiteSpace(FolderPath);

    public void RefreshSummary()
    {
        Name = Model.Name;
        FolderPath = Model.FolderPath;
        Summary = Model.GetSummaryDescription();
        HasValidationError = !Model.Validate(out var errors);
        ValidationTooltip = errors.Count > 0 ? string.Join(Environment.NewLine, errors) : string.Empty;
        OnPropertyChanged(nameof(HasFolder));
    }
}

public sealed record OutputTypeOption(OutputType Value, string Label, OutputCategory Category);

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly ExplorerContextMenuService _explorerService;
    private readonly WindowsStartupService _startupService;
    private bool _suppressExtensionSync;
    private bool _isLoadingFromDisk;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private PresetEditorItem? _selectedPresetItem;

    // General App Settings
    [ObservableProperty]
    private string _language = "vi-VN";

    [ObservableProperty]
    private bool _isDarkMode;

    [ObservableProperty]
    private bool _enableCtrlDragWheel = true;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimizedToTray = true;

    [ObservableProperty]
    private string _startupStatusMessage = string.Empty;

    [ObservableProperty]
    private int _maxSimultaneousConversions = 4;

    [ObservableProperty]
    private bool _autoCloseWhenAllSucceeded = true;

    [ObservableProperty]
    private int _autoCloseDelaySeconds = 3;

    [ObservableProperty]
    private HardwareAccelerationMode _hardwareAcceleration = HardwareAccelerationMode.Auto;

    [ObservableProperty]
    private string _customFfmpegPath = string.Empty;

    [ObservableProperty]
    private bool _copyFilesToClipboardAfterConversion;

    // Explorer & FFmpeg live status
    [ObservableProperty]
    private bool _isExplorerRegistered;

    [ObservableProperty]
    private string _explorerStatusMessage = string.Empty;

    [ObservableProperty]
    private string _ffmpegStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _isDownloadingFfmpeg;

    [ObservableProperty]
    private double _ffmpegDownloadProgress;

    [ObservableProperty]
    private string _statusBannerMessage = string.Empty;

    [ObservableProperty]
    private string _templateLivePreview = string.Empty;

    public SettingsViewModel(
        SettingsService settingsService,
        ExplorerContextMenuService explorerService,
        WindowsStartupService? startupService = null,
        int initialTab = 0)
    {
        _settingsService = settingsService;
        _explorerService = explorerService;
        _startupService = startupService ?? new WindowsStartupService();
        _selectedTabIndex = initialTab;

        OutputTypeOptions = Enum.GetValues<OutputType>()
            .Select(t => new OutputTypeOption(t, OutputTypeMetadata.GetDisplayName(t), OutputTypeMetadata.GetCategory(t)))
            .ToList();

        BuildExtensionCatalog();
        LoadFromDisk();
        _ = RefreshSystemStatusAsync();
    }

    public ObservableCollection<PresetEditorItem> Presets { get; } = [];
    public ObservableCollection<ExtensionCategoryGroup> ExtensionGroups { get; } = [];
    public ObservableCollection<string> KnownFolders { get; } = ["", "PDF Tools", "Image Resize", "Video Tools", "Audio Effects"];

    public IReadOnlyList<OutputTypeOption> OutputTypeOptions { get; }
    public IReadOnlyList<OutputType> OutputTypes { get; } = Enum.GetValues<OutputType>();
    public IReadOnlyList<AudioEncodingMode> AudioEncodingModes { get; } = Enum.GetValues<AudioEncodingMode>();
    public IReadOnlyList<AudioChannelMode> AudioChannelModes { get; } = Enum.GetValues<AudioChannelMode>();
    public IReadOnlyList<int> SampleRateOptions { get; } = [0, 22050, 44100, 48000];
    public IReadOnlyList<int> BitrateOptions { get; } = [64, 96, 128, 160, 192, 256, 320];
    public IReadOnlyList<VideoEncodingSpeed> VideoSpeedOptions { get; } = Enum.GetValues<VideoEncodingSpeed>();
    public IReadOnlyList<RotationAngle> RotationOptions { get; } = Enum.GetValues<RotationAngle>();
    public IReadOnlyList<HardwareAccelerationMode> HardwareAccelOptions { get; } = Enum.GetValues<HardwareAccelerationMode>();
    public IReadOnlyList<InputPostConversionAction> PostActionOptions { get; } = Enum.GetValues<InputPostConversionAction>();
    public IReadOnlyList<string> LanguageOptions { get; } = ["vi-VN", "en-US"];
    public IReadOnlyList<PdfPageSizeMode> PdfPageSizeModes { get; } = Enum.GetValues<PdfPageSizeMode>();
    public IReadOnlyList<PdfPageOrientation> PdfOrientations { get; } = Enum.GetValues<PdfPageOrientation>();
    public IReadOnlyList<PdfFitMode> PdfFitModes { get; } = Enum.GetValues<PdfFitMode>();
    public IReadOnlyList<int> PdfMaxImageDimensionOptions { get; } = [0, 1024, 1280, 1600, 2048, 2560];

    public bool HasSelectedPreset => SelectedPresetItem is not null;

    // Dynamic visibility flags for center panel
    public bool ShowAudioCard => SelectedPresetItem is { Model: var m } &&
        OutputTypeMetadata.GetCategory(m.OutputType) is OutputCategory.Audio or OutputCategory.Video &&
        m.OutputType != OutputType.Gif;

    public bool ShowAudioOnlyControls => SelectedPresetItem is { Model: var m } &&
        OutputTypeMetadata.GetCategory(m.OutputType) == OutputCategory.Audio;

    public bool ShowVideoAudioToggle => SelectedPresetItem is { Model: var m } &&
        OutputTypeMetadata.GetCategory(m.OutputType) == OutputCategory.Video &&
        m.OutputType != OutputType.Gif;

    public bool ShowCbrBitrate => SelectedPresetItem?.Model.AudioEncodingMode == AudioEncodingMode.CbrBitrate;
    public bool ShowVbrQuality => SelectedPresetItem?.Model.AudioEncodingMode == AudioEncodingMode.VbrQuality;

    public bool ShowVideoCard => SelectedPresetItem is { Model: var m } &&
        OutputTypeMetadata.GetCategory(m.OutputType) == OutputCategory.Video;

    public bool ShowGifControls => SelectedPresetItem?.Model.OutputType == OutputType.Gif;
    public bool ShowStandardVideoControls => ShowVideoCard && !ShowGifControls;

    public bool ShowImageCard => SelectedPresetItem is { Model: var m } &&
        OutputTypeMetadata.GetCategory(m.OutputType) is OutputCategory.Image or OutputCategory.Document;

    public bool ShowPdfCard => SelectedPresetItem?.Model.OutputType == OutputType.Pdf;
    public bool ShowPdfScalePercent => ShowPdfCard && SelectedPresetItem?.Model.PdfPageSizeMode == PdfPageSizeMode.ScalePercent;
    public bool ShowPdfCustomDimensions => ShowPdfCard && SelectedPresetItem?.Model.PdfPageSizeMode == PdfPageSizeMode.CustomMm;

    public bool ShowIcoSizes => SelectedPresetItem?.Model.OutputType == OutputType.Ico;

    // Bound properties delegating to SelectedPresetItem.Model
    public string PresetName
    {
        get => SelectedPresetItem?.Model.Name ?? string.Empty;
        set
        {
            if (SelectedPresetItem is null || SelectedPresetItem.Model.Name == value) return;
            SelectedPresetItem.Model.Name = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public string PresetFolder
    {
        get => SelectedPresetItem?.Model.FolderPath ?? string.Empty;
        set
        {
            if (SelectedPresetItem is null || SelectedPresetItem.Model.FolderPath == value) return;
            SelectedPresetItem.Model.FolderPath = value?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(SelectedPresetItem.Model.FolderPath) &&
                !KnownFolders.Contains(SelectedPresetItem.Model.FolderPath))
            {
                KnownFolders.Add(SelectedPresetItem.Model.FolderPath);
            }
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public OutputType SelectedOutputType
    {
        get => SelectedPresetItem?.Model.OutputType ?? OutputType.Mp3;
        set
        {
            if (SelectedPresetItem is null || SelectedPresetItem.Model.OutputType == value) return;
            var prevCategory = OutputTypeMetadata.GetCategory(SelectedPresetItem.Model.OutputType);
            SelectedPresetItem.Model.OutputType = value;
            var newCategory = OutputTypeMetadata.GetCategory(value);

            // Auto-populate sensible default compatible input extensions if switching output category
            if (prevCategory != newCategory)
            {
                SelectedPresetItem.Model.InputTypes = [.. OutputTypeMetadata.GetDefaultCompatibleInputs(value)];
                LoadExtensionCheckboxesFromPreset();
            }

            SelectedPresetItem.RefreshSummary();
            NotifyPresetSectionVisibility();
            UpdateTemplatePreview();
            OnPropertyChanged();
        }
    }

    public bool EnableAudio
    {
        get => SelectedPresetItem?.Model.EnableAudio ?? true;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.EnableAudio = value; OnPropertyChanged(); } }
    }

    public AudioEncodingMode AudioEncodingMode
    {
        get => SelectedPresetItem?.Model.AudioEncodingMode ?? AudioEncodingMode.VbrQuality;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.AudioEncodingMode = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowCbrBitrate));
            OnPropertyChanged(nameof(ShowVbrQuality));
        }
    }

    public int AudioQuality
    {
        get => SelectedPresetItem?.Model.AudioQuality ?? 75;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioQuality = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public int AudioBitrateKbps
    {
        get => SelectedPresetItem?.Model.AudioBitrateKbps ?? 192;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioBitrateKbps = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public AudioChannelMode AudioChannels
    {
        get => SelectedPresetItem?.Model.AudioChannels ?? AudioChannelMode.Auto;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioChannels = value; OnPropertyChanged(); } }
    }

    public int AudioSampleRate
    {
        get => SelectedPresetItem?.Model.AudioSampleRate ?? 0;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioSampleRate = value; OnPropertyChanged(); } }
    }

    public double AudioSpeedFactor
    {
        get => SelectedPresetItem?.Model.AudioSpeedFactor ?? 1.0;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioSpeedFactor = Math.Round(value, 2); OnPropertyChanged(); } }
    }

    public double AudioPitchSemitones
    {
        get => SelectedPresetItem?.Model.AudioPitchSemitones ?? 0.0;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.AudioPitchSemitones = Math.Round(value, 1); OnPropertyChanged(); } }
    }

    public int VideoQuality
    {
        get => SelectedPresetItem?.Model.VideoQuality ?? 72;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.VideoQuality = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public VideoEncodingSpeed VideoEncodingSpeed
    {
        get => SelectedPresetItem?.Model.VideoEncodingSpeed ?? VideoEncodingSpeed.Medium;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.VideoEncodingSpeed = value; OnPropertyChanged(); } }
    }

    public int VideoScale
    {
        get => SelectedPresetItem?.Model.VideoScale ?? 100;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.VideoScale = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public RotationAngle VideoRotation
    {
        get => SelectedPresetItem?.Model.VideoRotation ?? RotationAngle.None;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.VideoRotation = value; OnPropertyChanged(); } }
    }

    public int GifFps
    {
        get => SelectedPresetItem?.Model.GifFps ?? 15;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.GifFps = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public bool UseCustomFfmpegArgs
    {
        get => SelectedPresetItem?.Model.UseCustomFfmpegArgs ?? false;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.UseCustomFfmpegArgs = value; OnPropertyChanged(); } }
    }

    public string CustomFfmpegArgs
    {
        get => SelectedPresetItem?.Model.CustomFfmpegArgs ?? string.Empty;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.CustomFfmpegArgs = value; OnPropertyChanged(); } }
    }

    public int ImageQuality
    {
        get => SelectedPresetItem?.Model.ImageQuality ?? 85;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.ImageQuality = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public int ImageScale
    {
        get => SelectedPresetItem?.Model.ImageScale ?? 100;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.ImageScale = value; SelectedPresetItem.RefreshSummary(); OnPropertyChanged(); } }
    }

    public RotationAngle ImageRotation
    {
        get => SelectedPresetItem?.Model.ImageRotation ?? RotationAngle.None;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.ImageRotation = value; OnPropertyChanged(); } }
    }

    public bool Ico16 { get => HasIcoSize(16); set => SetIcoSize(16, value); }
    public bool Ico32 { get => HasIcoSize(32); set => SetIcoSize(32, value); }
    public bool Ico48 { get => HasIcoSize(48); set => SetIcoSize(48, value); }
    public bool Ico64 { get => HasIcoSize(64); set => SetIcoSize(64, value); }
    public bool Ico128 { get => HasIcoSize(128); set => SetIcoSize(128, value); }
    public bool Ico256 { get => HasIcoSize(256); set => SetIcoSize(256, value); }

    // PDF Resize & Compression properties
    public PdfPageSizeMode PdfPageSizeMode
    {
        get => SelectedPresetItem?.Model.PdfPageSizeMode ?? PdfPageSizeMode.ScalePercent;
        set
        {
            if (SelectedPresetItem is null || SelectedPresetItem.Model.PdfPageSizeMode == value) return;
            SelectedPresetItem.Model.PdfPageSizeMode = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowPdfScalePercent));
            OnPropertyChanged(nameof(ShowPdfCustomDimensions));
        }
    }

    public int PdfScalePercent
    {
        get => SelectedPresetItem?.Model.PdfScalePercent ?? 100;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.PdfScalePercent = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public double PdfCustomWidthMm
    {
        get => SelectedPresetItem?.Model.PdfCustomWidthMm ?? 210.0;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.PdfCustomWidthMm = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public double PdfCustomHeightMm
    {
        get => SelectedPresetItem?.Model.PdfCustomHeightMm ?? 297.0;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.PdfCustomHeightMm = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public PdfPageOrientation PdfOrientation
    {
        get => SelectedPresetItem?.Model.PdfOrientation ?? PdfPageOrientation.Auto;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.PdfOrientation = value; OnPropertyChanged(); } }
    }

    public PdfFitMode PdfFitMode
    {
        get => SelectedPresetItem?.Model.PdfFitMode ?? PdfFitMode.FitCenter;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.PdfFitMode = value; OnPropertyChanged(); } }
    }

    public double PdfMarginMm
    {
        get => SelectedPresetItem?.Model.PdfMarginMm ?? 0.0;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.PdfMarginMm = value; OnPropertyChanged(); } }
    }

    public RotationAngle PdfRotation
    {
        get => SelectedPresetItem?.Model.PdfRotation ?? RotationAngle.None;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.PdfRotation = value; OnPropertyChanged(); } }
    }

    public bool PdfCompressImages
    {
        get => SelectedPresetItem?.Model.PdfCompressImages ?? true;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.PdfCompressImages = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public int PdfMaxImageDimension
    {
        get => SelectedPresetItem?.Model.PdfMaxImageDimension ?? 0;
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.PdfMaxImageDimension = value;
            SelectedPresetItem.RefreshSummary();
            OnPropertyChanged();
        }
    }

    public string OutputDestinationTemplate
    {
        get => SelectedPresetItem?.Model.OutputDestinationTemplate ?? "(p)(f)";
        set
        {
            if (SelectedPresetItem is null) return;
            SelectedPresetItem.Model.OutputDestinationTemplate = value;
            SelectedPresetItem.RefreshSummary();
            UpdateTemplatePreview();
            OnPropertyChanged();
        }
    }

    public InputPostConversionAction InputPostConversionAction
    {
        get => SelectedPresetItem?.Model.InputPostConversionAction ?? InputPostConversionAction.None;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.InputPostConversionAction = value; OnPropertyChanged(); } }
    }

    public bool CopyOutputToClipboard
    {
        get => SelectedPresetItem?.Model.CopyOutputToClipboard ?? false;
        set { if (SelectedPresetItem is not null) { SelectedPresetItem.Model.CopyOutputToClipboard = value; OnPropertyChanged(); } }
    }

    partial void OnIsDarkModeChanged(bool value)
    {
        ThemeService.ApplyTheme(value);
        if (!_isLoadingFromDisk)
        {
            var persisted = _settingsService.Load();
            persisted.IsDarkMode = value;
            _settingsService.Save(persisted);
        }
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_isLoadingFromDisk)
        {
            SyncStartupRegistration();
        }
    }

    partial void OnStartMinimizedToTrayChanged(bool value)
    {
        if (!_isLoadingFromDisk && StartWithWindows)
        {
            SyncStartupRegistration();
        }
    }

    private void SyncStartupRegistration()
    {
        var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "AllConvert.exe");
        _startupService.Sync(StartWithWindows, exePath, StartMinimizedToTray);
        var persisted = _settingsService.Load();
        persisted.StartWithWindows = StartWithWindows;
        persisted.StartMinimizedToTray = StartMinimizedToTray;
        _settingsService.Save(persisted);
        RefreshStartupStatusText();
    }

    private void RefreshStartupStatusText()
    {
        var loc = LocalizationService.Instance;
        StartupStatusMessage = _startupService.IsEnabled()
            ? loc["Startup_Active"]
            : loc["Startup_Inactive"];
    }

    partial void OnLanguageChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        LocalizationService.Instance.CurrentLanguage = value;
        foreach (var group in ExtensionGroups)
        {
            group.RefreshLocalizedCategory();
        }
        foreach (var p in Presets)
        {
            p.RefreshSummary();
        }

        if (!_isLoadingFromDisk)
        {
            var persisted = _settingsService.Load();
            persisted.Language = LocalizationService.Instance.CurrentLanguage;
            _settingsService.Save(persisted);
            StatusBannerMessage = LocalizationService.Instance["Msg_LanguageSwitched"];
        }

        _ = RefreshSystemStatusAsync();
    }

    partial void OnSelectedPresetItemChanged(PresetEditorItem? value)
    {
        LoadExtensionCheckboxesFromPreset();
        NotifyAllPresetProperties();
        UpdateTemplatePreview();
    }

    [RelayCommand]
    private void NewPreset()
    {
        var created = new ConversionPreset
        {
            Name = "Custom Preset",
            OutputType = OutputType.Webp,
            InputTypes = [.. OutputTypeMetadata.GetDefaultCompatibleInputs(OutputType.Webp)]
        };
        var item = new PresetEditorItem(created);
        Presets.Insert(0, item);
        SelectedPresetItem = item;
    }

    [RelayCommand]
    private void DuplicatePreset()
    {
        if (SelectedPresetItem is null) return;
        var idx = Presets.IndexOf(SelectedPresetItem);
        var copy = SelectedPresetItem.Model.Clone($"{SelectedPresetItem.Model.Name} (Copy)");
        var item = new PresetEditorItem(copy);
        Presets.Insert(idx + 1, item);
        SelectedPresetItem = item;
    }

    [RelayCommand]
    private void DeletePreset()
    {
        if (SelectedPresetItem is null || Presets.Count <= 1) return;
        var idx = Presets.IndexOf(SelectedPresetItem);
        Presets.Remove(SelectedPresetItem);
        SelectedPresetItem = Presets[Math.Clamp(idx, 0, Presets.Count - 1)];
    }

    [RelayCommand]
    private void MoveUp()
    {
        if (SelectedPresetItem is null) return;
        var idx = Presets.IndexOf(SelectedPresetItem);
        if (idx > 0)
        {
            Presets.Move(idx, idx - 1);
        }
    }

    [RelayCommand]
    private void MoveDown()
    {
        if (SelectedPresetItem is null) return;
        var idx = Presets.IndexOf(SelectedPresetItem);
        if (idx >= 0 && idx < Presets.Count - 1)
        {
            Presets.Move(idx, idx + 1);
        }
    }

    public void MovePresetItem(PresetEditorItem source, PresetEditorItem target)
    {
        var oldIdx = Presets.IndexOf(source);
        var newIdx = Presets.IndexOf(target);
        if (oldIdx >= 0 && newIdx >= 0 && oldIdx != newIdx)
        {
            Presets.Move(oldIdx, newIdx);
            SelectedPresetItem = source;
        }
    }

    [RelayCommand]
    private void ResetAudioEffects()
    {
        AudioSpeedFactor = 1.0;
        AudioPitchSemitones = 0.0;
    }

    [RelayCommand]
    private void SetQuickImageScale(string scaleStr)
    {
        if (int.TryParse(scaleStr, out var s)) ImageScale = s;
    }

    [RelayCommand]
    private void SetQuickVideoScale(string scaleStr)
    {
        if (int.TryParse(scaleStr, out var s)) VideoScale = s;
    }

    [RelayCommand]
    private void SetQuickPdfScale(string scaleStr)
    {
        if (int.TryParse(scaleStr, out var s)) PdfScalePercent = s;
    }

    [RelayCommand]
    private void InsertTemplateToken(string token)
    {
        if (SelectedPresetItem is null) return;
        OutputDestinationTemplate = OutputDestinationTemplate + token;
    }

    [RelayCommand]
    private void SelectDefaultExtensions()
    {
        if (SelectedPresetItem is null) return;
        SelectedPresetItem.Model.InputTypes = [.. OutputTypeMetadata.GetDefaultCompatibleInputs(SelectedPresetItem.Model.OutputType)];
        LoadExtensionCheckboxesFromPreset();
        SelectedPresetItem.RefreshSummary();
    }

    [RelayCommand]
    private void ClearAllExtensions()
    {
        if (SelectedPresetItem is null) return;
        SelectedPresetItem.Model.InputTypes.Clear();
        LoadExtensionCheckboxesFromPreset();
        SelectedPresetItem.RefreshSummary();
    }

    [RelayCommand]
    private void ResetAllToDefaults()
    {
        var defaults = SettingsService.CreateDefaultSettings();
        ApplySettingsModel(defaults);
        StatusBannerMessage = Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
            ? "Đã khôi phục danh sách Preset mặc định (Nhấn 'Lưu cài đặt' để ghi lại)."
            : "Restored default presets (Click 'Save Settings' to persist).";
    }

    [RelayCommand]
    public void SaveAll()
    {
        var model = new AppSettings
        {
            Version = "2.3.0",
            Language = Language,
            IsDarkMode = IsDarkMode,
            EnableCtrlDragWheel = EnableCtrlDragWheel,
            StartWithWindows = StartWithWindows,
            StartMinimizedToTray = StartMinimizedToTray,
            MaxSimultaneousConversions = Math.Clamp(MaxSimultaneousConversions, 1, 16),
            AutoCloseWhenAllSucceeded = AutoCloseWhenAllSucceeded,
            AutoCloseDelaySeconds = Math.Clamp(AutoCloseDelaySeconds, 0, 30),
            HardwareAcceleration = HardwareAcceleration,
            CustomFfmpegPath = CustomFfmpegPath,
            CopyFilesToClipboardAfterConversion = CopyFilesToClipboardAfterConversion,
            Presets = Presets.Select(p => p.Model.Clone()).ToList()
        };

        _settingsService.Save(model);

        var exeForHooks = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "AllConvert.exe");
        _startupService.Sync(model.StartWithWindows, exeForHooks, model.StartMinimizedToTray);
        RefreshStartupStatusText();

        // If Explorer context menu is active, auto-sync the updated presets!
        if (_explorerService.IsRegistered())
        {
            _explorerService.RegisterPresets(model.Presets, exeForHooks);
        }

        StatusBannerMessage = Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
            ? "Đã lưu cài đặt thành công."
            : "Settings saved successfully.";
    }

    [RelayCommand]
    public void RegisterExplorerMenu()
    {
        SaveAll();
        var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "AllConvert.exe");
        var count = _explorerService.RegisterPresets(Presets.Select(p => p.Model), exePath);
        _ = RefreshSystemStatusAsync();
        StatusBannerMessage = Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
            ? $"Đã đăng ký menu chuột phải Windows Explorer cho {count} định dạng file."
            : $"Registered Windows Explorer context menu for {count} file extensions.";
    }

    [RelayCommand]
    public void UnregisterExplorerMenu()
    {
        _explorerService.UnregisterAll();
        _ = RefreshSystemStatusAsync();
        StatusBannerMessage = Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
            ? "Đã gỡ AllConvert khỏi menu chuột phải Windows Explorer."
            : "Removed AllConvert from Windows Explorer context menu.";
    }

    [RelayCommand]
    private async Task DownloadFfmpegAsync()
    {
        if (IsDownloadingFfmpeg) return;
        IsDownloadingFfmpeg = true;
        FfmpegDownloadProgress = 0.01;

        try
        {
            var progress = new Progress<(double Progress, string Message)>(report =>
            {
                FfmpegDownloadProgress = report.Progress;
                FfmpegStatusMessage = report.Message;
            });

            var installedExe = await FfmpegLocator.DownloadAndInstallAsync(progress);
            CustomFfmpegPath = installedExe;
            SaveAll();
            await RefreshSystemStatusAsync();
        }
        catch (Exception ex)
        {
            FfmpegStatusMessage = $"Download error: {ex.Message}";
            DiagnosticsLogger.Instance.Error($"FFmpeg auto-download failed: {ex}");
        }
        finally
        {
            IsDownloadingFfmpeg = false;
        }
    }

    public async Task RefreshSystemStatusAsync()
    {
        RefreshStartupStatusText();
        IsExplorerRegistered = _explorerService.IsRegistered();
        var isVi = Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase);

        ExplorerStatusMessage = IsExplorerRegistered
            ? (isVi ? "Đang hoạt động (HKCU\\Software\\Classes\\SystemFileAssociations)" : "Active in Windows Explorer (Current User, No Admin needed)")
            : (isVi ? "Chưa đăng ký vào Windows Explorer" : "Not registered in Windows Explorer");

        var probeSettings = new AppSettings { CustomFfmpegPath = CustomFfmpegPath };
        var resolved = FfmpegLocator.ResolveFfmpegPath(probeSettings);
        if (!string.IsNullOrEmpty(resolved))
        {
            var ver = await FfmpegLocator.GetVersionFirstLineAsync(resolved);
            FfmpegStatusMessage = $"{ver ?? "FFmpeg detected"}  ({resolved})";
        }
        else
        {
            FfmpegStatusMessage = isVi
                ? "Chưa tìm thấy ffmpeg.exe — Nhấn nút bên dưới để tải tự động cho tính năng Audio/Video."
                : "ffmpeg.exe not found — Click below to auto-download for Audio/Video conversions.";
        }
    }

    public void ExportPresetsToFile(string filePath)
    {
        SettingsService.ExportPresets(filePath, Presets.Select(p => p.Model));
        StatusBannerMessage = LocalizationService.Instance.Format("Msg_ExportSuccess", Presets.Count, Path.GetFileName(filePath));
    }

    public void ImportPresetsFromFile(string filePath)
    {
        var imported = SettingsService.ImportPresets(filePath);
        foreach (var p in imported)
        {
            p.Id = Guid.NewGuid().ToString("N");
            var item = new PresetEditorItem(p);
            Presets.Add(item);
            SelectedPresetItem = item;
        }
        StatusBannerMessage = LocalizationService.Instance.Format("Msg_ImportSuccess", imported.Count, Path.GetFileName(filePath));
    }

    private void LoadFromDisk()
    {
        _isLoadingFromDisk = true;
        try
        {
            var settings = _settingsService.Load();
            ApplySettingsModel(settings);
        }
        finally
        {
            _isLoadingFromDisk = false;
        }
    }

    private void ApplySettingsModel(AppSettings settings)
    {
        Language = settings.Language;
        IsDarkMode = settings.IsDarkMode;
        EnableCtrlDragWheel = settings.EnableCtrlDragWheel;
        StartWithWindows = settings.StartWithWindows || _startupService.IsEnabled();
        StartMinimizedToTray = settings.StartMinimizedToTray;
        MaxSimultaneousConversions = settings.MaxSimultaneousConversions;
        AutoCloseWhenAllSucceeded = settings.AutoCloseWhenAllSucceeded;
        AutoCloseDelaySeconds = settings.AutoCloseDelaySeconds;
        HardwareAcceleration = settings.HardwareAcceleration;
        CustomFfmpegPath = settings.CustomFfmpegPath;
        CopyFilesToClipboardAfterConversion = settings.CopyFilesToClipboardAfterConversion;

        Presets.Clear();
        foreach (var p in settings.Presets)
        {
            var copy = p.Clone();
            copy.Id = p.Id;
            if (!string.IsNullOrWhiteSpace(copy.FolderPath) && !KnownFolders.Contains(copy.FolderPath))
            {
                KnownFolders.Add(copy.FolderPath);
            }
            Presets.Add(new PresetEditorItem(copy));
        }

        SelectedPresetItem = Presets.FirstOrDefault();
    }

    private void BuildExtensionCatalog()
    {
        ExtensionGroups.Clear();
        foreach (var cat in OutputTypeMetadata.GetInputCatalog())
        {
            ExtensionCategoryGroup? group = null;
            var items = cat.Extensions.Select(ext => new ExtensionSelectionItem(ext, false, () =>
            {
                if (_suppressExtensionSync || SelectedPresetItem is null) return;
                SyncExtensionsToPreset();
                group?.RefreshHeaderState();
            })).ToList();

            group = new ExtensionCategoryGroup(cat.CategoryName, items);
            ExtensionGroups.Add(group);
        }
    }

    private void LoadExtensionCheckboxesFromPreset()
    {
        _suppressExtensionSync = true;
        try
        {
            var activeSet = SelectedPresetItem is not null
                ? new HashSet<string>(SelectedPresetItem.Model.InputTypes, StringComparer.OrdinalIgnoreCase)
                : [];

            foreach (var group in ExtensionGroups)
            {
                foreach (var item in group.Items)
                {
                    item.IsSelected = activeSet.Contains(item.Extension);
                }
                group.RefreshHeaderState();
            }
        }
        finally
        {
            _suppressExtensionSync = false;
        }
    }

    private void SyncExtensionsToPreset()
    {
        if (SelectedPresetItem is null) return;
        var selected = ExtensionGroups
            .SelectMany(g => g.Items)
            .Where(i => i.IsSelected)
            .Select(i => i.Extension)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        SelectedPresetItem.Model.InputTypes = selected;
        SelectedPresetItem.RefreshSummary();
    }

    private bool HasIcoSize(int size)
        => SelectedPresetItem?.Model.IcoSizes.Contains(size) ?? false;

    private void SetIcoSize(int size, bool enabled)
    {
        if (SelectedPresetItem is null) return;
        var list = SelectedPresetItem.Model.IcoSizes;
        if (enabled && !list.Contains(size))
        {
            list.Add(size);
            list.Sort();
        }
        else if (!enabled)
        {
            list.Remove(size);
        }
        SelectedPresetItem.RefreshSummary();
        OnPropertyChanged($"Ico{size}");
    }

    private void UpdateTemplatePreview()
    {
        if (SelectedPresetItem is null)
        {
            TemplateLivePreview = string.Empty;
            return;
        }

        var sampleInput = OutputTypeMetadata.GetCategory(SelectedPresetItem.Model.OutputType) switch
        {
            OutputCategory.Audio => @"C:\Music\Artist\Album\Song.wav",
            OutputCategory.Video => @"C:\Videos\Camera\HolidayClip.mov",
            OutputCategory.Document => @"C:\Documents\Reports\Proposal.docx",
            _ => @"C:\Pictures\Photos\Portrait.png"
        };

        var previewOut = OutputPathTemplateEngine.ResolveOutputPath(
            sampleInput,
            SelectedPresetItem.Model.OutputType,
            SelectedPresetItem.Model.OutputDestinationTemplate,
            pageIndex: 1,
            pageCount: 3,
            ensureUnique: false);

        TemplateLivePreview = $"{sampleInput}  →  {previewOut}";
    }

    private void NotifyPresetSectionVisibility()
    {
        OnPropertyChanged(nameof(HasSelectedPreset));
        OnPropertyChanged(nameof(ShowAudioCard));
        OnPropertyChanged(nameof(ShowAudioOnlyControls));
        OnPropertyChanged(nameof(ShowVideoAudioToggle));
        OnPropertyChanged(nameof(ShowCbrBitrate));
        OnPropertyChanged(nameof(ShowVbrQuality));
        OnPropertyChanged(nameof(ShowVideoCard));
        OnPropertyChanged(nameof(ShowGifControls));
        OnPropertyChanged(nameof(ShowStandardVideoControls));
        OnPropertyChanged(nameof(ShowImageCard));
        OnPropertyChanged(nameof(ShowPdfCard));
        OnPropertyChanged(nameof(ShowPdfScalePercent));
        OnPropertyChanged(nameof(ShowPdfCustomDimensions));
        OnPropertyChanged(nameof(ShowIcoSizes));
    }

    private void NotifyAllPresetProperties()
    {
        NotifyPresetSectionVisibility();
        OnPropertyChanged(nameof(PresetName));
        OnPropertyChanged(nameof(PresetFolder));
        OnPropertyChanged(nameof(SelectedOutputType));
        OnPropertyChanged(nameof(EnableAudio));
        OnPropertyChanged(nameof(AudioEncodingMode));
        OnPropertyChanged(nameof(AudioQuality));
        OnPropertyChanged(nameof(AudioBitrateKbps));
        OnPropertyChanged(nameof(AudioChannels));
        OnPropertyChanged(nameof(AudioSampleRate));
        OnPropertyChanged(nameof(AudioSpeedFactor));
        OnPropertyChanged(nameof(AudioPitchSemitones));
        OnPropertyChanged(nameof(VideoQuality));
        OnPropertyChanged(nameof(VideoEncodingSpeed));
        OnPropertyChanged(nameof(VideoScale));
        OnPropertyChanged(nameof(VideoRotation));
        OnPropertyChanged(nameof(GifFps));
        OnPropertyChanged(nameof(UseCustomFfmpegArgs));
        OnPropertyChanged(nameof(CustomFfmpegArgs));
        OnPropertyChanged(nameof(ImageQuality));
        OnPropertyChanged(nameof(ImageScale));
        OnPropertyChanged(nameof(ImageRotation));
        OnPropertyChanged(nameof(Ico16));
        OnPropertyChanged(nameof(Ico32));
        OnPropertyChanged(nameof(Ico48));
        OnPropertyChanged(nameof(Ico64));
        OnPropertyChanged(nameof(Ico128));
        OnPropertyChanged(nameof(Ico256));
        OnPropertyChanged(nameof(PdfPageSizeMode));
        OnPropertyChanged(nameof(PdfScalePercent));
        OnPropertyChanged(nameof(PdfCustomWidthMm));
        OnPropertyChanged(nameof(PdfCustomHeightMm));
        OnPropertyChanged(nameof(PdfOrientation));
        OnPropertyChanged(nameof(PdfFitMode));
        OnPropertyChanged(nameof(PdfMarginMm));
        OnPropertyChanged(nameof(PdfRotation));
        OnPropertyChanged(nameof(PdfCompressImages));
        OnPropertyChanged(nameof(PdfMaxImageDimension));
        OnPropertyChanged(nameof(OutputDestinationTemplate));
        OnPropertyChanged(nameof(InputPostConversionAction));
        OnPropertyChanged(nameof(CopyOutputToClipboard));
    }
}
