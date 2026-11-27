using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AllConvert.Core.Models;
using AllConvert.Core.Services;
using ImageMagick;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace AllConvert.Core.Engines;

public sealed partial class DocumentConversionEngine
{
    private const double MmToPoint = 72.0 / 25.4;
    private static readonly object FontInitLock = new();
    private static bool _fontResolverInitialized;

    private static readonly HashSet<string> WordExtensions = new(StringComparer.OrdinalIgnoreCase)
        { "doc", "docx", "odt", "rtf" };

    private static readonly HashSet<string> ExcelExtensions = new(StringComparer.OrdinalIgnoreCase)
        { "xls", "xlsx", "ods" };

    private static readonly HashSet<string> PowerPointExtensions = new(StringComparer.OrdinalIgnoreCase)
        { "ppt", "pptx", "odp" };

    private static readonly HashSet<string> PlainTextExtensions = new(StringComparer.OrdinalIgnoreCase)
        { "txt", "md", "csv", "html", "htm" };

    [GeneratedRegex(@"<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagRegex();

    public Task ConvertAsync(ConversionJob job, CancellationToken cancellationToken)
    {
        return Task.Run(() => ExecuteConversion(job, cancellationToken), cancellationToken);
    }

    public static (double WidthPt, double HeightPt) ResolveTargetPageSizePoints(
        ConversionPreset preset,
        double effectiveSourceWidthPt,
        double effectiveSourceHeightPt)
    {
        if (preset.PdfPageSizeMode == PdfPageSizeMode.ScalePercent)
        {
            var scale = Math.Clamp(preset.PdfScalePercent, 5, 1000) / 100.0;
            var scaledW = Math.Max(36.0, effectiveSourceWidthPt * scale);
            var scaledH = Math.Max(36.0, effectiveSourceHeightPt * scale);
            return ApplyOrientation(scaledW, scaledH, effectiveSourceWidthPt, effectiveSourceHeightPt, preset.PdfOrientation, preserveRawWhenAuto: true);
        }

        var (widthMm, heightMm) = preset.PdfPageSizeMode switch
        {
            PdfPageSizeMode.A3 => (297.0, 420.0),
            PdfPageSizeMode.A4 => (210.0, 297.0),
            PdfPageSizeMode.A5 => (148.0, 210.0),
            PdfPageSizeMode.B5 => (176.0, 250.0),
            PdfPageSizeMode.Letter => (215.9, 279.4),
            PdfPageSizeMode.Legal => (215.9, 355.6),
            PdfPageSizeMode.CustomMm => (Math.Max(10.0, preset.PdfCustomWidthMm), Math.Max(10.0, preset.PdfCustomHeightMm)),
            _ => (210.0, 297.0)
        };

        var baseW = widthMm * MmToPoint;
        var baseH = heightMm * MmToPoint;
        return ApplyOrientation(baseW, baseH, effectiveSourceWidthPt, effectiveSourceHeightPt, preset.PdfOrientation, preserveRawWhenAuto: preset.PdfPageSizeMode == PdfPageSizeMode.CustomMm);
    }

    private static (double WidthPt, double HeightPt) ApplyOrientation(
        double wPt,
        double hPt,
        double srcW,
        double srcH,
        PdfPageOrientation orientation,
        bool preserveRawWhenAuto)
    {
        var minSide = Math.Min(wPt, hPt);
        var maxSide = Math.Max(wPt, hPt);

        return orientation switch
        {
            PdfPageOrientation.Portrait => (minSide, maxSide),
            PdfPageOrientation.Landscape => (maxSide, minSide),
            _ => preserveRawWhenAuto
                ? (wPt, hPt)
                : (srcW > srcH ? (maxSide, minSide) : (minSide, maxSide))
        };
    }

    private static void ExecuteConversion(ConversionJob job, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var preset = job.Preset;
        var inputExt = OutputTypeMetadata.NormalizeExtension(job.InputFilePath);

        var outPath = OutputPathTemplateEngine.ResolveOutputPath(
            job.InputFilePath,
            OutputType.Pdf,
            preset.OutputDestinationTemplate);

        var outDir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        job.OutputFilePath = outPath;

        if (inputExt == "pdf")
        {
            ConvertAndResizePdf(job, outPath, ct);
        }
        else if (OutputTypeMetadata.ImageInputs.Contains(inputExt))
        {
            ConvertImageToPdf(job, outPath, ct);
        }
        else if (PlainTextExtensions.Contains(inputExt))
        {
            ConvertTextToPdf(job, inputExt, outPath, ct);
        }
        else if (WordExtensions.Contains(inputExt) || ExcelExtensions.Contains(inputExt) || PowerPointExtensions.Contains(inputExt))
        {
            ConvertOfficeToPdf(job, inputExt, outPath, ct);
        }
        else
        {
            throw new NotSupportedException($"Unsupported input extension '.{inputExt}' for PDF conversion.");
        }

        job.GeneratedFiles.Add(outPath);
        job.UpdateProgress(1.0, "Done");
    }

    private static void ConvertAndResizePdf(ConversionJob job, string outPath, CancellationToken ct)
    {
        var preset = job.Preset;
        job.UpdateProgress(0.10, LocalizationService.Instance["Prog_OpeningPdf"]);

        var needsGeometryTransform =
            preset.PdfPageSizeMode != PdfPageSizeMode.ScalePercent ||
            preset.PdfScalePercent != 100 ||
            preset.PdfOrientation != PdfPageOrientation.Auto ||
            preset.PdfMarginMm > 0.01 ||
            preset.PdfRotation != RotationAngle.None;

        string? tempOptimizedPdf = null;
        var sourcePdfForForm = job.InputFilePath;

        try
        {
            // Step 1: Optimize embedded JPEG images & Flate streams if requested
            if (preset.PdfCompressImages)
            {
                job.UpdateProgress(0.20, LocalizationService.Instance["Prog_OptimizingPdfImages"]);
                using var editableDoc = PdfReader.Open(job.InputFilePath, PdfDocumentOpenMode.Modify);
                ConfigurePdfCompressionOptions(editableDoc);
                var shrunkCount = OptimizeEmbeddedPdfImages(editableDoc, preset, ct);
                DiagnosticsLogger.Instance.Info($"Optimized {shrunkCount} embedded image stream(s) in '{job.InputFileName}'.");

                if (!needsGeometryTransform)
                {
                    editableDoc.Save(outPath);
                    return;
                }

                tempOptimizedPdf = Path.Combine(Path.GetTempPath(), $"AllConvert_PdfOpt_{Guid.NewGuid():N}.pdf");
                editableDoc.Save(tempOptimizedPdf);
                sourcePdfForForm = tempOptimizedPdf;
            }
            else if (!needsGeometryTransform)
            {
                File.Copy(job.InputFilePath, outPath, overwrite: true);
                return;
            }

            // Step 2: Resize / re-layout every PDF page preserving vector text & shapes via XPdfForm
            using var form = XPdfForm.FromFile(sourcePdfForForm);
            var totalPages = form.PageCount;
            if (totalPages <= 0)
            {
                throw new InvalidOperationException("Input PDF has no pages.");
            }

            using var outPdf = new PdfDocument();
            outPdf.Info.Creator = "AllConvert";
            ConfigurePdfCompressionOptions(outPdf);

            var marginPt = Math.Clamp(preset.PdfMarginMm, 0.0, 100.0) * MmToPoint;
            var swapAxes = preset.PdfRotation is RotationAngle.Rotate90 or RotationAngle.Rotate270;

            for (var pageIdx = 1; pageIdx <= totalPages; pageIdx++)
            {
                ct.ThrowIfCancellationRequested();
                form.PageNumber = pageIdx;

                var rawSrcW = Math.Max(18.0, form.PointWidth);
                var rawSrcH = Math.Max(18.0, form.PointHeight);
                var effectiveSrcW = swapAxes ? rawSrcH : rawSrcW;
                var effectiveSrcH = swapAxes ? rawSrcW : rawSrcH;

                var (targetW, targetH) = ResolveTargetPageSizePoints(preset, effectiveSrcW, effectiveSrcH);
                var page = outPdf.AddPage();
                page.Width = XUnit.FromPoint(targetW);
                page.Height = XUnit.FromPoint(targetH);

                var availW = Math.Max(18.0, targetW - marginPt * 2.0);
                var availH = Math.Max(18.0, targetH - marginPt * 2.0);

                double destX, destY, destW, destH;
                if (preset.PdfFitMode == PdfFitMode.Stretch)
                {
                    destW = availW;
                    destH = availH;
                    destX = marginPt;
                    destY = marginPt;
                }
                else
                {
                    var fitScale = Math.Min(availW / effectiveSrcW, availH / effectiveSrcH);
                    destW = effectiveSrcW * fitScale;
                    destH = effectiveSrcH * fitScale;
                    destX = (targetW - destW) / 2.0;
                    destY = (targetH - destH) / 2.0;
                }

                using var gfx = XGraphics.FromPdfPage(page);
                var state = gfx.Save();
                gfx.TranslateTransform(destX + destW / 2.0, destY + destH / 2.0);
                if (preset.PdfRotation != RotationAngle.None)
                {
                    gfx.RotateTransform((double)(int)preset.PdfRotation);
                }

                var drawW = swapAxes ? destH : destW;
                var drawH = swapAxes ? destW : destH;
                gfx.DrawImage(form, -drawW / 2.0, -drawH / 2.0, drawW, drawH);
                gfx.Restore(state);

                var baseProg = preset.PdfCompressImages ? 0.45 : 0.15;
                var spanProg = preset.PdfCompressImages ? 0.50 : 0.80;
                job.UpdateProgress(baseProg + spanProg * ((double)pageIdx / totalPages), LocalizationService.Instance.Format("Prog_ResizingPdfPage", pageIdx, totalPages));
            }

            outPdf.Save(outPath);
        }
        finally
        {
            if (!string.IsNullOrEmpty(tempOptimizedPdf) && File.Exists(tempOptimizedPdf))
            {
                try { File.Delete(tempOptimizedPdf); } catch { }
            }
        }
    }

    private static int OptimizeEmbeddedPdfImages(PdfDocument doc, ConversionPreset preset, CancellationToken ct)
    {
        var optimizedCount = 0;
        var quality = (uint)Math.Clamp(preset.ImageQuality, 15, 95);
        var maxDim = preset.PdfMaxImageDimension;

        foreach (var obj in doc.Internals.GetAllObjects())
        {
            ct.ThrowIfCancellationRequested();
            if (obj is not PdfDictionary dict) continue;
            if (!string.Equals(dict.Elements.GetName("/Subtype"), "/Image", StringComparison.Ordinal)) continue;
            if (dict.Elements.ContainsKey("/SMask") || dict.Elements.ContainsKey("/Mask")) continue;

            var filter = dict.Elements.GetName("/Filter");
            if (!string.Equals(filter, "/DCTDecode", StringComparison.Ordinal)) continue;

            var rawBytes = dict.Stream?.Value;
            if (rawBytes is null || rawBytes.Length < 2048) continue;

            try
            {
                using var img = new MagickImage(rawBytes);
                if (img.ColorSpace == ColorSpace.CMYK) continue;

                if (maxDim > 0 && (img.Width > maxDim || img.Height > maxDim))
                {
                    img.Resize(new MagickGeometry((uint)maxDim, (uint)maxDim) { IgnoreAspectRatio = false });
                }

                img.Quality = quality;
                using var ms = new MemoryStream();
                img.Write(ms, MagickFormat.Jpg);
                var recompressed = ms.ToArray();

                if (recompressed.Length < rawBytes.Length)
                {
                    dict.Stream!.Value = recompressed;
                    dict.Elements.SetInteger("/Width", (int)img.Width);
                    dict.Elements.SetInteger("/Height", (int)img.Height);
                    dict.Elements.SetInteger("/Length", recompressed.Length);
                    optimizedCount++;
                }
            }
            catch
            {
                // Keep original image stream untouched if unusual encoding
            }
        }

        return optimizedCount;
    }

    private static void ConfigurePdfCompressionOptions(PdfDocument doc)
    {
        doc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
        doc.Options.CompressContentStreams = true;
        doc.Options.NoCompression = false;
    }

    private static void ConvertImageToPdf(ConversionJob job, string outPath, CancellationToken ct)
    {
        var preset = job.Preset;
        job.UpdateProgress(0.20, "Loading image frames...");

        using var collection = new MagickImageCollection(job.InputFilePath);
        if (collection.Count == 0)
        {
            throw new InvalidOperationException("No readable image data found.");
        }

        using var pdf = new PdfDocument();
        pdf.Info.Title = Path.GetFileNameWithoutExtension(job.InputFilePath);
        pdf.Info.Creator = "AllConvert";
        ConfigurePdfCompressionOptions(pdf);

        var marginPt = Math.Clamp(preset.PdfMarginMm, 0.0, 100.0) * MmToPoint;

        for (var i = 0; i < collection.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var frame = new MagickImage(collection[i]);
            frame.AutoOrient();

            var effectiveRot = preset.PdfRotation != RotationAngle.None ? preset.PdfRotation : preset.ImageRotation;
            if (effectiveRot != RotationAngle.None)
            {
                frame.Rotate((double)(int)effectiveRot);
            }

            if (preset.ImageScale != 100 && preset.ImageScale > 0)
            {
                frame.Resize(new Percentage(preset.ImageScale));
            }

            if (preset.PdfCompressImages && preset.PdfMaxImageDimension > 0 &&
                (frame.Width > preset.PdfMaxImageDimension || frame.Height > preset.PdfMaxImageDimension))
            {
                var maxD = (uint)preset.PdfMaxImageDimension;
                frame.Resize(new MagickGeometry(maxD, maxD) { IgnoreAspectRatio = false });
            }

            if (frame.HasAlpha)
            {
                frame.ColorAlpha(MagickColors.White);
            }

            frame.Quality = (uint)Math.Clamp(preset.ImageQuality, 15, 100);

            using var imgStream = new MemoryStream();
            frame.Write(imgStream, MagickFormat.Jpg);
            imgStream.Position = 0;

            var naturalW = Math.Max(72.0, frame.Width * 72.0 / 96.0);
            var naturalH = Math.Max(72.0, frame.Height * 72.0 / 96.0);
            var (targetW, targetH) = ResolveTargetPageSizePoints(preset, naturalW, naturalH);

            var page = pdf.AddPage();
            page.Width = XUnit.FromPoint(targetW);
            page.Height = XUnit.FromPoint(targetH);

            var availW = Math.Max(18.0, targetW - marginPt * 2.0);
            var availH = Math.Max(18.0, targetH - marginPt * 2.0);

            double drawX, drawY, drawW, drawH;
            if (preset.PdfFitMode == PdfFitMode.Stretch)
            {
                drawW = availW;
                drawH = availH;
                drawX = marginPt;
                drawY = marginPt;
            }
            else
            {
                var ratio = Math.Min(availW / naturalW, availH / naturalH);
                drawW = naturalW * ratio;
                drawH = naturalH * ratio;
                drawX = (targetW - drawW) / 2.0;
                drawY = (targetH - drawH) / 2.0;
            }

            using var gfx = XGraphics.FromPdfPage(page);
            using var xImg = XImage.FromStream(imgStream);
            gfx.DrawImage(xImg, drawX, drawY, drawW, drawH);

            job.UpdateProgress(0.2 + 0.7 * ((i + 1.0) / collection.Count), $"Embedding page {i + 1}/{collection.Count}...");
        }

        pdf.Save(outPath);
    }

    private static void ConvertTextToPdf(ConversionJob job, string inputExt, string outPath, CancellationToken ct)
    {
        EnsureFontResolverInitialized();
        var preset = job.Preset;
        job.UpdateProgress(0.25, "Formatting document...");

        var rawText = File.ReadAllText(job.InputFilePath);
        if (inputExt is "html" or "htm")
        {
            rawText = System.Net.WebUtility.HtmlDecode(
                HtmlTagRegex().Replace(rawText.Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase)
                                              .Replace("</p>", "\n\n", StringComparison.OrdinalIgnoreCase), string.Empty));
        }

        using var pdf = new PdfDocument();
        pdf.Info.Title = Path.GetFileNameWithoutExtension(job.InputFilePath);
        pdf.Info.Creator = "AllConvert";
        ConfigurePdfCompressionOptions(pdf);

        var fontFamily = inputExt == "csv" ? "Consolas" : "Segoe UI";
        var bodyFont = new XFont(fontFamily, 10.5, XFontStyleEx.Regular);
        var headingFont = new XFont(fontFamily, 14, XFontStyleEx.Bold);

        var (docPageW, docPageH) = preset.PdfPageSizeMode == PdfPageSizeMode.ScalePercent
            ? ResolveTargetPageSizePoints(preset, 595.0, 842.0)
            : ResolveTargetPageSizePoints(preset, 595.0, 842.0);

        var margin = preset.PdfMarginMm > 0 ? Math.Max(24.0, preset.PdfMarginMm * MmToPoint) : 48.0;
        const double lineHeight = 15.5;

        PdfPage? page = null;
        XGraphics? gfx = null;
        double y = margin;
        double maxWidth = 0;
        double maxY = 0;

        void StartNewPage()
        {
            gfx?.Dispose();
            page = pdf.AddPage();
            page.Width = XUnit.FromPoint(docPageW);
            page.Height = XUnit.FromPoint(docPageH);
            gfx = XGraphics.FromPdfPage(page);
            y = margin;
            maxWidth = Math.Max(72.0, page.Width.Point - margin * 2);
            maxY = page.Height.Point - margin;
        }

        StartNewPage();

        try
        {
            var lines = rawText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var idx = 0; idx < lines.Length; idx++)
            {
                ct.ThrowIfCancellationRequested();
                var line = lines[idx];
                var isHeading = inputExt == "md" && line.StartsWith('#');
                var activeFont = isHeading ? headingFont : bodyFont;
                var displayLine = isHeading ? line.TrimStart('#', ' ') : line;

                if (string.IsNullOrWhiteSpace(displayLine))
                {
                    y += lineHeight * 0.75;
                    if (y > maxY) StartNewPage();
                    continue;
                }

                var wrapped = WrapLine(gfx!, displayLine, activeFont, maxWidth);
                foreach (var segment in wrapped)
                {
                    if (y + lineHeight > maxY)
                    {
                        StartNewPage();
                    }

                    gfx!.DrawString(segment, activeFont, XBrushes.Black, new XPoint(margin, y + 10));
                    y += isHeading ? lineHeight * 1.35 : lineHeight;
                }
            }
        }
        finally
        {
            gfx?.Dispose();
        }

        job.UpdateProgress(0.85, "Writing PDF...");
        pdf.Save(outPath);
    }

