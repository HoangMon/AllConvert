using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

public sealed record DonutSliceDescriptor(
    string Title,
    string Subtitle,
    ConversionPreset Preset);

public sealed record DonutFaceSet(
    string CenterSummary,
    IReadOnlyList<DonutSliceDescriptor> FrontSlices,
    IReadOnlyList<DonutSliceDescriptor> BackSlices);

/// <summary>
/// Selects contextual Front & Back Donut faces tailored to the dragged/selected files,
/// matching the KnifeLemon/Filee workflow (e.g. PNG, WEBP, PDF, JPG 70%, ICO, BMP, TIFF, AVIF for images).
/// </summary>
public static class DonutProfileSelector
{
    public static DonutFaceSet BuildFaces(IReadOnlyList<string> filePaths, IReadOnlyList<ConversionPreset> userPresets)
    {
        if (filePaths.Count == 0)
        {
            return BuildDefaultShowcaseFaces(userPresets);
        }

        var exts = filePaths
            .Select(OutputTypeMetadata.NormalizeExtension)
            .Where(e => !string.IsNullOrEmpty(e))
            .ToList();

        var distinctExts = exts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var centerLabel = BuildCenterSummary(filePaths.Count, distinctExts);
        var primaryExt = distinctExts.FirstOrDefault() ?? string.Empty;

        List<DonutSliceDescriptor> front;
        if (distinctExts.All(e => e.Equals("pdf", StringComparison.OrdinalIgnoreCase)))
        {
            front = BuildPdfFrontSlices();
        }
        else if (distinctExts.All(e => OutputTypeMetadata.ImageInputs.Contains(e) && !e.Equals("pdf", StringComparison.OrdinalIgnoreCase)))
        {
            front = BuildImageFrontSlices(primaryExt);
        }
        else if (distinctExts.All(e => OutputTypeMetadata.VideoInputs.Contains(e)))
        {
            front = BuildVideoFrontSlices(primaryExt);
        }
        else if (distinctExts.All(e => OutputTypeMetadata.AudioInputs.Contains(e)))
        {
            front = BuildAudioFrontSlices(primaryExt);
        }
        else if (distinctExts.All(e => OutputTypeMetadata.DocumentOnlyInputs.Contains(e)))
        {
            front = BuildDocumentFrontSlices();
        }
        else
        {
            // Mixed selection: show universal compatible targets
            front = BuildMixedFrontSlices(distinctExts, userPresets);
        }

        // Back face: compatible user presets from Settings (Resize, Compress, Custom presets)
        var frontOutputSet = new HashSet<string>(
            front.Select(s => $"{s.Preset.OutputType}:{s.Subtitle}"),
            StringComparer.OrdinalIgnoreCase);

        var back = userPresets
            .Where(p => distinctExts.All(p.SupportsExtension))
            .Select(p => ToDescriptorFromUserPreset(p, primaryExt))
            .Where(d => !frontOutputSet.Contains($"{d.Preset.OutputType}:{d.Subtitle}"))
            .Take(8)
            .ToList();

        return new DonutFaceSet(centerLabel, front, back);
    }

    public static string BuildCenterSummary(int fileCount, IReadOnlyList<string> distinctExtensions)
    {
        if (fileCount <= 0)
        {
            return LocalizationService.Instance.IsVietnamese ? "Thả file" : "Drop files";
        }

        if (distinctExtensions.Count == 1)
        {
            return $"{fileCount} {distinctExtensions[0].ToUpperInvariant()}";
        }

        return LocalizationService.Instance.IsVietnamese
            ? $"{fileCount} tập tin"
            : $"{fileCount} files";
    }

