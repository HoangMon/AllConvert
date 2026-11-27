using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AllConvert.Core.Models;
using AllConvert.Core.Services;

namespace AllConvert.Core.Engines;

public sealed partial class FfmpegConversionEngine
{
    [GeneratedRegex(@"Duration:\s*(?<h>\d+):(?<m>\d+):(?<s>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex DurationRegex();

    [GeneratedRegex(@"time=(?<h>\d+):(?<m>\d+):(?<s>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex StderrTimeRegex();

    public async Task ConvertAsync(ConversionJob job, AppSettings settings, CancellationToken cancellationToken)
    {
        var ffmpegPath = FfmpegLocator.ResolveFfmpegPath(settings);
        if (string.IsNullOrWhiteSpace(ffmpegPath) || !File.Exists(ffmpegPath))
        {
            throw new InvalidOperationException(
                "FFmpeg was not found. Open AllConvert Settings → System & FFmpeg tab to download FFmpeg automatically in one click.");
        }

        var preset = job.Preset;
        var outPath = OutputPathTemplateEngine.ResolveOutputPath(
            job.InputFilePath,
            preset.OutputType,
            preset.OutputDestinationTemplate);

        var outDir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        job.OutputFilePath = outPath;
        job.UpdateProgress(0.03, LocalizationService.Instance["Prog_StartingFfmpeg"]);

        var hwMode = settings.HardwareAcceleration;
        var canFallbackToSoftware = hwMode == HardwareAccelerationMode.Auto &&
                                    preset.OutputType is OutputType.Mp4 or OutputType.Mkv &&
                                    !preset.UseCustomFfmpegArgs;

        try
        {
            var effectiveHw = hwMode == HardwareAccelerationMode.Auto ? HardwareAccelerationMode.NvidiaNvenc : hwMode;
            await RunFfmpegOnceAsync(ffmpegPath, job, outPath, effectiveHw, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            CleanupPartialOutput(outPath);
            throw;
        }
        catch (Exception ex) when (canFallbackToSoftware)
        {
            DiagnosticsLogger.Instance.Warn($"Hardware encoder attempt failed ({ex.Message}); retrying with CPU libx264.");
            CleanupPartialOutput(outPath);
            await RunFfmpegOnceAsync(ffmpegPath, job, outPath, HardwareAccelerationMode.Off, cancellationToken);
        }

        job.GeneratedFiles.Add(outPath);
        job.UpdateProgress(1.0, "Done");
    }

    public static string BuildArguments(ConversionPreset preset, string inputPath, string outputPath, HardwareAccelerationMode hwMode)
    {
        var sb = new StringBuilder();
        sb.Append("-y -hide_banner -progress pipe:1 -nostats ");
        sb.Append($"-i \"{inputPath}\" ");

        if (preset.UseCustomFfmpegArgs && !string.IsNullOrWhiteSpace(preset.CustomFfmpegArgs))
        {
            sb.Append(preset.CustomFfmpegArgs.Trim());
            sb.Append($" \"{outputPath}\"");
            return sb.ToString();
        }

        var category = OutputTypeMetadata.GetCategory(preset.OutputType);
        if (category == OutputCategory.Audio)
        {
            sb.Append("-vn ");
            AppendAudioFilterAndCodec(sb, preset);
        }
        else if (preset.OutputType == OutputType.Gif)
        {
            var fps = Math.Clamp(preset.GifFps, 5, 50);
            var scaleExpr = preset.VideoScale != 100
                ? $",scale=trunc(iw*{preset.VideoScale}/100/2)*2:-1:flags=lanczos"
                : ":flags=lanczos";
            var rotFilter = GetRotationFilter(preset.VideoRotation);
            var rotPrefix = string.IsNullOrEmpty(rotFilter) ? string.Empty : rotFilter + ",";
            sb.Append($"-filter_complex \"[0:v]{rotPrefix}fps={fps}{(preset.VideoScale != 100 ? $",scale=trunc(iw*{preset.VideoScale}/100/2)*2:-1:flags=lanczos" : string.Empty)},split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse=dither=bayer\" -loop 0 ");
            _ = scaleExpr;
        }
        else
        {
            AppendVideoFilterAndCodec(sb, preset, hwMode);
            if (!preset.EnableAudio)
            {
                sb.Append("-an ");
            }
            else
            {
                AppendVideoCompanionAudioCodec(sb, preset);
            }
        }

        sb.Append($"\"{outputPath}\"");
        return sb.ToString();
    }

    private static async Task RunFfmpegOnceAsync(
        string ffmpegPath,
        ConversionJob job,
        string outPath,
        HardwareAccelerationMode hwMode,
        CancellationToken ct)
    {
        var args = BuildArguments(job.Preset, job.InputFilePath, outPath, hwMode);
        DiagnosticsLogger.Instance.Info($"Executing: \"{ffmpegPath}\" {args}");

        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            },
            EnableRaisingEvents = true
        };

        var stderrBuffer = new StringBuilder();
        double? totalDurationSec = null;

        proc.Start();

        await using var reg = ct.Register(() =>
        {
            try
            {
                if (!proc.HasExited)
                {
                    proc.Kill(entireProcessTree: true);
                }
            }
            catch { }
        });

        var stdoutTask = Task.Run(async () =>
        {
            string? line;
            while ((line = await proc.StandardOutput.ReadLineAsync()) is not null)
            {
                if (line.StartsWith("out_time_us=", StringComparison.Ordinal) ||
                    line.StartsWith("out_time_ms=", StringComparison.Ordinal))
                {
                    var valStr = line[(line.IndexOf('=') + 1)..].Trim();
                    if (long.TryParse(valStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var microSec) &&
                        microSec > 0 &&
                        totalDurationSec is > 0.1)
                    {
                        var sec = microSec / 1_000_000.0;
                        var ratio = Math.Clamp(sec / totalDurationSec.Value, 0.03, 0.99);
                        job.UpdateProgress(ratio, $"Encoding ({(int)(ratio * 100)}%)");
                    }
                }
            }
        }, CancellationToken.None);

        var stderrTask = Task.Run(async () =>
        {
            string? line;
            while ((line = await proc.StandardError.ReadLineAsync()) is not null)
            {
                stderrBuffer.AppendLine(line);

                if (totalDurationSec is null)
                {
                    var durMatch = DurationRegex().Match(line);
                    if (durMatch.Success)
                    {
                        totalDurationSec = ParseSeconds(durMatch);
                    }
                }

                if (totalDurationSec is > 0.1)
                {
                    var timeMatch = StderrTimeRegex().Match(line);
                    if (timeMatch.Success)
                    {
                        var currentSec = ParseSeconds(timeMatch);
                        var ratio = Math.Clamp(currentSec / totalDurationSec.Value, 0.03, 0.99);
                        job.UpdateProgress(ratio, $"Encoding ({(int)(ratio * 100)}%)");
                    }
                }
            }
        }, CancellationToken.None);

        await Task.WhenAll(stdoutTask, stderrTask, proc.WaitForExitAsync(ct));
        ct.ThrowIfCancellationRequested();

        if (proc.ExitCode != 0)
        {
            CleanupPartialOutput(outPath);
            var tail = string.Join(Environment.NewLine,
                stderrBuffer.ToString()
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .TakeLast(6));
            throw new InvalidOperationException($"FFmpeg exited with code {proc.ExitCode}: {tail}");
        }
    }

    private static void AppendAudioFilterAndCodec(StringBuilder sb, ConversionPreset preset)
    {
        var filters = BuildAudioFilters(preset);
        if (filters.Count > 0)
        {
            sb.Append($"-af \"{string.Join(",", filters)}\" ");
        }

        if (preset.AudioChannels == AudioChannelMode.Mono)
        {
            sb.Append("-ac 1 ");
        }
        else if (preset.AudioChannels == AudioChannelMode.Stereo)
        {
            sb.Append("-ac 2 ");
        }

        if (preset.AudioSampleRate > 0)
        {
            sb.Append($"-ar {preset.AudioSampleRate} ");
        }

        switch (preset.OutputType)
        {
            case OutputType.Mp3:
                sb.Append("-c:a libmp3lame ");
                if (preset.AudioEncodingMode == AudioEncodingMode.CbrBitrate)
                {
                    sb.Append($"-b:a {preset.AudioBitrateKbps}k ");
                }
                else
                {
                    var q = Math.Clamp(9 - (int)Math.Round(preset.AudioQuality / 100.0 * 9), 0, 9);
                    sb.Append($"-q:a {q} ");
                }
                break;

            case OutputType.Flac:
                sb.Append("-c:a flac -compression_level 8 ");
                break;

            case OutputType.Wav:
                sb.Append("-c:a pcm_s16le ");
                break;

            case OutputType.Aac:
            case OutputType.M4a:
                var aacBr = preset.AudioEncodingMode == AudioEncodingMode.CbrBitrate
                    ? preset.AudioBitrateKbps
                    : Math.Clamp(64 + preset.AudioQuality * 2, 64, 320);
                sb.Append($"-c:a aac -b:a {aacBr}k ");
                break;

            case OutputType.Ogg:
                sb.Append("-c:a libvorbis ");
                if (preset.AudioEncodingMode == AudioEncodingMode.CbrBitrate)
                {
                    sb.Append($"-b:a {preset.AudioBitrateKbps}k ");
                }
                else
                {
                    var vq = Math.Clamp((preset.AudioQuality / 10.0), 0.0, 10.0).ToString("F1", CultureInfo.InvariantCulture);
                    sb.Append($"-q:a {vq} ");
                }
                break;

            case OutputType.Opus:
                var opusBr = preset.AudioEncodingMode == AudioEncodingMode.CbrBitrate
                    ? preset.AudioBitrateKbps
                    : Math.Clamp(48 + (int)(preset.AudioQuality * 1.6), 48, 256);
                sb.Append($"-c:a libopus -b:a {opusBr}k ");
                break;
        }
    }

    private static List<string> BuildAudioFilters(ConversionPreset preset)
    {
        var filters = new List<string>();
        var pitchRatio = Math.Abs(preset.AudioPitchSemitones) > 0.01
            ? Math.Pow(2.0, preset.AudioPitchSemitones / 12.0)
            : 1.0;

        var baseRate = preset.AudioSampleRate > 0 ? preset.AudioSampleRate : 44100;
        if (Math.Abs(pitchRatio - 1.0) > 0.005)
        {
            var shiftedRate = (int)Math.Round(baseRate * pitchRatio);
            filters.Add($"asetrate={shiftedRate}");
            filters.Add($"aresample={baseRate}");
        }

        // Compensate tempo for pitch shift and apply user speed factor
        var targetTempo = preset.AudioSpeedFactor / pitchRatio;
        while (targetTempo > 2.0)
        {
            filters.Add("atempo=2.0");
            targetTempo /= 2.0;
        }
        while (targetTempo < 0.5)
        {
            filters.Add("atempo=0.5");
            targetTempo /= 0.5;
        }
        if (Math.Abs(targetTempo - 1.0) > 0.01)
        {
            filters.Add($"atempo={targetTempo.ToString("F4", CultureInfo.InvariantCulture)}");
        }

        return filters;
    }

    private static void AppendVideoFilterAndCodec(StringBuilder sb, ConversionPreset preset, HardwareAccelerationMode hwMode)
    {
        var vFilters = new List<string>();
        var rot = GetRotationFilter(preset.VideoRotation);
        if (!string.IsNullOrEmpty(rot))
        {
            vFilters.Add(rot);
        }

        if (preset.VideoScale != 100 && preset.VideoScale > 0)
        {
            vFilters.Add($"scale=trunc(iw*{preset.VideoScale}/100/2)*2:trunc(ih*{preset.VideoScale}/100/2)*2");
        }
        else
        {
            vFilters.Add("scale=trunc(iw/2)*2:trunc(ih/2)*2");
        }

        if (vFilters.Count > 0)
        {
            sb.Append($"-vf \"{string.Join(",", vFilters)}\" ");
        }

        var crf = Math.Clamp(36 - (int)Math.Round(preset.VideoQuality / 100.0 * 18), 16, 36);
        var speedPreset = preset.VideoEncodingSpeed.ToString().ToLowerInvariant();

        switch (preset.OutputType)
        {
            case OutputType.Mp4:
            case OutputType.Mkv:
                if (hwMode == HardwareAccelerationMode.NvidiaNvenc)
                {
                    sb.Append($"-c:v h264_nvenc -cq {crf} -pix_fmt yuv420p ");
                }
                else if (hwMode == HardwareAccelerationMode.AmdAmf)
                {
                    sb.Append($"-c:v h264_amf -rc cqp -qp_i {crf} -qp_p {crf} -pix_fmt yuv420p ");
                }
                else if (hwMode == HardwareAccelerationMode.IntelQsv)
                {
                    sb.Append($"-c:v h264_qsv -global_quality {crf} -pix_fmt nv12 ");
                }
                else
                {
                    sb.Append($"-c:v libx264 -preset {speedPreset} -crf {crf} -pix_fmt yuv420p ");
                }

                if (preset.OutputType == OutputType.Mp4)
                {
                    sb.Append("-movflags +faststart ");
                }
                break;

            case OutputType.Webm:
                sb.Append($"-c:v libvpx-vp9 -crf {crf} -b:v 0 -row-mt 1 ");
                break;

            case OutputType.Avi:
                var qAvi = Math.Clamp(12 - (int)Math.Round(preset.VideoQuality / 100.0 * 10), 2, 15);
                sb.Append($"-c:v mpeg4 -qscale:v {qAvi} ");
                break;

            case OutputType.Ogv:
                var qOgv = Math.Clamp((int)Math.Round(preset.VideoQuality / 10.0), 1, 10);
                sb.Append($"-c:v libtheora -qscale:v {qOgv} ");
                break;
        }
    }

    private static void AppendVideoCompanionAudioCodec(StringBuilder sb, ConversionPreset preset)
    {
        switch (preset.OutputType)
        {
            case OutputType.Mp4:
            case OutputType.Mkv:
                sb.Append("-c:a aac -b:a 192k ");
                break;
            case OutputType.Webm:
                sb.Append("-c:a libopus -b:a 160k ");
                break;
            case OutputType.Avi:
                sb.Append("-c:a libmp3lame -q:a 3 ");
                break;
            case OutputType.Ogv:
                sb.Append("-c:a libvorbis -q:a 5 ");
                break;
        }
    }

    private static string GetRotationFilter(RotationAngle rotation) => rotation switch
    {
        RotationAngle.Rotate90 => "transpose=1",
        RotationAngle.Rotate180 => "transpose=1,transpose=1",
        RotationAngle.Rotate270 => "transpose=2",
        _ => string.Empty
    };

    private static double ParseSeconds(Match match)
    {
        var h = double.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture);
        var m = double.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
        var s = double.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture);
        return h * 3600.0 + m * 60.0 + s;
    }

    private static void CleanupPartialOutput(string path)
    {
        if (File.Exists(path))
        {
            try { File.Delete(path); } catch { }
        }
    }
}
