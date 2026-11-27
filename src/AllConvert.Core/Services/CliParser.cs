namespace AllConvert.Core.Services;

public enum LaunchMode
{
    MainWindow,
    ConvertFiles,
    OpenRadialWheel,
    StartupBackground,
    OpenSettings,
    RegisterContextMenu,
    UnregisterContextMenu
}

public sealed record ParsedCliOptions(
    LaunchMode Mode,
    string? PresetIdentifier,
    IReadOnlyList<string> FilePaths);

public static class CliParser
{
    public static ParsedCliOptions Parse(string[] args)
    {
        if (args is null || args.Length == 0)
        {
            return new ParsedCliOptions(LaunchMode.MainWindow, null, []);
        }

        var mode = LaunchMode.MainWindow;
        string? presetId = null;
        var files = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.IsNullOrWhiteSpace(arg)) continue;

            switch (arg.ToLowerInvariant())
            {
                case "--settings":
                case "-s":
                    mode = LaunchMode.OpenSettings;
                    break;

                case "--register-menu":
                case "--register-shell-extension":
                    return new ParsedCliOptions(LaunchMode.RegisterContextMenu, null, []);

                case "--unregister-menu":
                case "--unregister-shell-extension":
                    return new ParsedCliOptions(LaunchMode.UnregisterContextMenu, null, []);

                case "--convert":
                case "-c":
                    mode = LaunchMode.ConvertFiles;
                    break;

                case "--wheel":
                case "--donut":
                case "-w":
                    mode = LaunchMode.OpenRadialWheel;
                    break;

                case "--startup":
                case "--background":
                    mode = LaunchMode.StartupBackground;
                    break;

                case "--preset":
                case "--conversion-preset":
                case "-p":
                    if (i + 1 < args.Length)
                    {
                        presetId = args[++i];
                    }
                    mode = LaunchMode.ConvertFiles;
                    break;

                default:
                    if (!arg.StartsWith("--", StringComparison.Ordinal))
                    {
                        files.Add(arg.Trim('"'));
                    }
                    break;
            }
        }

        if (files.Count > 0 && mode == LaunchMode.MainWindow)
        {
            mode = string.IsNullOrWhiteSpace(presetId) ? LaunchMode.MainWindow : LaunchMode.ConvertFiles;
        }

        return new ParsedCliOptions(mode, presetId, files);
    }
}
