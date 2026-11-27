using System.Xml.Serialization;
using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

public sealed class SettingsService
{
    private readonly string _settingsFilePath;
    private readonly object _sync = new();
    private AppSettings? _cached;

    public SettingsService(string? customSettingsPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customSettingsPath))
        {
            _settingsFilePath = customSettingsPath;
        }
        else
        {
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AllConvert");
            Directory.CreateDirectory(appData);
            _settingsFilePath = Path.Combine(appData, "Settings.user.xml");
        }
    }

    public string SettingsFilePath => _settingsFilePath;

    public AppSettings Load(bool forceReload = false)
    {
        lock (_sync)
        {
            if (_cached is not null && !forceReload)
            {
                return _cached;
            }

            if (File.Exists(_settingsFilePath))
            {
                try
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using var stream = File.OpenRead(_settingsFilePath);
                    if (serializer.Deserialize(stream) is AppSettings loaded)
                    {
                        if (loaded.Presets.Count == 0)
                        {
                            loaded.Presets = DefaultPresetsFactory.CreateDefaultPresets();
                        }
                        else if (MigratePresetsIfNeeded(loaded))
                        {
                            Save(loaded);
                        }

                        _cached = loaded;
                        return _cached;
                    }
                }
                catch (Exception ex)
                {
                    DiagnosticsLogger.Instance.Error($"Failed to load settings from '{_settingsFilePath}', falling back to defaults: {ex.Message}");
                }
            }

            _cached = CreateDefaultSettings();
            Save(_cached);
            return _cached;
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            var dir = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var serializer = new XmlSerializer(typeof(AppSettings));
            var tempPath = _settingsFilePath + ".tmp";
            using (var stream = File.Create(tempPath))
            {
                serializer.Serialize(stream, settings);
            }

            File.Move(tempPath, _settingsFilePath, overwrite: true);
            _cached = settings;
            SettingsSaved?.Invoke(this, settings);
        }
    }

    public AppSettings ResetToDefaults()
    {
        var defaults = CreateDefaultSettings();
        Save(defaults);
        return defaults;
    }

    public static AppSettings CreateDefaultSettings()
    {
        return new AppSettings
        {
            Version = "2.3.0",
            Language = "vi-VN",
            MaxSimultaneousConversions = Math.Clamp(Environment.ProcessorCount / 2, 2, 8),
            AutoCloseWhenAllSucceeded = true,
            AutoCloseDelaySeconds = 3,
            HardwareAcceleration = HardwareAccelerationMode.Auto,
            Presets = DefaultPresetsFactory.CreateDefaultPresets()
        };
    }

    private static bool MigratePresetsIfNeeded(AppSettings settings)
    {
        var changed = false;

        // Upgrade < 2.3.0: ensure "To Pdf" accepts .pdf and inject "PDF Tools" resize presets
        if (!string.Equals(settings.Version, "2.3.0", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var p in settings.Presets.Where(p => p.OutputType == OutputType.Pdf))
            {
                if (!p.InputTypes.Contains("pdf", StringComparer.OrdinalIgnoreCase))
                {
                    p.InputTypes.Insert(0, "pdf");
                    changed = true;
                }
            }

            var hasPdfTools = settings.Presets.Any(p =>
                string.Equals(p.FolderPath, "PDF Tools", StringComparison.OrdinalIgnoreCase));

            if (!hasPdfTools)
            {
                var insertIdx = settings.Presets.FindIndex(p => p.OutputType == OutputType.Pdf);
                var pdfPresets = DefaultPresetsFactory.CreatePdfToolPresets();
                if (insertIdx >= 0 && insertIdx + 1 <= settings.Presets.Count)
                {
                    settings.Presets.InsertRange(insertIdx + 1, pdfPresets);
                }
                else
                {
                    settings.Presets.AddRange(pdfPresets);
                }
                changed = true;
            }

            settings.Version = "2.3.0";
            changed = true;
        }

        return changed;
    }

    public static void ExportPresets(string filePath, IEnumerable<ConversionPreset> presets)
    {
        var bundle = new PresetBundle
        {
            Presets = presets.Select(p => p.Clone()).ToList()
        };

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var serializer = new XmlSerializer(typeof(PresetBundle));
        using var stream = File.Create(filePath);
        serializer.Serialize(stream, bundle);
    }

    public static List<ConversionPreset> ImportPresets(string filePath)
    {
        using var stream = File.OpenRead(filePath);

        // Support both PresetBundle and single ConversionPreset XML files
        try
        {
            var bundleSerializer = new XmlSerializer(typeof(PresetBundle));
            if (bundleSerializer.Deserialize(stream) is PresetBundle bundle && bundle.Presets.Count > 0)
            {
                return bundle.Presets;
            }
        }
        catch
        {
            stream.Position = 0;
            var singleSerializer = new XmlSerializer(typeof(ConversionPreset));
            if (singleSerializer.Deserialize(stream) is ConversionPreset single)
            {
                return [single];
            }
            throw;
        }

        return [];
    }

    public event EventHandler<AppSettings>? SettingsSaved;
}
