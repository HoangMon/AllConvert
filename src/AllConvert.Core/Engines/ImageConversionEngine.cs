using AllConvert.Core.Models;
using AllConvert.Core.Services;
using ImageMagick;
using PDFtoImage;
using SkiaSharp;

namespace AllConvert.Core.Engines;

public sealed class ImageConversionEngine
{
    private const int PdfRenderDpi = 200;

    public Task ConvertAsync(ConversionJob job, CancellationToken cancellationToken)
    {
        return Task.Run(() => ExecuteConversion(job, cancellationToken), cancellationToken);
    }

    private static void ExecuteConversion(ConversionJob job, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var preset = job.Preset;
        var inputExt = OutputTypeMetadata.NormalizeExtension(job.InputFilePath);

        job.UpdateProgress(0.10, LocalizationService.Instance["Prog_ReadingImage"]);

        // Special case 1: Multi-size Windows Icon (.ico)
        if (preset.OutputType == OutputType.Ico)
        {
            ConvertToIco(job, inputExt, ct);
            return;
        }

        // Special case 2: PDF -> Images (self-contained PDFium engine, zero Ghostscript dependency)
        if (inputExt == "pdf")
        {
            ConvertPdfToImages(job, ct);
            return;
        }

        // Special case 3: Multi-frame GIF/WebP -> Animated Image
        if (preset.OutputType == OutputType.Gif || (inputExt == "gif" && preset.OutputType == OutputType.Webp))
        {
            ConvertAnimatedCollection(job, ct);
            return;
        }

        // Standard single-image conversion
        using var image = new MagickImage(job.InputFilePath);
        ct.ThrowIfCancellationRequested();

        job.UpdateProgress(0.35, LocalizationService.Instance["Prog_TransformingImage"]);
        ApplyTransformations(image, preset);

        var targetFormat = MapMagickFormat(preset.OutputType);
        if (preset.OutputType is OutputType.Jpg or OutputType.Bmp && image.HasAlpha)
        {
            image.ColorAlpha(MagickColors.White);
        }

        var outPath = OutputPathTemplateEngine.ResolveOutputPath(
            job.InputFilePath,
            preset.OutputType,
            preset.OutputDestinationTemplate);

        EnsureDirectoryExists(outPath);
        job.OutputFilePath = outPath;
        job.UpdateProgress(0.75, LocalizationService.Instance.Format("Prog_EncodingFormat", OutputTypeMetadata.GetExtension(preset.OutputType)));

        ct.ThrowIfCancellationRequested();
        image.Write(outPath, targetFormat);
        job.GeneratedFiles.Add(outPath);
        job.UpdateProgress(1.0, LocalizationService.Instance["Done"]);
    }

