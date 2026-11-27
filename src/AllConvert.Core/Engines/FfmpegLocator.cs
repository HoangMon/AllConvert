using System.Diagnostics;
using System.IO.Compression;
using AllConvert.Core.Models;
using AllConvert.Core.Services;

namespace AllConvert.Core.Engines;

public static class FfmpegLocator
{
    private const string GyanReleaseZipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

    public static string ManagedMiddlewareDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AllConvert",
        "Middleware",
        "ffmpeg");

    public static string? ResolveFfmpegPath(AppSettings? settings = null)
    {
        // 1. Custom user-configured path
        if (!string.IsNullOrWhiteSpace(settings?.CustomFfmpegPath) && File.Exists(settings.CustomFfmpegPath))
        {
            return settings.CustomFfmpegPath;
        }

        // 2. Managed LocalAppData middleware folder
        var managedExe = Path.Combine(ManagedMiddlewareDir, "ffmpeg.exe");
        if (File.Exists(managedExe))
        {
            return managedExe;
        }

        // 3. Application base folder
        var baseDir = AppContext.BaseDirectory;
        var bundledCandidates = new[]
        {
            Path.Combine(baseDir, "Middleware", "ffmpeg", "ffmpeg.exe"),
            Path.Combine(baseDir, "ffmpeg", "ffmpeg.exe"),
            Path.Combine(baseDir, "ffmpeg.exe")
        };
        foreach (var candidate in bundledCandidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        // 4. System PATH
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // Ignore malformed PATH entries
            }
        }

        // 5. WinGet packages directory
        try
        {
            var wingetDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "WinGet",
                "Packages");
            if (Directory.Exists(wingetDir))
            {
                foreach (var pkgDir in Directory.EnumerateDirectories(wingetDir, "*FFmpeg*", SearchOption.TopDirectoryOnly))
                {
                    var found = Directory.EnumerateFiles(pkgDir, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                    if (found is not null)
                    {
                        return found;
                    }
                }
            }
        }
        catch
        {
            // Ignore permission issues
        }

        return null;
    }

    public static async Task<string?> GetVersionFirstLineAsync(string? ffmpegPath)
    {
        if (string.IsNullOrWhiteSpace(ffmpegPath) || !File.Exists(ffmpegPath))
        {
            return null;
        }

        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = "-version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            proc.Start();
            var line = await proc.StandardOutput.ReadLineAsync();
            await proc.WaitForExitAsync();
            return line;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<string> DownloadAndInstallAsync(
        IProgress<(double Progress, string Message)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(ManagedMiddlewareDir);
        var tempZip = Path.Combine(ManagedMiddlewareDir, $"ffmpeg_download_{Guid.NewGuid():N}.zip");

        try
        {
            progress?.Report((0.02, "Connecting to FFmpeg release server..."));
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AllConvert/2.2");

            using var response = await http.GetAsync(GyanReleaseZipUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            await using (var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var fileStream = File.Create(tempZip))
            {
                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await sourceStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    readTotal += read;
                    if (totalBytes > 0)
                    {
                        var ratio = Math.Clamp((double)readTotal / totalBytes * 0.85, 0.02, 0.85);
                        var mb = readTotal / (1024.0 * 1024.0);
                        var totalMb = totalBytes / (1024.0 * 1024.0);
                        progress?.Report((ratio, $"Downloading FFmpeg... {mb:F1} / {totalMb:F1} MB"));
                    }
                }
            }

            progress?.Report((0.88, "Extracting ffmpeg.exe & ffprobe.exe..."));
            using (var archive = ZipFile.OpenRead(tempZip))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase) ||
                        entry.Name.Equals("ffprobe.exe", StringComparison.OrdinalIgnoreCase) ||
                        entry.Name.Equals("LICENSE", StringComparison.OrdinalIgnoreCase))
                    {
                        var dest = Path.Combine(ManagedMiddlewareDir, entry.Name);
                        entry.ExtractToFile(dest, overwrite: true);
                    }
                }
            }

            var targetExe = Path.Combine(ManagedMiddlewareDir, "ffmpeg.exe");
            if (!File.Exists(targetExe))
            {
                throw new FileNotFoundException("Downloaded archive did not contain ffmpeg.exe.");
            }

            progress?.Report((1.0, "FFmpeg installed successfully!"));
            DiagnosticsLogger.Instance.Info($"Installed FFmpeg to '{targetExe}'.");
            return targetExe;
        }
        finally
        {
            if (File.Exists(tempZip))
            {
                try { File.Delete(tempZip); } catch { }
            }
        }
    }
}