    private static List<string> WrapLine(XGraphics gfx, string text, XFont font, double maxWidth)
    {
        var result = new List<string>();
        var words = text.Split(' ');
        var current = string.Empty;

        foreach (var word in words)
        {
            var candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
            if (gfx.MeasureString(candidate, font).Width <= maxWidth)
            {
                current = candidate;
            }
            else
            {
                if (!string.IsNullOrEmpty(current))
                {
                    result.Add(current);
                }
                current = word;
            }
        }

        if (!string.IsNullOrEmpty(current))
        {
            result.Add(current);
        }

        return result;
    }

    private static void ConvertOfficeToPdf(ConversionJob job, string inputExt, string outPath, CancellationToken ct)
    {
        job.UpdateProgress(0.20, "Opening Office converter...");

        var preset = job.Preset;
        var needsPostResize = preset.PdfPageSizeMode != PdfPageSizeMode.ScalePercent ||
                              preset.PdfScalePercent != 100 ||
                              preset.PdfMarginMm > 0.01 ||
                              preset.PdfRotation != RotationAngle.None;

        var targetOfficePdf = needsPostResize
            ? Path.Combine(Path.GetTempPath(), $"AllConvert_OfficeRaw_{Guid.NewGuid():N}.pdf")
            : outPath;

        try
        {
            var converted = false;
            if (OperatingSystem.IsWindows())
            {
                if (WordExtensions.Contains(inputExt) && TryConvertWithWordCom(job.InputFilePath, targetOfficePdf))
                {
                    converted = true;
                }
                else if (ExcelExtensions.Contains(inputExt) && TryConvertWithExcelCom(job.InputFilePath, targetOfficePdf))
                {
                    converted = true;
                }
                else if (PowerPointExtensions.Contains(inputExt) && TryConvertWithPowerPointCom(job.InputFilePath, targetOfficePdf))
                {
                    converted = true;
                }
            }

            if (!converted && TryConvertWithLibreOffice(job.InputFilePath, targetOfficePdf, ct))
            {
                converted = true;
            }

            if (!converted)
            {
                throw new InvalidOperationException(
                    $"Converting '.{inputExt}' documents to PDF requires Microsoft Office (Word/Excel/PowerPoint) or LibreOffice installed on this PC.");
            }

            if (needsPostResize)
            {
                var resizeJob = new ConversionJob { InputFilePath = targetOfficePdf, Preset = preset };
                ConvertAndResizePdf(resizeJob, outPath, ct);
            }
        }
        finally
        {
            if (needsPostResize && File.Exists(targetOfficePdf))
            {
                try { File.Delete(targetOfficePdf); } catch { }
            }
        }
    }

