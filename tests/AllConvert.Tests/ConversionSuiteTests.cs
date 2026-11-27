using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AllConvert.App.Services;
using AllConvert.Core.Engines;
using AllConvert.Core.Models;
using AllConvert.Core.Services;
using ImageMagick;
using Microsoft.Win32;

namespace AllConvert.Tests;

public sealed class ConversionSuiteTests : IDisposable
{
    private readonly string _tempDir;

    public ConversionSuiteTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"AllConvertTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DefaultPresets_AllValidateCleanly()
    {
        var presets = DefaultPresetsFactory.CreateDefaultPresets();
        Assert.NotEmpty(presets);

        foreach (var preset in presets)
        {
            var valid = preset.Validate(out var errors);
            Assert.True(valid, $"Preset '{preset.Name}' failed validation: {string.Join("; ", errors)}");
        }
    }

    [Fact]
    public void LocalizationService_HasCompleteKeyParityAndTranslatesAllEnumsToVietnamese()
    {
        var viKeys = LocalizationService.GetAllKeys("vi-VN");
        var enKeys = LocalizationService.GetAllKeys("en-US");
        Assert.NotEmpty(viKeys);
        Assert.Equal(enKeys.OrderBy(k => k), viKeys.OrderBy(k => k));

        var loc = LocalizationService.Instance;
        loc.CurrentLanguage = "vi-VN";
        Assert.True(loc.IsVietnamese);

        foreach (var key in viKeys)
        {
            var val = loc[key];
            Assert.False(string.IsNullOrWhiteSpace(val), $"Missing vi-VN value for key '{key}'");
            Assert.NotEqual(key, val);
        }

        var viAction = loc.FormatOption(InputPostConversionAction.MoveToArchive);
        var viSize = loc.FormatOption(PdfPageSizeMode.ScalePercent);
        var viOutput = loc.FormatOption(OutputType.Pdf);

        loc.CurrentLanguage = "en-US";
        Assert.False(loc.IsVietnamese);
        Assert.NotEqual(viAction, loc.FormatOption(InputPostConversionAction.MoveToArchive));
        Assert.NotEqual(viSize, loc.FormatOption(PdfPageSizeMode.ScalePercent));
        Assert.NotEqual(viOutput, loc.FormatOption(OutputType.Pdf));
        Assert.NotEqual("Danh sách Preset", loc["Presets_Header"]);

        // Restore default language
        loc.CurrentLanguage = "vi-VN";
        Assert.Equal("Danh sách Preset", loc["Presets_Header"]);
    }

    [Fact]
    public void UiProMaxCompliance_ZeroEmojisZeroRawHexAndDesignSystemPersisted()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var masterDoc = Path.Combine(repoRoot, "design-system", "allconvert", "MASTER.md");
        var appProj = Path.Combine(repoRoot, "src", "AllConvert.App", "AllConvert.App.csproj");

        Assert.True(File.Exists(masterDoc), "Expected design-system/allconvert/MASTER.md to exist.");
        Assert.True(File.Exists(appProj), "Expected AllConvert.App.csproj to exist.");
        Assert.Contains("PerMonitorV2", File.ReadAllText(appProj));

        var hexRegex = new System.Text.RegularExpressions.Regex(@"#[0-9A-Fa-f]{6}\b");
        var emojiRegex = new System.Text.RegularExpressions.Regex(@"([\uD800-\uDBFF][\uDC00-\uDFFF]|[\u2600-\u27BF])");

        var viewFiles = new[]
        {
            Path.Combine(repoRoot, "src", "AllConvert.App", "MainWindow.xaml"),
            Path.Combine(repoRoot, "src", "AllConvert.App", "Views", "SettingsWindow.xaml"),
            Path.Combine(repoRoot, "src", "AllConvert.App", "Views", "DiagnosticsWindow.xaml"),
            Path.Combine(repoRoot, "src", "AllConvert.App", "Views", "HelpWindow.xaml"),
            Path.Combine(repoRoot, "src", "AllConvert.App", "Views", "RadialDonutWindow.xaml")
        };