    private static void ConvertPdfToImages(ConversionJob job, CancellationToken ct)
    {
        var preset = job.Preset;
        var renderOptions = CreatePdfRenderOptions();

        using var pdfStream = new FileStream(job.InputFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var pageCount = Conversion.GetPageCount(pdfStream, leaveOpen: true);
        if (pageCount <= 0)
        {
            throw new InvalidOperationException("PDF file contains no readable pages.");
        }

        if (preset.OutputType == OutputType.Gif)
        {
            using var gifCollection = new MagickImageCollection();
            for (var i = 0; i < pageCount; i++)
            {
                ct.ThrowIfCancellationRequested();
                using var pagePngStream = new MemoryStream();
                Conversion.SavePng(pagePngStream, pdfStream, page: (Index)i, leaveOpen: true, options: renderOptions);
                pagePngStream.Position = 0;

                var frame = new MagickImage(pagePngStream, MagickFormat.Png);
                ApplyTransformations(frame, preset);
                frame.AnimationDelay = 80;
                gifCollection.Add(frame);
                job.UpdateProgress(0.15 + 0.70 * ((i + 1.0) / pageCount), LocalizationService.Instance.Format("Prog_RenderedPage", i + 1, pageCount));
            }

            var gifPath = OutputPathTemplateEngine.ResolveOutputPath(
                job.InputFilePath,
                OutputType.Gif,
                preset.OutputDestinationTemplate);
            EnsureDirectoryExists(gifPath);
            job.OutputFilePath = gifPath;
            gifCollection.Write(gifPath, MagickFormat.Gif);
            job.GeneratedFiles.Add(gifPath);
            job.UpdateProgress(1.0, LocalizationService.Instance["Done"]);
            return;
        }

        var template = preset.OutputDestinationTemplate;
        if (pageCount > 1 && !template.Contains("(n:i)", StringComparison.OrdinalIgnoreCase))
        {
            template += " (n:i) of (n:c)";
        }

        var format = MapMagickFormat(preset.OutputType);
        for (var i = 0; i < pageCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var pagePngStream = new MemoryStream();
            Conversion.SavePng(pagePngStream, pdfStream, page: (Index)i, leaveOpen: true, options: renderOptions);
            pagePngStream.Position = 0;

            var pagePath = OutputPathTemplateEngine.ResolveOutputPath(
                job.InputFilePath,
                preset.OutputType,
                template,
                pageIndex: i + 1,
                pageCount: pageCount);

            EnsureDirectoryExists(pagePath);

            // Fast path when exporting PNG with default scale/rotation
            if (preset.OutputType == OutputType.Png &&
                preset.ImageScale == 100 &&
                preset.ImageRotation == RotationAngle.None)
            {
                using var outFs = File.Create(pagePath);
                pagePngStream.CopyTo(outFs);
            }
            else
            {
                using var pageImg = new MagickImage(pagePngStream, MagickFormat.Png);
                ApplyTransformations(pageImg, preset);
                if (preset.OutputType is OutputType.Jpg or OutputType.Bmp && pageImg.HasAlpha)
                {
                    pageImg.ColorAlpha(MagickColors.White);
                }
                pageImg.Write(pagePath, format);
            }

            job.GeneratedFiles.Add(pagePath);
            if (i == 0)
            {
                job.OutputFilePath = pagePath;
            }

            job.UpdateProgress((i + 1.0) / pageCount, LocalizationService.Instance.Format("Prog_RenderedPage", i + 1, pageCount));
        }

        job.UpdateProgress(1.0, LocalizationService.Instance["Done"]);
    }

    private static void ConvertToIco(ConversionJob job, string inputExt, CancellationToken ct)
    {
        var preset = job.Preset;
        using var source = LoadSourceForIco(job.InputFilePath, inputExt);
        source.AutoOrient();

        if (preset.ImageRotation != RotationAngle.None)
        {
            source.Rotate((double)(int)preset.ImageRotation);
        }

        var sizes = (preset.IcoSizes is { Count: > 0 } ? preset.IcoSizes : [16, 32, 48, 64, 128, 256])
            .Where(s => s is >= 16 and <= 256)
            .Distinct()
            .OrderBy(s => s)
            .ToList();

        if (sizes.Count == 0)
        {
            sizes.Add(256);
        }

        using var icoCollection = new MagickImageCollection();
        for (var i = 0; i < sizes.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var size = (uint)sizes[i];
            var frame = new MagickImage(source);
            frame.Resize(new MagickGeometry(size, size) { IgnoreAspectRatio = false });
            frame.BackgroundColor = MagickColors.Transparent;
            frame.Extent(size, size, Gravity.Center);
            frame.Format = MagickFormat.Png;
            icoCollection.Add(frame);
            job.UpdateProgress(0.2 + 0.6 * ((i + 1.0) / sizes.Count), LocalizationService.Instance.Format("Prog_BuildingIco", size));
        }

        var outPath = OutputPathTemplateEngine.ResolveOutputPath(
            job.InputFilePath,
            OutputType.Ico,
            preset.OutputDestinationTemplate);

        EnsureDirectoryExists(outPath);
        job.OutputFilePath = outPath;
        icoCollection.Write(outPath, MagickFormat.Ico);
        job.GeneratedFiles.Add(outPath);
        job.UpdateProgress(1.0, LocalizationService.Instance["Done"]);
    }

    private static MagickImage LoadSourceForIco(string filePath, string inputExt)
    {
        if (inputExt != "pdf")
        {
            return new MagickImage(filePath);
        }

        using var pdfStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var pngStream = new MemoryStream();
        Conversion.SavePng(pngStream, pdfStream, page: (Index)0, leaveOpen: true, options: CreatePdfRenderOptions());
        pngStream.Position = 0;
        return new MagickImage(pngStream, MagickFormat.Png);
    }

    private static void ConvertAnimatedCollection(ConversionJob job, CancellationToken ct)
    {
        var preset = job.Preset;
        using var collection = new MagickImageCollection(job.InputFilePath);
        if (collection.Count == 0)
        {
            throw new InvalidOperationException("Input file contains no readable frames.");
        }

        collection.Coalesce();
        for (var i = 0; i < collection.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            ApplyTransformations(collection[i], preset);
            job.UpdateProgress(0.2 + 0.6 * ((i + 1.0) / collection.Count), LocalizationService.Instance.Format("Prog_ProcessingFrame", i + 1, collection.Count));
        }

        var outPath = OutputPathTemplateEngine.ResolveOutputPath(
            job.InputFilePath,
            preset.OutputType,
            preset.OutputDestinationTemplate);

        EnsureDirectoryExists(outPath);
        job.OutputFilePath = outPath;
        collection.Write(outPath, MapMagickFormat(preset.OutputType));
        job.GeneratedFiles.Add(outPath);
        job.UpdateProgress(1.0, LocalizationService.Instance["Done"]);
    }

    private static RenderOptions CreatePdfRenderOptions() => new()
    {
        Dpi = PdfRenderDpi,
        BackgroundColor = SKColors.White,
        WithAnnotations = true,
        WithFormFill = true,
        WithAspectRatio = true
    };

    private static void ApplyTransformations(IMagickImage<byte> image, ConversionPreset preset)
    {
        image.AutoOrient();

        if (preset.ImageRotation != RotationAngle.None)
        {
            image.Rotate((double)(int)preset.ImageRotation);
        }

        var scale = preset.OutputType == OutputType.Gif ? preset.VideoScale : preset.ImageScale;
        if (scale != 100 && scale > 0)
        {
            image.Resize(new Percentage(scale));
        }

        image.Quality = (uint)Math.Clamp(preset.ImageQuality, 1, 100);
    }

    public static MagickFormat MapMagickFormat(OutputType outputType) => outputType switch
    {
        OutputType.Png => MagickFormat.Png,
        OutputType.Jpg => MagickFormat.Jpg,
        OutputType.Webp => MagickFormat.WebP,
        OutputType.Avif => MagickFormat.Avif,
        OutputType.Ico => MagickFormat.Ico,
        OutputType.Bmp => MagickFormat.Bmp,
        OutputType.Tiff => MagickFormat.Tiff,
        OutputType.Gif => MagickFormat.Gif,
        _ => MagickFormat.Png
    };

    private static void EnsureDirectoryExists(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
