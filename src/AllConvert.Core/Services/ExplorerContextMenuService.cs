using System.Runtime.InteropServices;
using AllConvert.Core.Models;
using Microsoft.Win32;

namespace AllConvert.Core.Services;

/// <summary>
/// Manages per-user (zero-admin) Windows Explorer cascading context menu integration
/// under HKCU\Software\Classes\SystemFileAssociations\.&lt;ext&gt;\shell\AllConvert.
/// </summary>
public sealed class ExplorerContextMenuService
{
    public const string DefaultRootPrefix = @"Software\Classes\SystemFileAssociations";
    public const string VerbKeyName = "AllConvert";

    private readonly string _rootPrefix;
    private readonly string _manifestPath;

    public ExplorerContextMenuService(string? customRegistryRootPrefix = null, string? customManifestPath = null)
    {
        _rootPrefix = string.IsNullOrWhiteSpace(customRegistryRootPrefix)
            ? DefaultRootPrefix
            : customRegistryRootPrefix.Trim('\\');

        if (!string.IsNullOrWhiteSpace(customManifestPath))
        {
            _manifestPath = customManifestPath;
        }
        else
        {
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AllConvert");
            Directory.CreateDirectory(appData);
            _manifestPath = Path.Combine(appData, "RegisteredExtensions.txt");
        }
    }

    public bool IsRegistered()
    {
        if (!OperatingSystem.IsWindows()) return false;

        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(_rootPrefix, writable: false);
            if (root is null) return false;

            foreach (var subName in root.GetSubKeyNames())
            {
                using var verbKey = root.OpenSubKey($@"{subName}\shell\{VerbKeyName}", writable: false);
                if (verbKey is not null)
                {
                    return true;
                }
            }
        }
        catch { }