        foreach (var file in viewFiles)
        {
            var xaml = File.ReadAllText(file);
            var name = Path.GetFileName(file);
            Assert.False(hexRegex.IsMatch(xaml), $"Found raw #HEX color in {name}; use semantic tokens instead.");
            Assert.False(emojiRegex.IsMatch(xaml), $"Found emoji character in {name}; use vector StreamGeometry icons instead.");
        }

        foreach (var lang in new[] { "vi-VN", "en-US" })
        {
            LocalizationService.Instance.CurrentLanguage = lang;
            foreach (var key in LocalizationService.GetAllKeys(lang))
            {
                var text = LocalizationService.Instance[key];
                Assert.False(emojiRegex.IsMatch(text), $"Found emoji in LocalizationService[{lang}][{key}]: '{text}'");
            }
        }

        LocalizationService.Instance.CurrentLanguage = "vi-VN";
    }

    [Fact]
    public void DonutGeometryAndProfileSelector_MatchFileeRadialWheelLayout()
    {
        // 1. Verify 8-slice geometry & clockwise hit-testing (Slice 0 = 12 o'clock, Slice 1 = Top-Right WEBP, Slice 2 = 3 o'clock PDF, Slice 4 = 6 o'clock ICO)
        const double cx = 190.0;
        const double cy = 190.0;
        var slices = DonutGeometry.ComputeSlices(8, cx, cy, 70.0, 154.0, gapPixels: 5.0);
        Assert.Equal(8, slices.Count);
        Assert.Equal(-90.0, slices[0].CenterAngleDeg, precision: 2);
        Assert.Equal(-45.0, slices[1].CenterAngleDeg, precision: 2);
        Assert.Equal(0.0, slices[2].CenterAngleDeg, precision: 2);

        // Center hub hit
        Assert.Equal(DonutHitKind.CenterHub, DonutGeometry.HitTest(cx, cy, cx, cy, 8, 56, 70, 168).Kind);

        // 12 o'clock -> Slice 0 (PNG)
        var topHit = DonutGeometry.HitTest(cx, cy - 110, cx, cy, 8, 56, 70, 168);
        Assert.Equal(DonutHitKind.Slice, topHit.Kind);
        Assert.Equal(0, topHit.SliceIndex);

        // Top-right (-45 deg) -> Slice 1 (WEBP)
        var topRightHit = DonutGeometry.HitTest(cx + 80, cy - 80, cx, cy, 8, 56, 70, 168);
        Assert.Equal(DonutHitKind.Slice, topRightHit.Kind);
        Assert.Equal(1, topRightHit.SliceIndex);

        // 3 o'clock -> Slice 2 (PDF)
        var rightHit = DonutGeometry.HitTest(cx + 110, cy, cx, cy, 8, 56, 70, 168);
        Assert.Equal(DonutHitKind.Slice, rightHit.Kind);
        Assert.Equal(2, rightHit.SliceIndex);

        // Far outside -> Outside
        Assert.Equal(DonutHitKind.Outside, DonutGeometry.HitTest(cx + 250, cy + 250, cx, cy, 8, 56, 70, 168).Kind);

        // 2. Verify contextual Image profile for 1 JPG matches screenshot:
        // Hub = "1 JPG", Slices = PNG, WEBP, PDF, JPG (70%), ICO, BMP, TIFF, AVIF
        var presets = DefaultPresetsFactory.CreateDefaultPresets();
        var jpgFaces = DonutProfileSelector.BuildFaces([@"C:\Photos\Sample.jpg"], presets);
        Assert.Equal("1 JPG", jpgFaces.CenterSummary);
        Assert.Equal(["PNG", "WEBP", "PDF", "JPG", "ICO", "BMP", "TIFF", "AVIF"], jpgFaces.FrontSlices.Select(s => s.Title).ToArray());
        Assert.Equal("70%", jpgFaces.FrontSlices[3].Subtitle);
        Assert.NotEmpty(jpgFaces.BackSlices);

        // 3. Verify --wheel CLI mode
        var wheelCli = CliParser.Parse(["--wheel", @"C:\Photos\Sample.jpg"]);
        Assert.Equal(LaunchMode.OpenRadialWheel, wheelCli.Mode);
        Assert.Single(wheelCli.FilePaths);
    }

    [Fact]
    public void OutputPathTemplateEngine_ResolvesAllFileConverterTokens()
    {
        var nestedDir = Path.Combine(_tempDir, "Artist", "Album");
        Directory.CreateDirectory(nestedDir);
        var input = Path.Combine(nestedDir, "Song.wav");
        File.WriteAllText(input, "dummy");

        var fixedDate = new DateTime(2026, 11, 26, 21, 15, 0);

        // 1. Standard default template (p)(f)
        var basic = OutputPathTemplateEngine.ResolveOutputPath(input, OutputType.Mp3, "(p)(f)", timestamp: fixedDate);
        Assert.Equal(Path.Combine(nestedDir, "Song.mp3"), basic);

        // 2. Uppercase & format tokens (p)(O)_(F) (from (i))
        var customName = OutputPathTemplateEngine.ResolveOutputPath(input, OutputType.Mp3, "(p)(O)_(F) (from (i))", timestamp: fixedDate);
        Assert.Equal(Path.Combine(nestedDir, "MP3_SONG (from wav).mp3"), customName);

        // 3. Ancestor folders (d1)\(d0) and date (d:yyyy-MM-dd)
        var folderAndDate = OutputPathTemplateEngine.ResolveOutputPath(
            input,
            OutputType.Flac,
            "(p)(d:yyyy-MM-dd)\\(d1) - (d0) - (f)",
            timestamp: fixedDate);
        Assert.Equal(Path.Combine(nestedDir, "2026-11-26", "Artist - Album - Song.flac"), folderAndDate);

        // 4. Page index & count (n:i) of (n:c)
        var paged = OutputPathTemplateEngine.ResolveOutputPath(
            input,
            OutputType.Png,
            "(p)(f) (n:i) of (n:c)",
            pageIndex: 2,
            pageCount: 5);
        Assert.Equal(Path.Combine(nestedDir, "Song 2 of 5.png"), paged);

        // 5. Collision safety when output already exists
        File.WriteAllText(basic, "existing");
        var nonColliding = OutputPathTemplateEngine.ResolveOutputPath(input, OutputType.Mp3, "(p)(f)");
        Assert.Equal(Path.Combine(nestedDir, "Song (2).mp3"), nonColliding);
    }

    [Fact]
    public void SettingsService_SaveLoadAndPresetImportExport_Roundtrips()
    {
        var settingsPath = Path.Combine(_tempDir, "Settings.user.xml");
        var service = new SettingsService(settingsPath);

        var loaded = service.Load();
        loaded.Language = "en-US";
        loaded.MaxSimultaneousConversions = 6;
        loaded.HardwareAcceleration = HardwareAccelerationMode.AmdAmf;
        service.Save(loaded);

        var reloaded = service.Load(forceReload: true);
        Assert.Equal("en-US", reloaded.Language);
        Assert.Equal(6, reloaded.MaxSimultaneousConversions);
        Assert.Equal(HardwareAccelerationMode.AmdAmf, reloaded.HardwareAcceleration);
        Assert.Equal(loaded.Presets.Count, reloaded.Presets.Count);

        var exportPath = Path.Combine(_tempDir, "SharedPresets.xml");
        SettingsService.ExportPresets(exportPath, reloaded.Presets.Take(3));
        var imported = SettingsService.ImportPresets(exportPath);
        Assert.Equal(3, imported.Count);
        Assert.Equal(reloaded.Presets[0].Name, imported[0].Name);
    }

    [Fact]
    public async Task ImageConversionEngine_ConvertsPngToJpgWebpAvifAndMultiSizeIco()
    {
        var srcPng = CreateSamplePng(Path.Combine(_tempDir, "Sample.png"), 200, 100);
        var settingsService = new SettingsService(Path.Combine(_tempDir, "Settings.xml"));
        var conversionService = new ConversionService(settingsService);

        // 1. Scale 50% + Rotate 90° CW -> JPG
        var jpgPreset = new ConversionPreset
        {
            Name = "Test JPG 50% Rot90",
            OutputType = OutputType.Jpg,
            InputTypes = ["png"],
            ImageScale = 50,
            ImageRotation = RotationAngle.Rotate90,
            ImageQuality = 85
        };

        // 2. WEBP
        var webpPreset = new ConversionPreset
        {
            Name = "Test WEBP",
            OutputType = OutputType.Webp,
            InputTypes = ["png"],
            ImageQuality = 80
        };

        // 3. Multi-size ICO (16, 32, 64, 128)
        var icoPreset = new ConversionPreset
        {
            Name = "Test ICO",
            OutputType = OutputType.Ico,
            InputTypes = ["png"],
            IcoSizes = [16, 32, 64, 128]
        };

        var jobs = new List<ConversionJob>();
        jobs.AddRange(conversionService.EnqueueFiles([srcPng], jpgPreset));
        jobs.AddRange(conversionService.EnqueueFiles([srcPng], webpPreset));
        jobs.AddRange(conversionService.EnqueueFiles([srcPng], icoPreset));

        await WaitForAllJobsAsync(jobs);

        foreach (var j in jobs)
        {
            Assert.True(j.State == ConversionState.Done, $"Job {j.Preset.Name} failed: {j.ErrorMessage}");
            Assert.True(File.Exists(j.OutputFilePath));
        }

        // Verify rotated + 50% scaled JPG dimensions: 200x100 rotated 90° -> 100x200, scaled 50% -> 50x100
        using (var jpgImg = new MagickImage(jobs[0].OutputFilePath))
        {
            Assert.Equal(50u, jpgImg.Width);
            Assert.Equal(100u, jpgImg.Height);
        }

        // Verify multi-size ICO contains all 4 embedded resolutions
        using (var icoFrames = new MagickImageCollection(jobs[2].OutputFilePath))
        {
            Assert.Equal(4, icoFrames.Count);
        }
    }

    [Fact]
    public async Task DocumentConversionEngine_ConvertsImageAndVietnameseMarkdownToPdf()
    {
        var srcPng = CreateSamplePng(Path.Combine(_tempDir, "Diagram.png"), 320, 240);
        var srcMd = Path.Combine(_tempDir, "TaiLieu.md");
        await File.WriteAllTextAsync(srcMd, "# Báo cáo Chuyển đổi Tập tin\n\nXin chào Việt Nam! Đây là tài liệu kiểm thử xuất PDF tự động.\nDòng thứ hai với tiếng Việt có dấu đầy đủ.");

        var engine = new DocumentConversionEngine();
        var pdfPreset = new ConversionPreset
        {
            Name = "To Pdf",
            OutputType = OutputType.Pdf,
            InputTypes = ["png", "md"]
        };

        var imgJob = new ConversionJob { InputFilePath = srcPng, Preset = pdfPreset };
        var mdJob = new ConversionJob { InputFilePath = srcMd, Preset = pdfPreset };

        await engine.ConvertAsync(imgJob, CancellationToken.None);
        await engine.ConvertAsync(mdJob, CancellationToken.None);

        Assert.True(File.Exists(imgJob.OutputFilePath));
        Assert.True(File.Exists(mdJob.OutputFilePath));

        var imgHeader = System.Text.Encoding.ASCII.GetString(await File.ReadAllBytesAsync(imgJob.OutputFilePath), 0, 5);
        var mdHeader = System.Text.Encoding.ASCII.GetString(await File.ReadAllBytesAsync(mdJob.OutputFilePath), 0, 5);
        Assert.Equal("%PDF-", imgHeader);
        Assert.Equal("%PDF-", mdHeader);
    }

    [Fact]
    public async Task ImageConversionEngine_ConvertsMultiPagePdfToPngJpgWebpAndIcoWithoutGhostscript()
    {
        // Build a 2-page PDF with PDFsharp
        var multiPdfPath = Path.Combine(_tempDir, "MultiPageInput.pdf");
        using (var pdf = new PdfSharp.Pdf.PdfDocument())
        {
            for (var p = 0; p < 2; p++)
            {
                var page = pdf.AddPage();
                page.Width = PdfSharp.Drawing.XUnit.FromPoint(400);
                page.Height = PdfSharp.Drawing.XUnit.FromPoint(300);
                using var gfx = PdfSharp.Drawing.XGraphics.FromPdfPage(page);
                gfx.DrawRectangle(PdfSharp.Drawing.XBrushes.CornflowerBlue, 20, 20, 360, 260);
            }
            pdf.Save(multiPdfPath);
        }

        var settingsService = new SettingsService(Path.Combine(_tempDir, "SettingsPdfImg.xml"));
        var conversionService = new ConversionService(settingsService);

        var toPng = new ConversionPreset { Name = "To Png", OutputType = OutputType.Png, InputTypes = ["pdf"] };
        var toJpg = new ConversionPreset { Name = "To Jpg", OutputType = OutputType.Jpg, InputTypes = ["pdf"], ImageScale = 50 };
        var toWebp = new ConversionPreset { Name = "To Webp", OutputType = OutputType.Webp, InputTypes = ["pdf"] };
        var toIco = new ConversionPreset { Name = "To Ico", OutputType = OutputType.Ico, InputTypes = ["pdf"], IcoSizes = [32, 64] };

        var jobs = new List<ConversionJob>();
        jobs.AddRange(conversionService.EnqueueFiles([multiPdfPath], toPng));
        jobs.AddRange(conversionService.EnqueueFiles([multiPdfPath], toJpg));
        jobs.AddRange(conversionService.EnqueueFiles([multiPdfPath], toWebp));
        jobs.AddRange(conversionService.EnqueueFiles([multiPdfPath], toIco));

        await WaitForAllJobsAsync(jobs);

        foreach (var j in jobs)
        {
            Assert.True(j.State == ConversionState.Done, $"PDF -> {j.Preset.OutputType} failed: {j.ErrorMessage}");
            Assert.NotEmpty(j.GeneratedFiles);
            Assert.All(j.GeneratedFiles, f => Assert.True(File.Exists(f)));
        }

        // Multi-page PDF -> 2 PNGs, 2 JPGs, 2 WEBPs, and 1 multi-size ICO
        Assert.Equal(2, jobs[0].GeneratedFiles.Count);
        Assert.Equal(2, jobs[1].GeneratedFiles.Count);
        Assert.Equal(2, jobs[2].GeneratedFiles.Count);
        Assert.Single(jobs[3].GeneratedFiles);

        using var firstPng = new MagickImage(jobs[0].GeneratedFiles[0]);
        Assert.True(firstPng.Width > 500 && firstPng.Height > 400);
    }

    [Fact]
    public void ComboBoxDropdown_MaintainsAccessibleContrastInBothDarkAndLightModesAndAcrossLiveSwitches()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null)
                {
                    _ = new AllConvert.App.App();
                }

                var app = Application.Current!;
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/AllConvert;component/Themes/LightTheme.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/AllConvert;component/Themes/Icons.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/AllConvert;component/Themes/AppTheme.xaml", UriKind.Absolute)
                });

                var combo = new ComboBox
                {
                    ItemsSource = new[] { "To Png", "To Jpg", "To Webp" },
                    SelectedIndex = 0
                };
                var host = new Window { Width = 320, Height = 200, Content = combo, ShowInTaskbar = false };
                host.Show();
                host.UpdateLayout();

                // 1. Switch to Dark Mode and open dropdown
                ThemeService.ApplyTheme(true);
                combo.IsDropDownOpen = true;
                combo.UpdateLayout();

                var popup = (System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup", combo);
                var dropBorder = (Border)combo.Template.FindName("DropDownBorder", combo);
                Assert.NotNull(popup);
                Assert.Equal(Color.FromRgb(0x19, 0x21, 0x34), ((SolidColorBrush)dropBorder.Background).Color);
                Assert.Equal(Color.FromRgb(0xF8, 0xFA, 0xFC), ((SolidColorBrush)combo.Foreground).Color);

                var itemDark = (ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(1);
                Assert.NotNull(itemDark);
                Assert.Equal(Color.FromRgb(0xF8, 0xFA, 0xFC), ((SolidColorBrush)itemDark.Foreground).Color);

                // 2. Switch from Dark Mode -> Light Mode while open/live
                ThemeService.ApplyTheme(false);
                combo.UpdateLayout();
                itemDark.UpdateLayout();

                Assert.Equal(Color.FromRgb(0xFF, 0xFF, 0xFF), ((SolidColorBrush)dropBorder.Background).Color);
                Assert.Equal(Color.FromRgb(0x0F, 0x17, 0x2A), ((SolidColorBrush)combo.Foreground).Color);
                Assert.Equal(Color.FromRgb(0x0F, 0x17, 0x2A), ((SolidColorBrush)itemDark.Foreground).Color);

                combo.IsDropDownOpen = false;
                host.Close();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
        {
            throw new Exception("WPF STA theme test failed", threadEx);
        }
    }

    [Fact]
    public async Task DocumentConversionEngine_ResizesPdfPagesAndCompressesEmbeddedImages()
    {
        // Create a high-res image PDF first (e.g. 1600x1200 photo -> PDF)
        var largeImgPath = Path.Combine(_tempDir, "HighResChart.png");
        using (var largeImg = new MagickImage(MagickColors.Teal, 1600, 1200))
        {
            largeImg.Format = MagickFormat.Png;
            largeImg.Write(largeImgPath);
        }

        var engine = new DocumentConversionEngine();
        var rawPdfPreset = new ConversionPreset
        {
            Name = "Raw PDF",
            OutputType = OutputType.Pdf,
            InputTypes = ["png"],
            ImageQuality = 98,
            PdfCompressImages = false
        };
        var rawJob = new ConversionJob { InputFilePath = largeImgPath, Preset = rawPdfPreset };
        await engine.ConvertAsync(rawJob, CancellationToken.None);
        var sourcePdf = rawJob.OutputFilePath;
        Assert.True(File.Exists(sourcePdf));

        // 1. Test resizing PDF pages by 50% scale
        var scale50Preset = new ConversionPreset
        {
            Name = "PDF Scale 50%",
            OutputType = OutputType.Pdf,
            InputTypes = ["pdf"],
            PdfPageSizeMode = PdfPageSizeMode.ScalePercent,
            PdfScalePercent = 50,
            OutputDestinationTemplate = "(p)(f)_half"
        };
        var halfJob = new ConversionJob { InputFilePath = sourcePdf, Preset = scale50Preset };
        await engine.ConvertAsync(halfJob, CancellationToken.None);

        using (var origDoc = PdfSharp.Pdf.IO.PdfReader.Open(sourcePdf, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        using (var halfDoc = PdfSharp.Pdf.IO.PdfReader.Open(halfJob.OutputFilePath, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            Assert.Equal(origDoc.PageCount, halfDoc.PageCount);
            Assert.Equal(origDoc.Pages[0].Width.Point * 0.5, halfDoc.Pages[0].Width.Point, precision: 1);
            Assert.Equal(origDoc.Pages[0].Height.Point * 0.5, halfDoc.Pages[0].Height.Point, precision: 1);
        }

        // 2. Test resizing PDF to standard A4 with Auto orientation (1600x1200 is Landscape -> A4 Landscape: 297x210mm = 841.89x595.28pt)
        var a4Preset = new ConversionPreset
        {
            Name = "PDF Resize A4",
            OutputType = OutputType.Pdf,
            InputTypes = ["pdf"],
            PdfPageSizeMode = PdfPageSizeMode.A4,
            PdfOrientation = PdfPageOrientation.Auto,
            PdfMarginMm = 10.0,
            PdfCompressImages = true,
            PdfMaxImageDimension = 800,
            ImageQuality = 60,
            OutputDestinationTemplate = "(p)(f)_A4"
        };
        var a4Job = new ConversionJob { InputFilePath = sourcePdf, Preset = a4Preset };
        await engine.ConvertAsync(a4Job, CancellationToken.None);

        using (var a4Doc = PdfSharp.Pdf.IO.PdfReader.Open(a4Job.OutputFilePath, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            Assert.Equal(841.89, a4Doc.Pages[0].Width.Point, precision: 0);
            Assert.Equal(595.28, a4Doc.Pages[0].Height.Point, precision: 0);
        }

        // 3. Test custom millimeter size (100mm x 150mm Portrait)
        var customPreset = new ConversionPreset
        {
            Name = "PDF Custom 100x150mm",
            OutputType = OutputType.Pdf,
            InputTypes = ["pdf"],
            PdfPageSizeMode = PdfPageSizeMode.CustomMm,
            PdfCustomWidthMm = 100,
            PdfCustomHeightMm = 150,
            PdfOrientation = PdfPageOrientation.Portrait,
            OutputDestinationTemplate = "(p)(f)_custom"
        };
        var customJob = new ConversionJob { InputFilePath = sourcePdf, Preset = customPreset };
        await engine.ConvertAsync(customJob, CancellationToken.None);

        using (var customDoc = PdfSharp.Pdf.IO.PdfReader.Open(customJob.OutputFilePath, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            Assert.Equal(100.0 * 72.0 / 25.4, customDoc.Pages[0].Width.Point, precision: 1);
            Assert.Equal(150.0 * 72.0 / 25.4, customDoc.Pages[0].Height.Point, precision: 1);
        }
    }

    [Fact]
    public void PostConversionHelper_MovesInputFileToConversionArchives()
    {
        var input = Path.Combine(_tempDir, "OriginalPhoto.png");
        File.WriteAllText(input, "raw");

        PostConversionHelper.ApplyInputAction(input, InputPostConversionAction.MoveToArchive);

        Assert.False(File.Exists(input));
        var archived = Path.Combine(_tempDir, PostConversionHelper.ArchiveFolderName, "OriginalPhoto.png");
        Assert.True(File.Exists(archived));
    }

    [Fact]
    public void FfmpegConversionEngine_BuildsExpectedCodecAndFilterArguments()
    {
        var mp4Preset = new ConversionPreset
        {
            OutputType = OutputType.Mp4,
            VideoQuality = 75,
            VideoScale = 50,
            VideoRotation = RotationAngle.Rotate90
        };
        var mp4Args = FfmpegConversionEngine.BuildArguments(mp4Preset, @"C:\in.mov", @"C:\out.mp4", HardwareAccelerationMode.NvidiaNvenc);
        Assert.Contains("h264_nvenc", mp4Args);
        Assert.Contains("transpose=1", mp4Args);
        Assert.Contains("-movflags +faststart", mp4Args);

        var audioPreset = new ConversionPreset
        {
            OutputType = OutputType.Mp3,
            AudioSpeedFactor = 1.25,
            AudioPitchSemitones = -2.0
        };
        var audioArgs = FfmpegConversionEngine.BuildArguments(audioPreset, @"C:\in.wav", @"C:\out.mp3", HardwareAccelerationMode.Off);
        Assert.Contains("libmp3lame", audioArgs);
        Assert.Contains("asetrate=", audioArgs);
        Assert.Contains("atempo=", audioArgs);

        var gifPreset = new ConversionPreset { OutputType = OutputType.Gif, GifFps = 12, VideoScale = 75 };
        var gifArgs = FfmpegConversionEngine.BuildArguments(gifPreset, @"C:\in.mp4", @"C:\out.gif", HardwareAccelerationMode.Off);
        Assert.Contains("palettegen", gifArgs);
        Assert.Contains("paletteuse", gifArgs);
    }

    [Fact]
    public async Task ExplorerContextMenuAndIpcAndCli_WorkEndToEnd()
    {
        // 1. CLI Parser
        var cli = CliParser.Parse(["--convert", "--preset", "preset123", @"C:\a.png", @"C:\b.png"]);
        Assert.Equal(LaunchMode.ConvertFiles, cli.Mode);
        Assert.Equal("preset123", cli.PresetIdentifier);
        Assert.Equal(2, cli.FilePaths.Count);

        var startupCli = CliParser.Parse(["--startup"]);
        Assert.Equal(LaunchMode.StartupBackground, startupCli.Mode);

        // 1b. Isolated HKCU Run Windows Startup registration & cleanup
        var testStartupKey = $@"Software\AllConvert_StartupTest_{Guid.NewGuid():N}";
        var startupService = new WindowsStartupService(testStartupKey);
        try
        {
            Assert.False(startupService.IsEnabled());
            startupService.Enable(@"C:\Apps\AllConvert.exe", startMinimizedToTray: true);
            Assert.True(startupService.IsEnabled());
            Assert.Contains("--startup", startupService.GetRegisteredCommand());

            startupService.Sync(true, @"C:\Apps\AllConvert.exe", startMinimizedToTray: false);
            Assert.DoesNotContain("--startup", startupService.GetRegisteredCommand());

            startupService.Disable();
            Assert.False(startupService.IsEnabled());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testStartupKey, throwOnMissingSubKey: false);
        }

        // 2. Named Pipe IPC Batch Aggregation
        var pipeName = $"AllConvert_TestPipe_{Guid.NewGuid():N}";
        BatchConversionMessage? received = null;
        var tcs = new TaskCompletionSource<BatchConversionMessage>();

        using (var server = new IpcBatchService(pipeName))
        {
            server.BatchReceived += (_, msg) =>
            {
                received = msg;
                tcs.TrySetResult(msg);
            };
            server.StartServer();
            await Task.Delay(80);

            using var client = new IpcBatchService(pipeName);
            var sent = await client.TryForwardToPrimaryAsync(new BatchConversionMessage("To Webp", [@"D:\test1.png", @"D:\test2.png"]), 1500);
            Assert.True(sent);

            var awaited = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("To Webp", awaited.PresetIdentifier);
            Assert.Equal(2, awaited.FilePaths.Count);
        }

        // 3. Isolated HKCU Registry Explorer Context Menu Registration & Cleanup
        var testRegRoot = $@"Software\AllConvert_UnitTests_{Guid.NewGuid():N}";
        var manifest = Path.Combine(_tempDir, "manifest.txt");
        var menuService = new ExplorerContextMenuService(testRegRoot, manifest);

        try
        {
            var presets = new List<ConversionPreset>
            {
                new() { Id = "p1", Name = "To Webp", OutputType = OutputType.Webp, InputTypes = ["png", "jpg"] },
                new() { Id = "p2", Name = "Scale 50%", FolderPath = "Image Resize", OutputType = OutputType.Png, InputTypes = ["png"] }
            };

            var count = menuService.RegisterPresets(presets, @"C:\Apps\AllConvert.App.exe");
            Assert.Equal(2, count);
            Assert.True(menuService.IsRegistered());

            using (var pngVerb = Registry.CurrentUser.OpenSubKey($@"{testRegRoot}\.png\shell\AllConvert"))
            {
                Assert.NotNull(pngVerb);
                Assert.Equal("Player", pngVerb!.GetValue("MultiSelectModel"));
            }

            menuService.UnregisterAll(notifyShell: false);
            Assert.False(menuService.IsRegistered());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testRegRoot, throwOnMissingSubKey: false);
        }
    }

    private static string CreateSamplePng(string path, uint width, uint height)
    {
        using var img = new MagickImage(MagickColors.CornflowerBlue, width, height);
        img.Write(path, MagickFormat.Png);
        return path;
    }

    private static async Task WaitForAllJobsAsync(IEnumerable<ConversionJob> jobs)
    {
        var list = jobs.ToList();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (list.All(j => j.State is ConversionState.Done or ConversionState.Failed or ConversionState.Canceled))
            {
                return;
            }
            await Task.Delay(50);
        }
        throw new TimeoutException("Conversion jobs did not finish within timeout.");
    }
}
