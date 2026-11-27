using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

public static class DefaultPresetsFactory
{
    public static List<ConversionPreset> CreateDefaultPresets()
    {
        return
        [
            // Audio root presets
            Create("To Mp3", OutputType.Mp3, qAudio: 78),
            Create("To Flac", OutputType.Flac, qAudio: 100),
            Create("To Wav", OutputType.Wav, qAudio: 100),
            Create("To Ogg", OutputType.Ogg, qAudio: 75),
            Create("To Aac", OutputType.Aac, qAudio: 78),

            // Video root presets
            Create("To Mp4", OutputType.Mp4, qVideo: 74),
            Create("To Mkv", OutputType.Mkv, qVideo: 74),
            Create("To Webm", OutputType.Webm, qVideo: 72),
            Create("To Avi", OutputType.Avi, qVideo: 70),
            Create("To Gif", OutputType.Gif, videoScale: 75, gifFps: 15),

            // Image root presets
            Create("To Png", OutputType.Png, qImage: 95),
            Create("To Jpg", OutputType.Jpg, qImage: 85),
            Create("To Webp", OutputType.Webp, qImage: 85),
            Create("To Avif", OutputType.Avif, qImage: 80),
            Create("To Ico", OutputType.Ico, qImage: 95),

            // Document root preset
            Create("To Pdf", OutputType.Pdf, qImage: 90),

            // PDF Resize & Compression presets
            .. CreatePdfToolPresets(),

            // Organized preset folders (matching FileConverter v2.0+ preset folder capability)
            Create("Mp4 Scale 50%", OutputType.Mp4, folder: "Video Tools", qVideo: 70, videoScale: 50),
            Create("Mp4 Scale 25%", OutputType.Mp4, folder: "Video Tools", qVideo: 68, videoScale: 25),
            Create("Mp4 Rotate 90° CW", OutputType.Mp4, folder: "Video Tools", qVideo: 74, videoRotation: RotationAngle.Rotate90),

            Create("Jpg Scale 50%", OutputType.Jpg, folder: "Image Resize", qImage: 82, imageScale: 50),
            Create("Png Scale 50%", OutputType.Png, folder: "Image Resize", qImage: 90, imageScale: 50),
            Create("Webp Scale 25%", OutputType.Webp, folder: "Image Resize", qImage: 80, imageScale: 25),

            Create("Mp3 Speed 1.25x", OutputType.Mp3, folder: "Audio Effects", qAudio: 78, audioSpeed: 1.25),
            Create("Mp3 Pitch -2 Semitones", OutputType.Mp3, folder: "Audio Effects", qAudio: 78, audioPitch: -2.0)
        ];
    }

    public static List<ConversionPreset> CreatePdfToolPresets()
    {
        return
        [
            new ConversionPreset
            {
                Name = "PDF Resize to A4",
                FolderPath = "PDF Tools",
                OutputType = OutputType.Pdf,
                InputTypes = ["pdf", "png", "jpg", "jpeg", "webp", "avif", "bmp", "tif", "tiff"],
                PdfPageSizeMode = PdfPageSizeMode.A4,
                PdfOrientation = PdfPageOrientation.Auto,
                PdfFitMode = PdfFitMode.FitCenter,
                PdfMarginMm = 5.0,
                ImageQuality = 88,
                OutputDestinationTemplate = "(p)(f)_A4"
            },
            new ConversionPreset
            {
                Name = "PDF Resize to A5",
                FolderPath = "PDF Tools",
                OutputType = OutputType.Pdf,
                InputTypes = ["pdf", "png", "jpg", "jpeg", "webp"],
                PdfPageSizeMode = PdfPageSizeMode.A5,
                PdfOrientation = PdfPageOrientation.Auto,
                PdfFitMode = PdfFitMode.FitCenter,
                PdfMarginMm = 4.0,
                ImageQuality = 85,
                OutputDestinationTemplate = "(p)(f)_A5"
            },
            new ConversionPreset
            {
                Name = "PDF Scale 50%",
                FolderPath = "PDF Tools",
                OutputType = OutputType.Pdf,
                InputTypes = ["pdf"],
                PdfPageSizeMode = PdfPageSizeMode.ScalePercent,
                PdfScalePercent = 50,
                ImageQuality = 85,
                OutputDestinationTemplate = "(p)(f)_50pct"
            },
            new ConversionPreset
            {
                Name = "PDF Compress (Giảm dung lượng)",
                FolderPath = "PDF Tools",
                OutputType = OutputType.Pdf,
                InputTypes = ["pdf"],
                PdfPageSizeMode = PdfPageSizeMode.ScalePercent,
                PdfScalePercent = 100,
                PdfCompressImages = true,
                PdfMaxImageDimension = 1600,
                ImageQuality = 65,
                OutputDestinationTemplate = "(p)(f)_compressed"
            }
        ];
    }

    private static ConversionPreset Create(
        string name,
        OutputType outputType,
        string folder = "",
        int qAudio = 75,
        int qVideo = 72,
        int qImage = 85,
        int videoScale = 100,
        int imageScale = 100,
        int gifFps = 15,
        RotationAngle videoRotation = RotationAngle.None,
        double audioSpeed = 1.0,
        double audioPitch = 0.0)
    {
        return new ConversionPreset
        {
            Name = name,
            FolderPath = folder,
            OutputType = outputType,
            InputTypes = [.. OutputTypeMetadata.GetDefaultCompatibleInputs(outputType)],
            AudioQuality = qAudio,
            VideoQuality = qVideo,
            ImageQuality = qImage,
            VideoScale = videoScale,
            ImageScale = imageScale,
            GifFps = gifFps,
            VideoRotation = videoRotation,
            AudioSpeedFactor = audioSpeed,
            AudioPitchSemitones = audioPitch,
            OutputDestinationTemplate = "(p)(f)"
        };
    }
}