    private static DonutFaceSet BuildDefaultShowcaseFaces(IReadOnlyList<ConversionPreset> userPresets)
    {
        var front = new List<DonutSliceDescriptor>
        {
            QuickImageSlice("PNG", string.Empty, OutputType.Png, 95),
            QuickImageSlice("WEBP", string.Empty, OutputType.Webp, 85),
            QuickPdfSlice("PDF", string.Empty, PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 88),
            QuickImageSlice("JPG", "85%", OutputType.Jpg, 85),
            QuickImageSlice("ICO", string.Empty, OutputType.Ico, 95),
            QuickVideoSlice("MP4", string.Empty, OutputType.Mp4, 74),
            QuickAudioSlice("MP3", string.Empty, OutputType.Mp3, 78),
            QuickImageSlice("AVIF", string.Empty, OutputType.Avif, 80)
        };

        var back = userPresets
            .Where(p => !string.IsNullOrWhiteSpace(p.FolderPath))
            .Take(8)
            .Select(p => ToDescriptorFromUserPreset(p, string.Empty))
            .ToList();

        var hub = LocalizationService.Instance.IsVietnamese ? "Chọn / Thả" : "Drop / Pick";
        return new DonutFaceSet(hub, front, back);
    }

    /// <summary>
    /// Exact 8-slice clockwise ring matching the Filee screenshot:
    /// PNG (12h), WEBP (1:30), PDF (3h), JPG 70% (4:30), ICO (6h), BMP (7:30), TIFF (9h), AVIF (10:30).
    /// </summary>
    private static List<DonutSliceDescriptor> BuildImageFrontSlices(string inputExt)
    {
        var isJpgInput = inputExt is "jpg" or "jpeg" or "jfif";
        var isPngInput = inputExt == "png";
        var isWebpInput = inputExt == "webp";
        var isAvifInput = inputExt == "avif";

        return
        [
            QuickImageSlice("PNG", isPngInput ? "50%" : string.Empty, OutputType.Png, 92, scale: isPngInput ? 50 : 100),
            QuickImageSlice("WEBP", isWebpInput ? "70%" : string.Empty, OutputType.Webp, isWebpInput ? 70 : 85),
            QuickPdfSlice("PDF", string.Empty, PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 88),
            QuickImageSlice("JPG", isJpgInput ? "70%" : string.Empty, OutputType.Jpg, isJpgInput ? 70 : 85),
            QuickImageSlice("ICO", string.Empty, OutputType.Ico, 95),
            QuickImageSlice("BMP", string.Empty, OutputType.Bmp, 95),
            QuickImageSlice("TIFF", string.Empty, OutputType.Tiff, 92),
            QuickImageSlice("AVIF", isAvifInput ? "65%" : string.Empty, OutputType.Avif, isAvifInput ? 65 : 80)
        ];
    }

    private static List<DonutSliceDescriptor> BuildPdfFrontSlices()
    {
        var vi = LocalizationService.Instance.IsVietnamese;
        return
        [
            QuickPdfSlice("PDF", vi ? "Nén 65%" : "Compress", PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 65, maxImgDim: 1600, suffix: "_compressed"),
            QuickPdfSlice("PDF", "A4", PdfPageSizeMode.A4, 100, compress: true, quality: 88, marginMm: 5, suffix: "_A4"),
            QuickPdfSlice("PDF", "50%", PdfPageSizeMode.ScalePercent, 50, compress: true, quality: 85, suffix: "_50pct"),
            QuickPdfSlice("PDF", "A5", PdfPageSizeMode.A5, 100, compress: true, quality: 85, marginMm: 4, suffix: "_A5"),
            QuickImageSlice("PNG", vi ? "Trang ảnh" : "Pages", OutputType.Png, 92),
            QuickImageSlice("JPG", vi ? "Trang ảnh" : "Pages", OutputType.Jpg, 85),
            QuickImageSlice("WEBP", vi ? "Trang ảnh" : "Pages", OutputType.Webp, 85),
            QuickPdfSlice("PDF", "90° CW", PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 88, rotation: RotationAngle.Rotate90, suffix: "_rot90")
        ];
    }

