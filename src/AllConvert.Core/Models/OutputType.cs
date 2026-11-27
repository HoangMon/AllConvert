namespace AllConvert.Core.Models;

public enum OutputCategory
{
    Audio,
    Video,
    Image,
    Document
}

public enum OutputType
{
    // Audio
    Mp3,
    Flac,
    Aac,
    Ogg,
    Wav,
    Opus,
    M4a,

    // Video
    Mp4,
    Mkv,
    Webm,
    Avi,
    Ogv,
    Gif,

    // Image
    Png,
    Jpg,
    Webp,
    Avif,
    Ico,
    Bmp,
    Tiff,

    // Document
    Pdf
}

public sealed record InputCategoryCatalog(string CategoryName, IReadOnlyList<string> Extensions);

public static class OutputTypeMetadata
{
    public static readonly string[] AudioInputs =
    [
        "3gp", "3gpp", "aac", "aiff", "ape", "avi", "bik", "cda", "flac", "flv",
        "gif", "m4a", "m4b", "m4v", "mkv", "mov", "mp3", "mp4", "mpg", "mpeg",
        "oga", "ogg", "ogv", "opus", "rm", "ts", "vob", "wav", "webm", "wma", "wmv"
    ];

    public static readonly string[] VideoInputs =
    [
        "3gp", "3gpp", "avi", "bik", "flv", "gif", "m4v", "mkv", "mov", "mp4",
        "mpg", "mpeg", "ogv", "rm", "ts", "vob", "webm", "wmv"
    ];

    public static readonly string[] ImageInputs =
    [
        "arw", "avif", "bmp", "cr2", "dds", "dng", "exr", "gif", "heic", "heif",
        "ico", "jfif", "jpeg", "jpg", "nef", "pdf", "png", "psd", "raf", "svg",
        "tga", "tif", "tiff", "webp"
    ];

    public static readonly string[] DocumentOnlyInputs =
    [
        "csv", "doc", "docx", "htm", "html", "md", "odp", "ods", "odt",
        "ppt", "pptx", "rtf", "txt", "xls", "xlsx"
    ];

    public static IReadOnlyList<InputCategoryCatalog> GetInputCatalog() =>
    [
        new("Audio", ["aac", "aiff", "ape", "cda", "flac", "m4a", "m4b", "mp3", "oga", "ogg", "opus", "wav", "wma"]),
        new("Video", VideoInputs),
        new("Image", ImageInputs.Where(x => x != "pdf").ToArray()),
        new("Document", ["pdf", .. DocumentOnlyInputs])
    ];

    public static OutputCategory GetCategory(OutputType type) => type switch
    {
        OutputType.Mp3 or OutputType.Flac or OutputType.Aac or OutputType.Ogg
            or OutputType.Wav or OutputType.Opus or OutputType.M4a => OutputCategory.Audio,
        OutputType.Mp4 or OutputType.Mkv or OutputType.Webm or OutputType.Avi
            or OutputType.Ogv or OutputType.Gif => OutputCategory.Video,
        OutputType.Png or OutputType.Jpg or OutputType.Webp or OutputType.Avif
            or OutputType.Ico or OutputType.Bmp or OutputType.Tiff => OutputCategory.Image,
        OutputType.Pdf => OutputCategory.Document,
        _ => OutputCategory.Image
    };

    public static string GetExtension(OutputType type) => type switch
    {
        OutputType.Mp3 => "mp3",
        OutputType.Flac => "flac",
        OutputType.Aac => "aac",
        OutputType.Ogg => "ogg",
        OutputType.Wav => "wav",
        OutputType.Opus => "opus",
        OutputType.M4a => "m4a",
        OutputType.Mp4 => "mp4",
        OutputType.Mkv => "mkv",
        OutputType.Webm => "webm",
        OutputType.Avi => "avi",
        OutputType.Ogv => "ogv",
        OutputType.Gif => "gif",
        OutputType.Png => "png",
        OutputType.Jpg => "jpg",
        OutputType.Webp => "webp",
        OutputType.Avif => "avif",
        OutputType.Ico => "ico",
        OutputType.Bmp => "bmp",
        OutputType.Tiff => "tiff",
        OutputType.Pdf => "pdf",
        _ => "dat"
    };

    public static string GetDisplayName(OutputType type) => type switch
    {
        OutputType.Mp3 => "MP3 Audio (.mp3)",
        OutputType.Flac => "FLAC Lossless Audio (.flac)",
        OutputType.Aac => "AAC Audio (.aac)",
        OutputType.Ogg => "Ogg Vorbis Audio (.ogg)",
        OutputType.Wav => "WAV PCM Audio (.wav)",
        OutputType.Opus => "Opus Audio (.opus)",
        OutputType.M4a => "M4A Audio (.m4a)",
        OutputType.Mp4 => "MP4 Video H.264 (.mp4)",
        OutputType.Mkv => "Matroska Video H.264 (.mkv)",
        OutputType.Webm => "WebM Video VP9 (.webm)",
        OutputType.Avi => "AVI Video (.avi)",
        OutputType.Ogv => "Ogg Theora Video (.ogv)",
        OutputType.Gif => "Animated GIF (.gif)",
        OutputType.Png => "PNG Image (.png)",
        OutputType.Jpg => "JPEG Image (.jpg)",
        OutputType.Webp => "WebP Image (.webp)",
        OutputType.Avif => "AVIF Image (.avif)",
        OutputType.Ico => "Windows Icon (.ico)",
        OutputType.Bmp => "Bitmap Image (.bmp)",
        OutputType.Tiff => "TIFF Image (.tiff)",
        OutputType.Pdf => "PDF Document (.pdf)",
        _ => type.ToString()
    };

    public static IReadOnlyList<string> GetDefaultCompatibleInputs(OutputType type) => GetCategory(type) switch
    {
        OutputCategory.Audio => AudioInputs,
        OutputCategory.Video => VideoInputs,
        OutputCategory.Image => ImageInputs,
        OutputCategory.Document => ["pdf", .. DocumentOnlyInputs, .. ImageInputs.Where(x => x != "pdf")],
        _ => []
    };

    public static bool RequiresFfmpeg(OutputType outputType, string inputExtension)
    {
        var category = GetCategory(outputType);
        if (category is OutputCategory.Audio)
        {
            return true;
        }

        if (category is OutputCategory.Video)
        {
            // Animated GIF from static images can be handled by Magick.NET, while video->GIF uses FFmpeg
            var normIn = NormalizeExtension(inputExtension);
            if (outputType == OutputType.Gif && ImageInputs.Contains(normIn) && !VideoInputs.Contains(normIn))
            {
                return false;
            }
            return true;
        }

        return false;
    }

    public static string NormalizeExtension(string extensionOrPath)
    {
        if (string.IsNullOrWhiteSpace(extensionOrPath))
        {
            return string.Empty;
        }

        var ext = extensionOrPath.Contains('.') && (extensionOrPath.Contains('\\') || extensionOrPath.Contains('/') || !extensionOrPath.StartsWith('.'))
            ? Path.GetExtension(extensionOrPath)
            : extensionOrPath;

        if (string.IsNullOrEmpty(ext))
        {
            ext = extensionOrPath;
        }

        return ext.Trim().TrimStart('.').ToLowerInvariant();
    }
}
