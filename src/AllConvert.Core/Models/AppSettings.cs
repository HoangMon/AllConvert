using System.Xml.Serialization;

namespace AllConvert.Core.Models;

[XmlRoot("AllConvertSettings")]
public sealed class AppSettings
{
    public string Version { get; set; } = "2.3.0";
    public string Language { get; set; } = "vi-VN";
    public bool IsDarkMode { get; set; } = false;
    public bool EnableCtrlDragWheel { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = true;
    public int MaxSimultaneousConversions { get; set; } = 4;
    public bool AutoCloseWhenAllSucceeded { get; set; } = true;
    public int AutoCloseDelaySeconds { get; set; } = 3;
    public HardwareAccelerationMode HardwareAcceleration { get; set; } = HardwareAccelerationMode.Auto;
    public string CustomFfmpegPath { get; set; } = string.Empty;
    public bool CopyFilesToClipboardAfterConversion { get; set; } = false;

    [XmlArray("Presets")]
    [XmlArrayItem("ConversionPreset")]
    public List<ConversionPreset> Presets { get; set; } = [];

    public AppSettings Clone()
    {
        return new AppSettings
        {
            Version = Version,
            Language = Language,
            IsDarkMode = IsDarkMode,
            EnableCtrlDragWheel = EnableCtrlDragWheel,
            StartWithWindows = StartWithWindows,
            StartMinimizedToTray = StartMinimizedToTray,
            MaxSimultaneousConversions = MaxSimultaneousConversions,
            AutoCloseWhenAllSucceeded = AutoCloseWhenAllSucceeded,
            AutoCloseDelaySeconds = AutoCloseDelaySeconds,
            HardwareAcceleration = HardwareAcceleration,
            CustomFfmpegPath = CustomFfmpegPath,
            CopyFilesToClipboardAfterConversion = CopyFilesToClipboardAfterConversion,
            Presets = Presets.Select(p => p.Clone()).ToList()
        };
    }
}
