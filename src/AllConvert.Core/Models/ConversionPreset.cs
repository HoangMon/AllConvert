using System.Xml.Serialization;

namespace AllConvert.Core.Models;

[XmlRoot("ConversionPreset")]
public sealed class ConversionPreset
{
    [XmlAttribute("Id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "New Preset";

    /// <summary>
    /// Optional slash-separated folder hierarchy in Explorer context menu and preset list, e.g. "Image Resize".
    /// </summary>
    public string FolderPath { get; set; } = string.Empty;

    public OutputType OutputType { get; set; } = OutputType.Mp3;

    [XmlArray("InputTypes")]
    [XmlArrayItem("Extension")]
    public List<string> InputTypes { get; set; } = [];

    // Audio settings
    public bool EnableAudio { get; set; } = true;
    public AudioEncodingMode AudioEncodingMode { get; set; } = AudioEncodingMode.VbrQuality;
    public int AudioQuality { get; set; } = 75; // 0..100
    public int AudioBitrateKbps { get; set; } = 192; // 64..320
    public AudioChannelMode AudioChannels { get; set; } = AudioChannelMode.Auto;
    public int AudioSampleRate { get; set; } = 0; // 0 = Auto, 22050, 44100, 48000
    public double AudioSpeedFactor { get; set; } = 1.0; // 0.5 .. 2.0
    public double AudioPitchSemitones { get; set; } = 0.0; // -12 .. +12

    // Video settings
    public int VideoQuality { get; set; } = 72; // 0..100 -> mapped to CRF
    public VideoEncodingSpeed VideoEncodingSpeed { get; set; } = VideoEncodingSpeed.Medium;
    public int VideoScale { get; set; } = 100; // percentage 10..200
    public RotationAngle VideoRotation { get; set; } = RotationAngle.None;
    public int GifFps { get; set; } = 15; // 5..60
    public bool UseCustomFfmpegArgs { get; set; } = false;
    public string CustomFfmpegArgs { get; set; } = string.Empty;

    // Image settings
    public int ImageQuality { get; set; } = 85; // 1..100
    public int ImageScale { get; set; } = 100; // percentage 5..400
    public RotationAngle ImageRotation { get; set; } = RotationAngle.None;

    [XmlArray("IcoSizes")]
    [XmlArrayItem("Size")]
    public List<int> IcoSizes { get; set; } = [16, 32, 48, 64, 128, 256];

    // PDF Resize & Compression settings
    public PdfPageSizeMode PdfPageSizeMode { get; set; } = PdfPageSizeMode.ScalePercent;
    public int PdfScalePercent { get; set; } = 100; // 10..400%
    public double PdfCustomWidthMm { get; set; } = 210.0; // A4 width default
    public double PdfCustomHeightMm { get; set; } = 297.0; // A4 height default
    public PdfPageOrientation PdfOrientation { get; set; } = PdfPageOrientation.Auto;
    public PdfFitMode PdfFitMode { get; set; } = PdfFitMode.FitCenter;
    public double PdfMarginMm { get; set; } = 0.0; // 0..50 mm
    public RotationAngle PdfRotation { get; set; } = RotationAngle.None;
    public bool PdfCompressImages { get; set; } = true;
    public int PdfMaxImageDimension { get; set; } = 0; // 0 = Unlimited, e.g. 1200, 1600, 2048 px

    // Output & Post-conversion settings
    public string OutputDestinationTemplate { get; set; } = "(p)(f)";
    public InputPostConversionAction InputPostConversionAction { get; set; } = InputPostConversionAction.None;
    public bool CopyOutputToClipboard { get; set; } = false;

    [XmlIgnore]
    public string FullDisplayPath => string.IsNullOrWhiteSpace(FolderPath)
        ? Name
        : $"{FolderPath.Trim('/')}/{Name}";

    public bool SupportsExtension(string extensionOrPath)
    {
        var ext = OutputTypeMetadata.NormalizeExtension(extensionOrPath);
        if (string.IsNullOrEmpty(ext))
        {
            return false;
        }

        return InputTypes.Any(x => string.Equals(x, ext, StringComparison.OrdinalIgnoreCase));
    }

    public bool Validate(out List<string> errors)
    {
        errors = [];

        if (string.IsNullOrWhiteSpace(Name))
        {
            errors.Add("Preset name cannot be empty.");
        }

        if (InputTypes == null || InputTypes.Count == 0)
        {
            errors.Add("At least one compatible input extension must be selected.");
        }

        if (string.IsNullOrWhiteSpace(OutputDestinationTemplate))
        {
            errors.Add("Output file path template cannot be empty.");
        }

        if (ImageScale is < 1 or > 1000)
        {
            errors.Add("Image scale must be between 1% and 1000%.");
        }

        if (VideoScale is < 5 or > 400)
        {
            errors.Add("Video scale must be between 5% and 400%.");
        }

        if (AudioSpeedFactor is < 0.25 or > 4.0)
        {
            errors.Add("Audio speed factor must be between 0.25x and 4.0x.");
        }

        if (PdfScalePercent is < 5 or > 1000)
        {
            errors.Add("PDF scale percentage must be between 5% and 1000%.");
        }

        if (PdfPageSizeMode == PdfPageSizeMode.CustomMm && (PdfCustomWidthMm < 10 || PdfCustomHeightMm < 10))
        {
            errors.Add("Custom PDF page dimensions must be at least 10mm x 10mm.");
        }

        if (PdfMarginMm is < 0 or > 100)
        {
            errors.Add("PDF margin must be between 0mm and 100mm.");
        }

        return errors.Count == 0;
    }

    public string GetSummaryDescription()
    {
        var category = OutputTypeMetadata.GetCategory(OutputType);
        var ext = OutputTypeMetadata.GetExtension(OutputType).ToUpperInvariant();

        return category switch
        {
            OutputCategory.Audio => AudioEncodingMode == AudioEncodingMode.CbrBitrate
                ? $"{ext} • {AudioBitrateKbps} kbps"
                : $"{ext} • Q{AudioQuality}",
            OutputCategory.Video => OutputType == OutputType.Gif
                ? $"GIF • {GifFps} fps • {VideoScale}%"
                : $"{ext} • Q{VideoQuality} • {VideoScale}%",
            OutputCategory.Image => OutputType == OutputType.Ico
                ? $"ICO • {string.Join("/", IcoSizes.Count > 0 ? IcoSizes : [256])}px"
                : $"{ext} • Q{ImageQuality} • {ImageScale}%",
            OutputCategory.Document => BuildPdfSummary(),
            _ => ext
        };
    }

    private string BuildPdfSummary()
    {
        var vi = Services.LocalizationService.Instance.IsVietnamese;
        var sizePart = PdfPageSizeMode switch
        {
            PdfPageSizeMode.ScalePercent => $"{PdfScalePercent}%",
            PdfPageSizeMode.CustomMm => $"{PdfCustomWidthMm:0}×{PdfCustomHeightMm:0}mm",
            _ => PdfPageSizeMode.ToString()
        };

        var compressLabel = vi ? "Nén" : "Compress";
        var compressPart = PdfCompressImages && PdfMaxImageDimension > 0
            ? $" • {compressLabel} ≤{PdfMaxImageDimension}px (Q{ImageQuality})"
            : $" • Q{ImageQuality}";

        return $"PDF • {sizePart}{compressPart}";
    }

    public ConversionPreset Clone(string? newName = null)
    {
        return new ConversionPreset
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = newName ?? Name,
            FolderPath = FolderPath,
            OutputType = OutputType,
            InputTypes = [.. InputTypes],
            EnableAudio = EnableAudio,
            AudioEncodingMode = AudioEncodingMode,
            AudioQuality = AudioQuality,
            AudioBitrateKbps = AudioBitrateKbps,
            AudioChannels = AudioChannels,
            AudioSampleRate = AudioSampleRate,
            AudioSpeedFactor = AudioSpeedFactor,
            AudioPitchSemitones = AudioPitchSemitones,
            VideoQuality = VideoQuality,
            VideoEncodingSpeed = VideoEncodingSpeed,
            VideoScale = VideoScale,
            VideoRotation = VideoRotation,
            GifFps = GifFps,
            UseCustomFfmpegArgs = UseCustomFfmpegArgs,
            CustomFfmpegArgs = CustomFfmpegArgs,
            ImageQuality = ImageQuality,
            ImageScale = ImageScale,
            ImageRotation = ImageRotation,
            IcoSizes = [.. IcoSizes],
            PdfPageSizeMode = PdfPageSizeMode,
            PdfScalePercent = PdfScalePercent,
            PdfCustomWidthMm = PdfCustomWidthMm,
            PdfCustomHeightMm = PdfCustomHeightMm,
            PdfOrientation = PdfOrientation,
            PdfFitMode = PdfFitMode,
            PdfMarginMm = PdfMarginMm,
            PdfRotation = PdfRotation,
            PdfCompressImages = PdfCompressImages,
            PdfMaxImageDimension = PdfMaxImageDimension,
            OutputDestinationTemplate = OutputDestinationTemplate,
            InputPostConversionAction = InputPostConversionAction,
            CopyOutputToClipboard = CopyOutputToClipboard
        };
    }
}

[XmlRoot("PresetBundle")]
public sealed class PresetBundle
{
    public string ExportedBy { get; set; } = "AllConvert";
    public string Version { get; set; } = "2.2.0";

    [XmlArray("Presets")]
    [XmlArrayItem("ConversionPreset")]
    public List<ConversionPreset> Presets { get; set; } = [];
}