    private static List<DonutSliceDescriptor> BuildVideoFrontSlices(string inputExt)
    {
        var isMp4 = inputExt == "mp4";
        return
        [
            QuickVideoSlice("MP4", isMp4 ? "50%" : string.Empty, OutputType.Mp4, 72, scale: isMp4 ? 50 : 100),
            QuickAudioSlice("MP3", "Audio", OutputType.Mp3, 78),
            QuickVideoSlice("GIF", "15 fps", OutputType.Gif, 75, scale: 75),
            QuickVideoSlice("WEBM", "VP9", OutputType.Webm, 72),
            QuickVideoSlice("MKV", string.Empty, OutputType.Mkv, 74),
            QuickAudioSlice("WAV", "PCM", OutputType.Wav, 100),
            QuickVideoSlice("AVI", string.Empty, OutputType.Avi, 70),
            QuickAudioSlice("FLAC", "Lossless", OutputType.Flac, 100)
        ];
    }

    private static List<DonutSliceDescriptor> BuildAudioFrontSlices(string inputExt)
    {
        var isMp3 = inputExt == "mp3";
        return
        [
            QuickAudioSlice("MP3", isMp3 ? "128k" : string.Empty, OutputType.Mp3, isMp3 ? 55 : 80),
            QuickAudioSlice("FLAC", string.Empty, OutputType.Flac, 100),
            QuickAudioSlice("WAV", string.Empty, OutputType.Wav, 100),
            QuickAudioSlice("AAC", string.Empty, OutputType.Aac, 80),
            QuickAudioSlice("OGG", string.Empty, OutputType.Ogg, 75),
            QuickAudioSlice("OPUS", string.Empty, OutputType.Opus, 78),
            QuickAudioSlice("M4A", string.Empty, OutputType.M4a, 80),
            QuickAudioSlice("MP3", "1.25x", OutputType.Mp3, 78, speed: 1.25)
        ];
    }

    private static List<DonutSliceDescriptor> BuildDocumentFrontSlices()
    {
        var vi = LocalizationService.Instance.IsVietnamese;
        return
        [
            QuickPdfSlice("PDF", string.Empty, PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 90),
            QuickPdfSlice("PDF", "A4", PdfPageSizeMode.A4, 100, compress: true, quality: 88, marginMm: 5, suffix: "_A4"),
            QuickPdfSlice("PDF", "A5", PdfPageSizeMode.A5, 100, compress: true, quality: 85, marginMm: 4, suffix: "_A5"),
            QuickPdfSlice("PDF", "Letter", PdfPageSizeMode.Letter, 100, compress: true, quality: 88, suffix: "_Letter"),
            QuickPdfSlice("PDF", "50%", PdfPageSizeMode.ScalePercent, 50, compress: true, quality: 85, suffix: "_50pct"),
            QuickPdfSlice("PDF", vi ? "Nén nhẹ" : "Compact", PdfPageSizeMode.ScalePercent, 100, compress: true, quality: 65, maxImgDim: 1600, suffix: "_compact")
        ];
    }

    private static List<DonutSliceDescriptor> BuildMixedFrontSlices(
        List<string> distinctExts,
        IReadOnlyList<ConversionPreset> userPresets)
    {
        var compatible = userPresets
            .Where(p => distinctExts.All(p.SupportsExtension))
            .Take(8)
            .Select(p => ToDescriptorFromUserPreset(p, string.Empty))
            .ToList();

        if (compatible.Count > 0)
        {
            return compatible;
        }

        return [QuickPdfSlice("PDF", "A4", PdfPageSizeMode.A4, 100, compress: true, quality: 85)];
    }