        return false;
    }

    public int RegisterPresets(IEnumerable<ConversionPreset> presets, string executablePath)
    {
        if (!OperatingSystem.IsWindows()) return 0;

        UnregisterAll(notifyShell: false);

        var presetList = presets.Where(p => !string.IsNullOrWhiteSpace(p.Name) && p.InputTypes.Count > 0).ToList();
        if (presetList.Count == 0)
        {
            return 0;
        }

        // Group presets by normalized input file extension
        var byExtension = new Dictionary<string, List<ConversionPreset>>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in presetList)
        {
            foreach (var rawExt in preset.InputTypes)
            {
                var ext = OutputTypeMetadata.NormalizeExtension(rawExt);
                if (string.IsNullOrEmpty(ext)) continue;

                if (!byExtension.TryGetValue(ext, out var list))
                {
                    list = [];
                    byExtension[ext] = list;
                }

                if (!list.Contains(preset))
                {
                    list.Add(preset);
                }
            }
        }

        var fullExe = Path.GetFullPath(executablePath);
        var registeredDotExts = new List<string>();

        foreach (var (ext, matchingPresets) in byExtension)
        {
            var dotExt = "." + ext;
            var baseMenuKeyPath = $@"{_rootPrefix}\{dotExt}\shell\{VerbKeyName}";

            using var menuKey = Registry.CurrentUser.CreateSubKey(baseMenuKeyPath, writable: true);
            menuKey.SetValue("MUIVerb", "AllConvert");
            menuKey.SetValue("Icon", $"\"{fullExe}\",0");
            menuKey.SetValue("MultiSelectModel", "Player"); // Unlimited file multi-selection (>16 files)
            menuKey.SetValue("SubCommands", string.Empty);

            using var shellKey = menuKey.CreateSubKey("shell", writable: true);

            // Top quick-access item: Open Radial Donut Wheel right at cursor!
            using (var wheelItem = shellKey.CreateSubKey("000_RadialWheel", writable: true))
            {
                var wheelLabel = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
                    ? "Vòng xoay chuyển nhanh (Radial Wheel)..."
                    : "Quick Radial Wheel...";
                wheelItem.SetValue("MUIVerb", wheelLabel);
                wheelItem.SetValue("Icon", $"\"{fullExe}\",0");
                wheelItem.SetValue("MultiSelectModel", "Player");
                wheelItem.SetValue("CommandFlags", 0x40, RegistryValueKind.DWord); // ECF_SEPARATORAFTER

                using var wheelCmd = wheelItem.CreateSubKey("command", writable: true);
                wheelCmd.SetValue(null, $"\"{fullExe}\" --wheel \"%1\"");
            }

            WritePresetHierarchy(shellKey, matchingPresets, fullExe);

            // Add separator + quick Settings item at the bottom of the context menu
            using var settingsItem = shellKey.CreateSubKey("999_Settings", writable: true);
            var settingsLabel = LocalizationService.Instance.CurrentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
                ? "Cấu hình AllConvert..."
                : "Configure AllConvert...";
            settingsItem.SetValue("MUIVerb", settingsLabel);
            settingsItem.SetValue("Icon", $"\"{fullExe}\",0");
            settingsItem.SetValue("CommandFlags", 0x20, RegistryValueKind.DWord); // ECF_SEPARATORBEFORE

            using var settingsCmd = settingsItem.CreateSubKey("command", writable: true);
            settingsCmd.SetValue(null, $"\"{fullExe}\" --settings");

            registeredDotExts.Add(dotExt);
        }

        try
        {
            var manifestDir = Path.GetDirectoryName(_manifestPath);
            if (!string.IsNullOrEmpty(manifestDir)) Directory.CreateDirectory(manifestDir);
            File.WriteAllLines(_manifestPath, registeredDotExts);
        }
        catch { }

        NotifyExplorerAssociationChanged();
        DiagnosticsLogger.Instance.Info($"Registered Explorer context menu for {registeredDotExts.Count} file extensions.");
        return registeredDotExts.Count;
    }

    public void UnregisterAll(bool notifyShell = true)
    {
        if (!OperatingSystem.IsWindows()) return;

        var knownExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(_manifestPath))
        {
            try
            {
                foreach (var line in File.ReadAllLines(_manifestPath))
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        knownExts.Add(line.Trim());
                    }
                }
            }
            catch { }
        }

        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(_rootPrefix, writable: true);
            if (root is not null)
            {
                foreach (var sub in root.GetSubKeyNames())
                {
                    knownExts.Add(sub);
                }

                foreach (var dotExt in knownExts)
                {
                    try
                    {
                        root.DeleteSubKeyTree($@"{dotExt}\shell\{VerbKeyName}", throwOnMissingSubKey: false);
                    }
                    catch { }
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Instance.Warn($"Error cleaning Explorer registry keys: {ex.Message}");
        }

        if (File.Exists(_manifestPath))
        {
            try { File.Delete(_manifestPath); } catch { }
        }

        if (notifyShell)
        {
            NotifyExplorerAssociationChanged();
            DiagnosticsLogger.Instance.Info("Unregistered AllConvert from Windows Explorer context menu.");
        }
    }

    private static void WritePresetHierarchy(RegistryKey parentShellKey, List<ConversionPreset> presets, string fullExe)
    {
        var orderIndex = 1;
        var createdFolders = new Dictionary<string, (RegistryKey ShellKey, int NextChildIndex)>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var preset in presets)
            {
                var folder = preset.FolderPath?.Trim(' ', '/', '\\') ?? string.Empty;
                if (string.IsNullOrEmpty(folder))
                {
                    var keyName = $"{orderIndex:D3}_{SanitizeKeyName(preset.Name)}";
                    orderIndex++;
                    WriteSinglePresetVerb(parentShellKey, keyName, preset, fullExe);
                }
                else
                {
                    // Support top-level or nested slash-separated folder names
                    var topFolder = folder.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)[0];
                    if (!createdFolders.TryGetValue(topFolder, out var folderEntry))
                    {
                        var folderKeyName = $"{orderIndex:D3}_Folder_{SanitizeKeyName(topFolder)}";
                        orderIndex++;

                        using var folderVerbKey = parentShellKey.CreateSubKey(folderKeyName, writable: true);
                        folderVerbKey.SetValue("MUIVerb", topFolder);
                        folderVerbKey.SetValue("SubCommands", string.Empty);
                        var nestedShell = folderVerbKey.CreateSubKey("shell", writable: true);
                        folderEntry = (nestedShell, 1);
                    }

                    var childKeyName = $"{folderEntry.NextChildIndex:D3}_{SanitizeKeyName(preset.Name)}";
                    WriteSinglePresetVerb(folderEntry.ShellKey, childKeyName, preset, fullExe);
                    createdFolders[topFolder] = (folderEntry.ShellKey, folderEntry.NextChildIndex + 1);
                }
            }
        }
        finally
        {
            foreach (var (shellKey, _) in createdFolders.Values)
            {
                shellKey.Dispose();
            }
        }
    }

    private static void WriteSinglePresetVerb(RegistryKey shellKey, string keyName, ConversionPreset preset, string fullExe)
    {
        using var itemKey = shellKey.CreateSubKey(keyName, writable: true);
        itemKey.SetValue("MUIVerb", preset.Name);
        itemKey.SetValue("Icon", $"\"{fullExe}\",0");
        itemKey.SetValue("MultiSelectModel", "Player");

        using var cmdKey = itemKey.CreateSubKey("command", writable: true);
        cmdKey.SetValue(null, $"\"{fullExe}\" --convert --preset \"{preset.Id}\" \"%1\"");
    }

    private static string SanitizeKeyName(string name)
    {
        var chars = name.Where(c => char.IsLetterOrDigit(c) || c is '_' or '-' or ' ').ToArray();
        var cleaned = new string(chars).Trim().Replace(' ', '_');
        return string.IsNullOrEmpty(cleaned) ? "Preset" : cleaned;
    }

    private static void NotifyExplorerAssociationChanged()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            // SHCNE_ASSOCCHANGED = 0x08000000, SHCNF_IDLIST = 0x0000
            SHChangeNotify(0x08000000, 0x0000, nint.Zero, nint.Zero);
        }
        catch { }
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, nint dwItem1, nint dwItem2);
}