    private static bool TryConvertWithWordCom(string inputPath, string outputPath)
    {
        var wordType = Type.GetTypeFromProgID("Word.Application");
        if (wordType is null) return false;

        object? app = null;
        object? docs = null;
        object? doc = null;
        try
        {
            app = Activator.CreateInstance(wordType);
            if (app is null) return false;
            wordType.InvokeMember("Visible", BindingFlags.SetProperty, null, app, [false]);
            wordType.InvokeMember("DisplayAlerts", BindingFlags.SetProperty, null, app, [0]);

            docs = wordType.InvokeMember("Documents", BindingFlags.GetProperty, null, app, null);
            if (docs is null) return false;

            doc = docs.GetType().InvokeMember(
                "Open",
                BindingFlags.InvokeMethod,
                null,
                docs,
                [Path.GetFullPath(inputPath), false, true]);

            if (doc is null) return false;

            doc.GetType().InvokeMember(
                "ExportAsFixedFormat",
                BindingFlags.InvokeMethod,
                null,
                doc,
                [Path.GetFullPath(outputPath), 17, false, 0, 0, 1, 1, 0, true, true, 1]);

            return File.Exists(outputPath);
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Instance.Warn($"Word COM conversion failed: {ex.Message}");
            return false;
        }
        finally
        {
            try { doc?.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, doc, [false]); } catch { }
            try { app?.GetType().InvokeMember("Quit", BindingFlags.InvokeMethod, null, app, [false]); } catch { }
            ReleaseCom(doc);
            ReleaseCom(docs);
            ReleaseCom(app);
        }
    }

    private static bool TryConvertWithExcelCom(string inputPath, string outputPath)
    {
        var excelType = Type.GetTypeFromProgID("Excel.Application");
        if (excelType is null) return false;

        object? app = null;
        object? workbooks = null;
        object? workbook = null;
        try
        {
            app = Activator.CreateInstance(excelType);
            if (app is null) return false;
            excelType.InvokeMember("Visible", BindingFlags.SetProperty, null, app, [false]);
            excelType.InvokeMember("DisplayAlerts", BindingFlags.SetProperty, null, app, [false]);

            workbooks = excelType.InvokeMember("Workbooks", BindingFlags.GetProperty, null, app, null);
            if (workbooks is null) return false;

            workbook = workbooks.GetType().InvokeMember(
                "Open",
                BindingFlags.InvokeMethod,
                null,
                workbooks,
                [Path.GetFullPath(inputPath), 0, true]);

            if (workbook is null) return false;

            workbook.GetType().InvokeMember(
                "ExportAsFixedFormat",
                BindingFlags.InvokeMethod,
                null,
                workbook,
                [0, Path.GetFullPath(outputPath)]);

            return File.Exists(outputPath);
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Instance.Warn($"Excel COM conversion failed: {ex.Message}");
            return false;
        }
        finally
        {
            try { workbook?.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, workbook, [false]); } catch { }
            try { app?.GetType().InvokeMember("Quit", BindingFlags.InvokeMethod, null, app, null); } catch { }
            ReleaseCom(workbook);
            ReleaseCom(workbooks);
            ReleaseCom(app);
        }
    }

    private static bool TryConvertWithPowerPointCom(string inputPath, string outputPath)
    {
        var pptType = Type.GetTypeFromProgID("PowerPoint.Application");
        if (pptType is null) return false;

        object? app = null;
        object? presentations = null;
        object? presentation = null;
        try
        {
            app = Activator.CreateInstance(pptType);
            if (app is null) return false;

            presentations = pptType.InvokeMember("Presentations", BindingFlags.GetProperty, null, app, null);
            if (presentations is null) return false;

            presentation = presentations.GetType().InvokeMember(
                "Open",
                BindingFlags.InvokeMethod,
                null,
                presentations,
                [Path.GetFullPath(inputPath), -1, 0, 0]);

            if (presentation is null) return false;

            presentation.GetType().InvokeMember(
                "SaveAs",
                BindingFlags.InvokeMethod,
                null,
                presentation,
                [Path.GetFullPath(outputPath), 32]);

            return File.Exists(outputPath);
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Instance.Warn($"PowerPoint COM conversion failed: {ex.Message}");
            return false;
        }
        finally
        {
            try { presentation?.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, presentation, null); } catch { }
            try { app?.GetType().InvokeMember("Quit", BindingFlags.InvokeMethod, null, app, null); } catch { }
            ReleaseCom(presentation);
            ReleaseCom(presentations);
            ReleaseCom(app);
        }
    }

    private static bool TryConvertWithLibreOffice(string inputPath, string outputPath, CancellationToken ct)
    {
        var candidates = new[]
        {
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
        };

        var soffice = candidates.FirstOrDefault(File.Exists);
        if (soffice is null) return false;

        var tempDir = Path.Combine(Path.GetTempPath(), $"AllConvert_LO_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = soffice,
                Arguments = $"--headless --convert-to pdf --outdir \"{tempDir}\" \"{inputPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is null) return false;
            proc.WaitForExit(60_000);
            ct.ThrowIfCancellationRequested();

            var produced = Directory.GetFiles(tempDir, "*.pdf").FirstOrDefault();
            if (produced is null) return false;

            File.Move(produced, outputPath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void ReleaseCom(object? obj)
    {
        if (obj is not null && OperatingSystem.IsWindows() && Marshal.IsComObject(obj))
        {
            try { Marshal.FinalReleaseComObject(obj); } catch { }
        }
    }

    private static void EnsureFontResolverInitialized()
    {
        lock (FontInitLock)
        {
            if (_fontResolverInitialized) return;
            GlobalFontSettings.FontResolver ??= new WindowsSystemFontResolver();
            _fontResolverInitialized = true;
        }
    }

    private sealed class WindowsSystemFontResolver : IFontResolver
    {
        public byte[]? GetFont(string faceName)
        {
            var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            var file = faceName switch
            {
                "Consolas#Bold" => "consolab.ttf",
                "Consolas#Regular" => "consola.ttf",
                "SegoeUI#Bold" => "segoeuib.ttf",
                _ => "segoeui.ttf"
            };

            var fullPath = Path.Combine(fontsDir, file);
            if (File.Exists(fullPath))
            {
                return File.ReadAllBytes(fullPath);
            }

            var arial = Path.Combine(fontsDir, "arial.ttf");
            return File.Exists(arial) ? File.ReadAllBytes(arial) : null;
        }

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            var isMono = familyName.Contains("Consolas", StringComparison.OrdinalIgnoreCase) ||
                         familyName.Contains("Courier", StringComparison.OrdinalIgnoreCase);

            var prefix = isMono ? "Consolas" : "SegoeUI";
            var weight = isBold ? "Bold" : "Regular";
            return new FontResolverInfo($"{prefix}#{weight}");
        }
    }
}
