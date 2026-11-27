using Microsoft.Win32;

namespace AllConvert.Core.Services;

/// <summary>
/// Manages per-user "Start with Windows" registration under
/// HKCU\Software\Microsoft\Windows\CurrentVersion\Run (no Admin privileges required).
/// </summary>
public sealed class WindowsStartupService
{
    public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "AllConvert";

    private readonly string _runKeyPath;

    public WindowsStartupService(string? customRunKeyPath = null)
    {
        _runKeyPath = string.IsNullOrWhiteSpace(customRunKeyPath)
            ? DefaultRunKeyPath
            : customRunKeyPath.Trim('\\');
    }

    public bool IsEnabled()
        => !string.IsNullOrWhiteSpace(GetRegisteredCommand());

    public string? GetRegisteredCommand()
    {
        if (!OperatingSystem.IsWindows()) return null;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
            return key?.GetValue(ValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    public void Enable(string executablePath, bool startMinimizedToTray = true)
    {
        if (!OperatingSystem.IsWindows()) return;

        var fullExe = Path.GetFullPath(executablePath);
        var command = startMinimizedToTray
            ? $"\"{fullExe}\" --startup"
            : $"\"{fullExe}\"";

        using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
        key.SetValue(ValueName, command, RegistryValueKind.String);
        DiagnosticsLogger.Instance.Info($"Enabled Windows startup: {command}");
    }

    public void Disable()
    {
        if (!OperatingSystem.IsWindows()) return;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
            DiagnosticsLogger.Instance.Info("Disabled Windows startup.");
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Instance.Warn($"Could not remove Windows startup entry: {ex.Message}");
        }
    }

    public void Sync(bool enabled, string executablePath, bool startMinimizedToTray = true)
    {
        if (enabled)
        {
            Enable(executablePath, startMinimizedToTray);
        }
        else
        {
            Disable();
        }
    }
}
