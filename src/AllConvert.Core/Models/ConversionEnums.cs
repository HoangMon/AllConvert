namespace AllConvert.Core.Models;

public enum AudioEncodingMode
{
    VbrQuality,
    CbrBitrate
}

public enum AudioChannelMode
{
    Auto,
    Mono,
    Stereo
}

public enum VideoEncodingSpeed
{
    UltraFast,
    SuperFast,
    VeryFast,
    Faster,
    Fast,
    Medium,
    Slow,
    Slower,
    VerySlow
}

public enum HardwareAccelerationMode
{
    Off,
    Auto,
    NvidiaNvenc,
    AmdAmf,
    IntelQsv
}

public enum RotationAngle
{
    None = 0,
    Rotate90 = 90,
    Rotate180 = 180,
    Rotate270 = 270
}

public enum InputPostConversionAction
{
    None,
    MoveToArchive,
    Delete,
    RecycleBin
}

public enum ConversionState
{
    Queued,
    Preparing,
    InProgress,
    Done,
    Failed,
    Canceled
}

public enum PdfPageSizeMode
{
    ScalePercent,
    A4,
    A3,
    A5,
    B5,
    Letter,
    Legal,
    CustomMm
}

public enum PdfPageOrientation
{
    Auto,
    Portrait,
    Landscape
}

public enum PdfFitMode
{
    FitCenter,
    Stretch
}