    private static DonutSliceDescriptor ToDescriptorFromUserPreset(ConversionPreset preset, string primaryExt)
    {
        var outExt = OutputTypeMetadata.GetExtension(preset.OutputType).ToUpperInvariant();
        var subtitle = string.Empty;

        if (preset.OutputType == OutputType.Pdf)
        {
            subtitle = preset.PdfPageSizeMode switch
            {
                PdfPageSizeMode.ScalePercent when preset.PdfScalePercent != 100 => $"{preset.PdfScalePercent}%",
                PdfPageSizeMode.ScalePercent when preset.PdfMaxImageDimension > 0 => $"Q{preset.ImageQuality}",
                PdfPageSizeMode.CustomMm => $"{preset.PdfCustomWidthMm:0}×{preset.PdfCustomHeightMm:0}",
                PdfPageSizeMode.ScalePercent => string.Empty,
                _ => preset.PdfPageSizeMode.ToString()
            };
        }
        else if (preset.ImageScale != 100 && OutputTypeMetadata.GetCategory(preset.OutputType) == OutputCategory.Image)
        {
            subtitle = $"{preset.ImageScale}%";
        }
        else if (preset.VideoScale != 100 && OutputTypeMetadata.GetCategory(preset.OutputType) == OutputCategory.Video)
        {
            subtitle = $"{preset.VideoScale}%";
        }
        else if (Math.Abs(preset.AudioSpeedFactor - 1.0) > 0.01)
        {
            subtitle = $"{preset.AudioSpeedFactor:0.##}x";
        }
        else if (!string.IsNullOrWhiteSpace(preset.FolderPath))
        {
            subtitle = preset.Name.Length <= 12 ? preset.Name : outExt;
        }
        else if (string.Equals(primaryExt, outExt, StringComparison.OrdinalIgnoreCase))
        {
            subtitle = $"Q{preset.ImageQuality}%";
        }

        return new DonutSliceDescriptor(outExt, subtitle, preset.Clone());
    }

    private static DonutSliceDescriptor QuickImageSlice(string title, string subtitle, OutputType type, int quality, int scale = 100)
    {
        return new DonutSliceDescriptor(title, subtitle, new ConversionPreset
        {
            Name = string.IsNullOrEmpty(subtitle) ? $"To {title}" : $"To {title} ({subtitle})",
            OutputType = type,
            InputTypes = [.. OutputTypeMetadata.ImageInputs],
            ImageQuality = quality,
            ImageScale = scale,
            OutputDestinationTemplate = "(p)(f)"
        });
    }

    private static DonutSliceDescriptor QuickPdfSlice(
        string title,
        string subtitle,
        PdfPageSizeMode sizeMode,
        int scalePct,
        bool compress,
        int quality,
        double marginMm = 0,
        int maxImgDim = 0,
        RotationAngle rotation = RotationAngle.None,
        string suffix = "")
    {
        return new DonutSliceDescriptor(title, subtitle, new ConversionPreset
        {
            Name = string.IsNullOrEmpty(subtitle) ? "To PDF" : $"PDF {subtitle}",
            OutputType = OutputType.Pdf,
            InputTypes = [.. OutputTypeMetadata.GetDefaultCompatibleInputs(OutputType.Pdf)],
            PdfPageSizeMode = sizeMode,
            PdfScalePercent = scalePct,
            PdfCompressImages = compress,
            ImageQuality = quality,
            PdfMarginMm = marginMm,
            PdfMaxImageDimension = maxImgDim,
            PdfRotation = rotation,
            OutputDestinationTemplate = string.IsNullOrEmpty(suffix) ? "(p)(f)" : $"(p)(f){suffix}"
        });
    }

    private static DonutSliceDescriptor QuickVideoSlice(string title, string subtitle, OutputType type, int quality, int scale = 100)
    {
        return new DonutSliceDescriptor(title, subtitle, new ConversionPreset
        {
            Name = string.IsNullOrEmpty(subtitle) ? $"To {title}" : $"To {title} ({subtitle})",
            OutputType = type,
            InputTypes = [.. OutputTypeMetadata.VideoInputs],
            VideoQuality = quality,
            VideoScale = scale,
            GifFps = 15,
            OutputDestinationTemplate = "(p)(f)"
        });
    }

    private static DonutSliceDescriptor QuickAudioSlice(string title, string subtitle, OutputType type, int quality, double speed = 1.0)
    {
        return new DonutSliceDescriptor(title, subtitle, new ConversionPreset
        {
            Name = string.IsNullOrEmpty(subtitle) ? $"To {title}" : $"To {title} ({subtitle})",
            OutputType = type,
            InputTypes = [.. OutputTypeMetadata.AudioInputs],
            AudioQuality = quality,
            AudioSpeedFactor = speed,
            OutputDestinationTemplate = "(p)(f)"
        });
    }
}
