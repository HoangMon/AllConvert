using System.Globalization;
using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

public sealed class LocalizationService
{
    public static LocalizationService Instance { get; } = new();

    private string _currentLanguage = "vi-VN";

    // Zero emojis in structural UI text per ui-ux-pro-max pro-rules.md (icons are rendered via vector StreamGeometry)
    private static readonly Dictionary<string, Dictionary<string, string>> Translations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vi-VN"] = new(StringComparer.OrdinalIgnoreCase)
        {
            // MainWindow
            ["AppTitle"] = "AllConvert — Chuyển đổi & Nén Tập Tin Nhanh",
            ["AppSubtitle"] = "Trình chuyển đổi đa định dạng & Menu chuột phải Windows Explorer",
            ["AddFiles"] = "Thêm file...",
            ["AddFolder"] = "Thêm thư mục...",
            ["PresetLabel"] = "Preset chuyển đổi:",
            ["StartConvert"] = "Chuyển đổi ngay",
            ["CancelAll"] = "Hủy tất cả",
            ["ClearFinished"] = "Xóa mục hoàn tất",
            ["SettingsBtn"] = "Cài đặt & Preset",
            ["DiagnosticsBtn"] = "Nhật ký",
            ["HelpBtn"] = "Trợ giúp",
            ["DropHintTitle"] = "Kéo & thả file hoặc thư mục vào đây để chuyển đổi ngay",
            ["DropHintSubtitle"] = "Hoặc nhấp chuột phải vào file bất kỳ trong Windows Explorer → AllConvert",
            ["AutoCloseToggle"] = "Tự động đóng cửa sổ khi tất cả hoàn tất",
            ["Tip_OpenFolder"] = "Mở thư mục chứa file kết quả",
            ["Tip_OpenFile"] = "Mở file kết quả",
            ["Tip_Retry"] = "Thử chuyển đổi lại",
            ["Tip_Cancel"] = "Hủy tác vụ này",
            ["Tip_ToggleTheme"] = "Chuyển đổi Giao diện Sáng / Tối",
            ["Lbl_DarkMode"] = "Sử dụng Giao diện tối (Dark Mode)",
            ["WheelBtn"] = "Vòng xoay",
            ["Tip_WheelBtn"] = "Mở Vòng xoay chuyển nhanh (Ctrl + Kéo thả file hoặc Ctrl+Space)",
            ["Chk_CtrlDragWheel"] = "Bật Vòng xoay nhanh khi giữ phím Ctrl + Kéo file từ Explorer",
            ["Chk_StartWithWindows"] = "Mở cùng Windows khi khởi động máy",
            ["Chk_StartMinimizedToTray"] = "Chạy ngầm ở khay hệ thống khi mở cùng Windows (luôn bật Ctrl+Kéo thả)",
            ["Startup_Active"] = "Đã bật tự khởi động cùng Windows (HKCU Run)",
            ["Startup_Inactive"] = "Chưa bật tự khởi động cùng Windows",
            ["Tray_OpenMain"] = "Mở AllConvert",
            ["Tray_OpenWheel"] = "Mở Vòng xoay chuyển nhanh (Ctrl+Space)",
            ["Tray_OpenSettings"] = "Cài đặt & Preset...",
            ["Tray_Exit"] = "Thoát AllConvert",
            ["Wheel_EscToClose"] = "Esc để đóng",
            ["Wheel_TabFlip"] = "Tab / Lăn chuột đổi mặt",

            // Quick PDF Resize Bar on MainWindow
            ["QuickPdf_Badge"] = "Resize PDF:",
            ["QuickPdf_PageSize"] = "Khổ trang:",
            ["QuickPdf_Scale"] = "Tỉ lệ (%):",
            ["QuickPdf_CustomMm"] = "Rộng×Cao (mm):",
            ["QuickPdf_Orientation"] = "Chiều:",
            ["QuickPdf_Compress"] = "Nén dung lượng ảnh PDF",
            ["QuickPdf_Quality"] = "Chất lượng:",

            // Job States & Engine Progress
            ["Queued"] = "Đang chờ",
            ["Preparing"] = "Đang chuẩn bị...",
            ["InProgress"] = "Đang chuyển đổi",
            ["Done"] = "Hoàn tất",
            ["Failed"] = "Lỗi",
            ["Canceled"] = "Đã hủy",
            ["Prog_ReadingImage"] = "Đang đọc dữ liệu ảnh...",
            ["Prog_TransformingImage"] = "Đang xử lý kích thước & xoay ảnh...",
            ["Prog_EncodingFormat"] = "Đang xuất định dạng .{0}...",
            ["Prog_BuildingIco"] = "Đang tạo lớp icon {0}x{0}...",
            ["Prog_RenderedPage"] = "Đã kết xuất trang {0}/{1}",
            ["Prog_ProcessingFrame"] = "Đang xử lý khung hình {0}/{1}",
            ["Prog_StartingFfmpeg"] = "Đang khởi chạy FFmpeg...",
            ["Prog_EncodingPercent"] = "Đang mã hóa ({0}%)",
            ["Prog_OpeningPdf"] = "Đang mở tài liệu PDF...",
            ["Prog_OptimizingPdfImages"] = "Đang nén luồng & tối ưu ảnh trong PDF...",
            ["Prog_ResizingPdfPage"] = "Đang resize trang PDF {0}/{1}...",
            ["Prog_LoadingImageFrames"] = "Đang đọc khung hình ảnh...",
            ["Prog_EmbeddingPdfPage"] = "Đang nhúng trang {0}/{1} vào PDF...",
            ["Prog_FormattingDoc"] = "Đang dàn trang văn bản...",
            ["Prog_WritingPdf"] = "Đang ghi file PDF...",
            ["Prog_OpeningOffice"] = "Đang gọi bộ chuyển đổi Office...",

            // SettingsWindow — Tabs & Left Column
            ["Settings_WindowTitle"] = "AllConvert — Cài đặt & Quản lý Preset",
            ["Tab_Presets"] = "Preset Chuyển đổi (Preset Studio)",
            ["Tab_System"] = "Hệ thống, Menu Chuột phải & FFmpeg",
            ["Presets_Header"] = "Danh sách Preset",
            ["Btn_New"] = "Tạo mới",
            ["Btn_Duplicate"] = "Nhân bản",
            ["Btn_Delete"] = "Xóa",
            ["Tip_MoveUp"] = "Di chuyển lên",
            ["Tip_MoveDown"] = "Di chuyển xuống",
            ["Btn_ImportXml"] = "Nhập XML",
            ["Btn_ExportXml"] = "Xuất XML",
            ["Btn_Defaults"] = "Mặc định",

            // SettingsWindow — Center Column
            ["Output_Header"] = "Định dạng & Thông số Đầu ra",
            ["Lbl_PresetName"] = "Tên Preset",
            ["Lbl_PresetFolder"] = "Thư mục trong Menu Chuột phải (Tùy chọn)",
            ["Lbl_TargetFormat"] = "Định dạng Đầu ra",
            ["Card_Audio"] = "Cài đặt Âm thanh (Audio)",
            ["Chk_IncludeAudio"] = "Giữ âm thanh trong video đầu ra",
            ["Lbl_AudioEncodingMode"] = "Chế độ mã hóa",
            ["Lbl_AudioChannels"] = "Số kênh âm thanh",
            ["Lbl_SampleRate"] = "Tần số lấy mẫu Hz (0 = Tự động)",
            ["Lbl_AudioVbrQuality"] = "Chất lượng âm thanh VBR",
            ["Lbl_AudioBitrate"] = "Bitrate âm thanh (kbps)",
            ["Lbl_AudioTempo"] = "Tốc độ phát (Tempo)",
            ["Lbl_AudioPitch"] = "Cao độ (Pitch Semitones)",
            ["Btn_Reset"] = "Đặt lại",
            ["Card_Video"] = "Cài đặt Video & Ảnh động",
            ["Lbl_VideoQuality"] = "Chất lượng nén Video",
            ["Lbl_VideoSpeed"] = "Tốc độ mã hóa (Preset)",
            ["Lbl_GifFps"] = "Tốc độ khung hình GIF (FPS)",
            ["Lbl_VideoScale"] = "Thu phóng kích thước Video (%)",
            ["Lbl_Rotation"] = "Xoay hình (Chiều kim đồng hồ)",
            ["Chk_CustomFfmpeg"] = "Ghi đè bằng tham số dòng lệnh FFmpeg tùy chỉnh",
            ["Card_Image"] = "Cài đặt Hình ảnh & Chất lượng Trang",
            ["Lbl_ImageQuality"] = "Chất lượng nén ảnh",
            ["Lbl_ImageScale"] = "Thu phóng kích thước Ảnh (%)",
            ["Lbl_IcoSizes"] = "Độ phân giải tích hợp trong file .ico",
            ["Card_Pdf"] = "Resize Kích thước Trang & Nén Dung lượng PDF",
            ["Lbl_PdfSizeMode"] = "Chế độ Khổ trang PDF đích",
            ["Lbl_PdfOrientation"] = "Chiều trang",
            ["Lbl_PdfFitMode"] = "Cách căn nội dung",
            ["Lbl_PdfScale"] = "Tỉ lệ thu phóng trang PDF (%)",
            ["Lbl_PdfCustomW"] = "Chiều rộng trang tùy chỉnh (mm)",
            ["Lbl_PdfCustomH"] = "Chiều cao trang tùy chỉnh (mm)",
            ["Lbl_PdfMargin"] = "Lề trang PDF (mm)",
            ["Lbl_PdfRotation"] = "Xoay trang PDF",
            ["Chk_PdfCompress"] = "Nén luồng dữ liệu & tối ưu ảnh nhúng trong PDF (giảm dung lượng MB)",
            ["Lbl_PdfMaxImgDim"] = "Giới hạn độ phân giải ảnh nhúng tối đa (px, 0 = Giữ nguyên)",
            ["Card_Template"] = "Mẫu Đường dẫn File Đầu ra (Output Path Template)",
            ["Chip_InputDir"] = "(p) Thư mục gốc",
            ["Chip_FileName"] = "(f) Tên file",
            ["Chip_OutExt"] = "(o) Đuôi đích",
            ["Chip_InExt"] = "(i) Đuôi gốc",
            ["Chip_ParentDir"] = "(d0) Thư mục cha",
            ["Chip_Docs"] = "(p:d) Tài liệu",

            // SettingsWindow — Right Column
            ["Input_Header"] = "Định dạng Đầu vào",
            ["Btn_Recommended"] = "Chọn mặc định",
            ["Btn_UncheckAll"] = "Bỏ chọn hết",
            ["Lbl_PostAction"] = "Xử lý file gốc sau khi chuyển đổi thành công",
            ["Chk_CopyClipboard"] = "Tự động copy file kết quả vào Clipboard",

            // SettingsWindow — Tab 2 (System, Explorer, FFmpeg) & Footer
            ["Sys_ExplorerTitle"] = "Tích hợp Menu Chuột phải Windows Explorer",
            ["Sys_ExplorerDesc"] = "Đăng ký menu phân tầng theo từng đuôi file vào HKCU (Không cần quyền Admin, hỗ trợ chọn nhiều file không giới hạn).",
            ["Btn_RegisterMenu"] = "Đăng ký / Cập nhật Menu Chuột phải Explorer",
            ["Btn_UnregisterMenu"] = "Gỡ khỏi Windows Explorer",
            ["Sys_FfmpegTitle"] = "Bộ giải mã Âm thanh & Video FFmpeg",
            ["Sys_FfmpegDesc"] = "Chuyển đổi Ảnh & PDF hoạt động sẵn ngay lập tức. Chuyển đổi Âm thanh & Video sử dụng FFmpeg — nhấn nút bên dưới để tải tự động hoặc chọn file ffmpeg.exe có sẵn.",
            ["Btn_BrowseFfmpeg"] = "Chọn file ffmpeg.exe...",
            ["Btn_DownloadFfmpeg"] = "Tải & Cài đặt FFmpeg Tự động (1-Click)",
            ["Sys_BehaviorTitle"] = "Giao diện, Hiệu năng & Hành vi Ứng dụng",
            ["Lbl_Language"] = "Ngôn ngữ giao diện (Interface Language)",
            ["Lbl_HwAccel"] = "Tăng tốc phần cứng GPU cho Video",
            ["Lbl_MaxJobs"] = "Số tác vụ chạy song song tối đa",
            ["Chk_AutoCloseExplorer"] = "Tự động đóng cửa sổ khi chuyển đổi từ Explorer hoàn tất",
            ["Lbl_AutoCloseDelay"] = "Thời gian chờ đóng (giây): ",
            ["Chk_AlwaysCopyClipboard"] = "Luôn copy tất cả file kết quả vào Clipboard",
            ["Btn_SaveSettings"] = "Lưu cài đặt",
            ["Btn_Close"] = "Đóng",
            ["Msg_ExportSuccess"] = "Đã xuất {0} preset ra file {1}",
            ["Msg_ImportSuccess"] = "Đã nhập {0} preset từ file {1}",
            ["Msg_LanguageSwitched"] = "Đã chuyển ngôn ngữ giao diện sang Tiếng Việt.",

            // Categories
            ["Cat_Audio"] = "Âm thanh (Audio)",
            ["Cat_Video"] = "Video",
            ["Cat_Image"] = "Hình ảnh (Image)",
            ["Cat_Document"] = "Tài liệu & PDF (Document)",

            // DiagnosticsWindow
            ["Diag_WindowTitle"] = "AllConvert — Nhật ký Chẩn đoán & Hệ thống",
            ["Diag_EnvHeader"] = "Thông tin Môi trường & Cấu hình Hệ thống",
            ["Diag_SettingsXml"] = "File cấu hình XML",
            ["Diag_LogFile"] = "File nhật ký     ",
            ["Diag_FfmpegPath"] = "Đường dẫn FFmpeg ",
            ["Diag_ExplorerMenu"] = "Menu Explorer    ",
            ["Diag_LoadedPresets"] = "Số Preset đã nạp ",
            ["Diag_NotInstalled"] = "Chưa cài đặt",
            ["Diag_Registered"] = "Đã đăng ký (HKCU)",
            ["Diag_NotRegistered"] = "Chưa đăng ký",
            ["Btn_OpenLogFolder"] = "Mở thư mục Log",
            ["Btn_CopyLogs"] = "Sao chép vào Clipboard",
            ["Btn_ClearLogs"] = "Xóa nhật ký",

            // HelpWindow
            ["Help_WindowTitle"] = "AllConvert — Hướng dẫn Sử dụng & Bảng Ký hiệu Mẫu",
            ["Help_Header"] = "Hướng dẫn Sử dụng AllConvert",
            ["Help_Sec1Title"] = "1. Hai cách chuyển đổi & resize file nhanh",
            ["Help_Sec1Body"] = "• Trực tiếp trên cửa sổ chính: Chọn Preset mong muốn rồi kéo & thả 1 hoặc nhiều file / thư mục vào cửa sổ AllConvert (Phím tắt Ctrl+O để thêm file, F2 mở Cài đặt).\n• Từ Menu Chuột phải Windows Explorer: Mở Cài đặt → Hệ thống & Menu Chuột phải → nhấn \"Đăng ký / Cập nhật Menu Chuột phải Explorer\" (không cần quyền Admin). Sau đó nhấp chuột phải vào file bất kỳ trong Explorer → AllConvert → chọn định dạng đích!",
            ["Help_Sec2Title"] = "2. Bảng ký hiệu Mẫu Đường dẫn Đầu ra (Output File Path Template)",
            ["Help_Sec2Body"] = "(p)            Thư mục chứa file gốc          VD: C:\\Music\\Artist\\Album\\\n(p:d)          Thư mục My Documents           VD: C:\\Users\\Name\\Documents\\\n(p:m)          Thư mục My Music               VD: C:\\Users\\Name\\Music\\\n(p:v)          Thư mục My Videos              VD: C:\\Users\\Name\\Videos\\\n(p:p)          Thư mục My Pictures            VD: C:\\Users\\Name\\Pictures\\\n(f) / (F)      Tên file gốc (thường / IN HOA) VD: Song / SONG\n(o) / (O)      Đuôi định dạng đích            VD: mp3 / MP3\n(i) / (I)      Đuôi định dạng gốc             VD: wav / WAV\n(d0) / (D0)    Tên thư mục cha gần nhất       VD: Album\n(d1) / (D1)    Tên thư mục cha cấp 2          VD: Artist\n(n:i) / (n:c)  Số trang hiện tại / Tổng trang VD: 1 / 5 (dùng cho PDF → Ảnh)\n(d:yyyy-MM-dd) Ngày giờ chuyển đổi (.NET fmt) VD: 2026-11-26",
            ["Help_Sec3Title"] = "3. Hỗ trợ Định dạng & Resize PDF",
            ["Help_Sec3Body"] = "• Hình ảnh (Chạy ngay không cần phần mềm phụ): PNG, JPG, WEBP, AVIF, ICO đa kích thước (16..256px), BMP, TIFF, GIF, SVG, HEIC, PSD, RAW...\n• Tài liệu & Resize PDF: Chuyển Ảnh, TXT/MD/CSV/HTML, Word/Excel/PowerPoint sang PDF; Resize trực tiếp trang PDF theo tỉ lệ % (25%..200%), khổ chuẩn (A4, A3, A5, B5, Letter, Legal) hoặc mm tùy chỉnh giữ nguyên độ nét vector, kèm nén giảm mạnh dung lượng MB!\n• Âm thanh & Video (FFmpeg): MP3, FLAC, AAC, OGG, WAV, OPUS, M4A, MP4 (H.264 CPU/NVENC/AMF/QSV), MKV, WEBM (VP9), AVI, OGV, GIF động chất lượng cao (có nút tải FFmpeg tự động 1-click trong Cài đặt)."
        },

        ["en-US"] = new(StringComparer.OrdinalIgnoreCase)
        {
            // MainWindow
            ["AppTitle"] = "AllConvert — Fast File Converter & Compressor",
            ["AppSubtitle"] = "Multi-Format File Converter & Explorer Context Menu Studio",
            ["AddFiles"] = "Add Files...",
            ["AddFolder"] = "Add Folder...",
            ["PresetLabel"] = "Conversion Preset:",
            ["StartConvert"] = "Convert Now",
            ["CancelAll"] = "Cancel All",
            ["ClearFinished"] = "Clear Completed",
            ["SettingsBtn"] = "Settings & Presets",
            ["DiagnosticsBtn"] = "Diagnostics",
            ["HelpBtn"] = "Help",
            ["DropHintTitle"] = "Drag & drop files or folders here to convert instantly",
            ["DropHintSubtitle"] = "Or right-click any file(s) in Windows Explorer → AllConvert",
            ["AutoCloseToggle"] = "Auto-close window when all conversions succeed",
            ["Tip_OpenFolder"] = "Open output folder",
            ["Tip_OpenFile"] = "Open converted file",
            ["Tip_Retry"] = "Retry conversion",
            ["Tip_Cancel"] = "Cancel conversion",
            ["Tip_ToggleTheme"] = "Toggle Light / Dark Mode",
            ["Lbl_DarkMode"] = "Enable Dark Mode Theme",
            ["WheelBtn"] = "Radial Wheel",
            ["Tip_WheelBtn"] = "Open Quick Radial Donut Wheel (Hold Ctrl + Drag files or Ctrl+Space)",
            ["Chk_CtrlDragWheel"] = "Open Radial Donut Wheel when holding Ctrl + Dragging files",
            ["Chk_StartWithWindows"] = "Launch automatically when Windows starts",
            ["Chk_StartMinimizedToTray"] = "Start minimized in System Tray at Windows startup (keeps Ctrl+Drag wheel active)",
            ["Startup_Active"] = "Enabled at Windows startup (HKCU Run)",
            ["Startup_Inactive"] = "Disabled at Windows startup",
            ["Tray_OpenMain"] = "Open AllConvert",
            ["Tray_OpenWheel"] = "Open Radial Wheel (Ctrl+Space)",
            ["Tray_OpenSettings"] = "Settings & Presets...",
            ["Tray_Exit"] = "Exit AllConvert",
            ["Wheel_EscToClose"] = "Esc to close",
            ["Wheel_TabFlip"] = "Tab / Wheel to flip",

            // Quick PDF Resize Bar on MainWindow
            ["QuickPdf_Badge"] = "PDF Resize:",
            ["QuickPdf_PageSize"] = "Page Size:",
            ["QuickPdf_Scale"] = "Scale (%):",
            ["QuickPdf_CustomMm"] = "W×H (mm):",
            ["QuickPdf_Orientation"] = "Orientation:",
            ["QuickPdf_Compress"] = "Compress PDF images",
            ["QuickPdf_Quality"] = "Quality:",

            // Job States & Engine Progress
            ["Queued"] = "Queued",
            ["Preparing"] = "Preparing...",
            ["InProgress"] = "Converting",
            ["Done"] = "Completed",
            ["Failed"] = "Failed",
            ["Canceled"] = "Canceled",
            ["Prog_ReadingImage"] = "Reading image...",
            ["Prog_TransformingImage"] = "Transforming image...",
            ["Prog_EncodingFormat"] = "Encoding .{0}...",
            ["Prog_BuildingIco"] = "Building {0}x{0} icon layer...",
            ["Prog_RenderedPage"] = "Rendered page {0}/{1}",
            ["Prog_ProcessingFrame"] = "Processing frame {0}/{1}",
            ["Prog_StartingFfmpeg"] = "Starting FFmpeg...",
            ["Prog_EncodingPercent"] = "Encoding ({0}%)",
            ["Prog_OpeningPdf"] = "Opening PDF document...",
            ["Prog_OptimizingPdfImages"] = "Optimizing embedded PDF images & streams...",
            ["Prog_ResizingPdfPage"] = "Resizing PDF page {0}/{1}...",
            ["Prog_LoadingImageFrames"] = "Loading image frames...",
            ["Prog_EmbeddingPdfPage"] = "Embedding page {0}/{1} into PDF...",
            ["Prog_FormattingDoc"] = "Formatting document...",
            ["Prog_WritingPdf"] = "Writing PDF...",
            ["Prog_OpeningOffice"] = "Opening Office converter...",

            // SettingsWindow — Tabs & Left Column
            ["Settings_WindowTitle"] = "AllConvert — Settings & Preset Studio",
            ["Tab_Presets"] = "Conversion Presets (Preset Studio)",
            ["Tab_System"] = "System, Explorer Menu & FFmpeg",
            ["Presets_Header"] = "Conversion Presets",
            ["Btn_New"] = "New",
            ["Btn_Duplicate"] = "Duplicate",
            ["Btn_Delete"] = "Delete",
            ["Tip_MoveUp"] = "Move Up",
            ["Tip_MoveDown"] = "Move Down",
            ["Btn_ImportXml"] = "Import XML",
            ["Btn_ExportXml"] = "Export XML",
            ["Btn_Defaults"] = "Defaults",

            // SettingsWindow — Center Column
            ["Output_Header"] = "Output Format & Encoder Settings",
            ["Lbl_PresetName"] = "Preset Name",
            ["Lbl_PresetFolder"] = "Context Menu Folder (Optional)",
            ["Lbl_TargetFormat"] = "Target Output Format",
            ["Card_Audio"] = "Audio Settings",
            ["Chk_IncludeAudio"] = "Include audio track in output video",
            ["Lbl_AudioEncodingMode"] = "Encoding Mode",
            ["Lbl_AudioChannels"] = "Channels",
            ["Lbl_SampleRate"] = "Sample Rate Hz (0 = Auto)",
            ["Lbl_AudioVbrQuality"] = "Audio VBR Quality",
            ["Lbl_AudioBitrate"] = "Audio Bitrate (kbps)",
            ["Lbl_AudioTempo"] = "Tempo / Speed",
            ["Lbl_AudioPitch"] = "Pitch (Semitones)",
            ["Btn_Reset"] = "Reset",
            ["Card_Video"] = "Video & Animation Settings",
            ["Lbl_VideoQuality"] = "Video Encoding Quality",
            ["Lbl_VideoSpeed"] = "Encoding Speed Preset",
            ["Lbl_GifFps"] = "Animated GIF Frame Rate (FPS)",
            ["Lbl_VideoScale"] = "Video Scale (%)",
            ["Lbl_Rotation"] = "Rotation (CW)",
            ["Chk_CustomFfmpeg"] = "Override with custom FFmpeg CLI arguments",
            ["Card_Image"] = "Image & Document Rendering Settings",
            ["Lbl_ImageQuality"] = "Compression Quality",
            ["Lbl_ImageScale"] = "Image Scale (%)",
            ["Lbl_IcoSizes"] = "Embedded Icon Resolutions (.ico)",
            ["Card_Pdf"] = "PDF Page Resize & File Size Compression",
            ["Lbl_PdfSizeMode"] = "Target Page Size Mode",
            ["Lbl_PdfOrientation"] = "Orientation",
            ["Lbl_PdfFitMode"] = "Content Fit",
            ["Lbl_PdfScale"] = "PDF Page Scale (%)",
            ["Lbl_PdfCustomW"] = "Custom Page Width (mm)",
            ["Lbl_PdfCustomH"] = "Custom Page Height (mm)",
            ["Lbl_PdfMargin"] = "Page Margin (mm)",
            ["Lbl_PdfRotation"] = "PDF Page Rotation (CW)",
            ["Chk_PdfCompress"] = "Compress PDF streams & optimize embedded images (reduces MB size)",
            ["Lbl_PdfMaxImgDim"] = "Max Embedded Image Resolution (px, 0 = Keep Original)",
            ["Card_Template"] = "Output File Path Template",
            ["Chip_InputDir"] = "(p) Input Dir",
            ["Chip_FileName"] = "(f) File Name",
            ["Chip_OutExt"] = "(o) Out Ext",
            ["Chip_InExt"] = "(i) In Ext",
            ["Chip_ParentDir"] = "(d0) Parent Dir",
            ["Chip_Docs"] = "(p:d) Documents",

            // SettingsWindow — Right Column
            ["Input_Header"] = "Input Formats",
            ["Btn_Recommended"] = "Recommended",
            ["Btn_UncheckAll"] = "Uncheck All",
            ["Lbl_PostAction"] = "After Successful Conversion (Input File)",
            ["Chk_CopyClipboard"] = "Copy converted file(s) to Clipboard",

            // SettingsWindow — Tab 2 (System, Explorer, FFmpeg) & Footer
            ["Sys_ExplorerTitle"] = "Windows Explorer Right-Click Context Menu Integration",
            ["Sys_ExplorerDesc"] = "Registers cascading presets & folders per file extension under HKCU (Zero Administrator privileges required, supports unlimited multi-file selection).",
            ["Btn_RegisterMenu"] = "Register / Update Explorer Context Menu",
            ["Btn_UnregisterMenu"] = "Unregister from Windows Explorer",
            ["Sys_FfmpegTitle"] = "FFmpeg Audio & Video Middleware",
            ["Sys_FfmpegDesc"] = "Image & PDF conversions work natively out-of-the-box. Audio & Video conversions use FFmpeg — click below to download automatically or select an existing ffmpeg.exe.",
            ["Btn_BrowseFfmpeg"] = "Browse ffmpeg.exe...",
            ["Btn_DownloadFfmpeg"] = "Auto-Download & Install FFmpeg (1-Click)",
            ["Sys_BehaviorTitle"] = "Appearance, Performance & Behavior",
            ["Lbl_Language"] = "Interface Language",
            ["Lbl_HwAccel"] = "GPU Video Hardware Acceleration",
            ["Lbl_MaxJobs"] = "Max Concurrent Jobs",
            ["Chk_AutoCloseExplorer"] = "Auto-close window when Explorer conversions succeed",
            ["Lbl_AutoCloseDelay"] = "Auto-close delay (s): ",
            ["Chk_AlwaysCopyClipboard"] = "Always copy converted files to Clipboard",
            ["Btn_SaveSettings"] = "Save Settings",
            ["Btn_Close"] = "Close",
            ["Msg_ExportSuccess"] = "Exported {0} presets to {1}",
            ["Msg_ImportSuccess"] = "Imported {0} preset(s) from {1}",
            ["Msg_LanguageSwitched"] = "Switched interface language to English.",

            // Categories
            ["Cat_Audio"] = "Audio",
            ["Cat_Video"] = "Video",
            ["Cat_Image"] = "Image",
            ["Cat_Document"] = "Document / PDF",

            // DiagnosticsWindow
            ["Diag_WindowTitle"] = "AllConvert — Diagnostics & Execution Logs",
            ["Diag_EnvHeader"] = "System Environment & Configuration",
            ["Diag_SettingsXml"] = "Settings XML   ",
            ["Diag_LogFile"] = "Log File       ",
            ["Diag_FfmpegPath"] = "FFmpeg Path    ",
            ["Diag_ExplorerMenu"] = "Explorer Menu  ",
            ["Diag_LoadedPresets"] = "Loaded Presets ",
            ["Diag_NotInstalled"] = "Not installed",
            ["Diag_Registered"] = "Registered (HKCU)",
            ["Diag_NotRegistered"] = "Not Registered",
            ["Btn_OpenLogFolder"] = "Open Log Folder",
            ["Btn_CopyLogs"] = "Copy to Clipboard",
            ["Btn_ClearLogs"] = "Clear Logs",

            // HelpWindow
            ["Help_WindowTitle"] = "AllConvert — Help & Template Reference",
            ["Help_Header"] = "AllConvert Quick Guide & Reference",
            ["Help_Sec1Title"] = "1. Two Fast Ways to Convert & Resize Files",
            ["Help_Sec1Body"] = "• Directly in Main Window: Pick your desired Preset and drag & drop files or folders right onto AllConvert (Shortcuts: Ctrl+O to add files, F2 for Settings).\n• From Windows Explorer Context Menu: Open Settings → System & Explorer Menu → click \"Register / Update Explorer Context Menu\" (no Admin privileges required). Right-click any file(s) in Explorer → AllConvert → select your target format!",
            ["Help_Sec2Title"] = "2. Output File Path Template Tokens",
            ["Help_Sec2Body"] = "(p)            Input file directory           e.g. C:\\Music\\Artist\\Album\\\n(p:d)          My Documents folder            e.g. C:\\Users\\Name\\Documents\\\n(p:m)          My Music folder                e.g. C:\\Users\\Name\\Music\\\n(p:v)          My Videos folder               e.g. C:\\Users\\Name\\Videos\\\n(p:p)          My Pictures folder             e.g. C:\\Users\\Name\\Pictures\\\n(f) / (F)      Input file name (orig / UPPER) e.g. Song / SONG\n(o) / (O)      Output format extension        e.g. mp3 / MP3\n(i) / (I)      Input format extension         e.g. wav / WAV\n(d0) / (D0)    Immediate parent folder name   e.g. Album\n(d1) / (D1)    Grandparent folder name        e.g. Artist\n(n:i) / (n:c)  Page index / Total pages       e.g. 1 / 5 (for PDF → Images)\n(d:yyyy-MM-dd) Conversion date (.NET format)  e.g. 2026-11-26",
            ["Help_Sec3Title"] = "3. Supported Formats & PDF Resize Engine",
            ["Help_Sec3Body"] = "• Images (Works out-of-the-box): PNG, JPG, WEBP, AVIF, multi-size ICO (16..256px), BMP, TIFF, GIF, SVG, HEIC, PSD, RAW...\n• Documents & PDF Resize: Convert Images, TXT/MD/CSV/HTML, and Word/Excel/PowerPoint to PDF; Resize existing PDF pages by percentage (25%..200%), standard paper sizes (A4, A3, A5, B5, Letter, Legal), or custom mm while preserving vector text sharpness, plus compress embedded PDF images to shrink MB size!\n• Audio & Video (FFmpeg): MP3, FLAC, AAC, OGG, WAV, OPUS, M4A, MP4 (H.264 CPU/NVENC/AMF/QSV), MKV, WEBM (VP9), AVI, OGV, high-quality Animated GIF (1-click FFmpeg auto-downloader built into Settings)."
        }
    };

    public bool IsVietnamese => _currentLanguage.StartsWith("vi", StringComparison.OrdinalIgnoreCase);

    public string CurrentLanguage
    {
        get => _currentLanguage;
        set
        {
            var normalized = !string.IsNullOrWhiteSpace(value) && value.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? "en-US"
                : "vi-VN";

            if (!string.Equals(_currentLanguage, normalized, StringComparison.OrdinalIgnoreCase))
            {
                _currentLanguage = normalized;
                LanguageChanged?.Invoke(this, _currentLanguage);
            }
        }
    }

    public string this[string key] => Get(key);

    public static IReadOnlyCollection<string> GetAllKeys(string language)
        => Translations.TryGetValue(language, out var map) ? map.Keys : [];

    public string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;

        if (Translations.TryGetValue(_currentLanguage, out var map) && map.TryGetValue(key, out var val))
        {
            return val;
        }

        if (Translations["en-US"].TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        return key;
    }

    public string Format(string key, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, Get(key), args);

    public string FormatOption(object? value)
    {
        if (value is null) return string.Empty;
        var vi = IsVietnamese;

        return value switch
        {
            string s when s.Equals("vi-VN", StringComparison.OrdinalIgnoreCase) => "Tiếng Việt (vi-VN)",
            string s when s.Equals("en-US", StringComparison.OrdinalIgnoreCase) => "English (en-US)",

            OutputType ot => GetLocalizedOutputTypeLabel(ot, vi),

            PdfPageSizeMode psm => psm switch
            {
                PdfPageSizeMode.ScalePercent => vi ? "Thu phóng theo tỉ lệ (%)" : "Scale by Percentage (%)",
                PdfPageSizeMode.A4 => vi ? "Khổ A4 (210 × 297 mm)" : "A4 (210 × 297 mm)",
                PdfPageSizeMode.A3 => vi ? "Khổ A3 (297 × 420 mm)" : "A3 (297 × 420 mm)",
                PdfPageSizeMode.A5 => vi ? "Khổ A5 (148 × 210 mm)" : "A5 (148 × 210 mm)",
                PdfPageSizeMode.B5 => vi ? "Khổ B5 (176 × 250 mm)" : "B5 (176 × 250 mm)",
                PdfPageSizeMode.Letter => "US Letter (215.9 × 279.4 mm)",
                PdfPageSizeMode.Legal => "US Legal (215.9 × 355.6 mm)",
                PdfPageSizeMode.CustomMm => vi ? "Kích thước tùy chỉnh (mm)" : "Custom Size (mm)",
                _ => psm.ToString()
            },

            PdfPageOrientation po => po switch
            {
                PdfPageOrientation.Auto => vi ? "Tự động (Theo trang gốc)" : "Auto (Match Source)",
                PdfPageOrientation.Portrait => vi ? "Dọc (Portrait)" : "Portrait",
                PdfPageOrientation.Landscape => vi ? "Ngang (Landscape)" : "Landscape",
                _ => po.ToString()
            },

            PdfFitMode fm => fm switch
            {
                PdfFitMode.FitCenter => vi ? "Vừa khung & căn giữa" : "Fit & Center",
                PdfFitMode.Stretch => vi ? "Kéo giãn khít trang" : "Stretch to Fill",
                _ => fm.ToString()
            },

            InputPostConversionAction act => act switch
            {
                InputPostConversionAction.None => vi ? "Giữ nguyên file gốc" : "Keep original file",
                InputPostConversionAction.MoveToArchive => vi ? "Chuyển vào thư mục 'Conversion Archives'" : "Move to 'Conversion Archives'",
                InputPostConversionAction.RecycleBin => vi ? "Chuyển file gốc vào Thùng rác" : "Move original to Recycle Bin",
                InputPostConversionAction.Delete => vi ? "Xóa vĩnh viễn file gốc" : "Delete original file permanently",
                _ => act.ToString()
            },

            RotationAngle rot => rot switch
            {
                RotationAngle.None => vi ? "Không xoay (0°)" : "None (0°)",
                RotationAngle.Rotate90 => vi ? "Xoay 90° chiều kim đồng hồ" : "Rotate 90° CW",
                RotationAngle.Rotate180 => vi ? "Xoay 180°" : "Rotate 180°",
                RotationAngle.Rotate270 => vi ? "Xoay 270° chiều kim đồng hồ" : "Rotate 270° CW",
                _ => rot.ToString()
            },

            AudioEncodingMode aem => aem switch
            {
                AudioEncodingMode.VbrQuality => vi ? "Chất lượng biến thiên (VBR)" : "Variable Quality (VBR)",
                AudioEncodingMode.CbrBitrate => vi ? "Bitrate cố định (CBR)" : "Constant Bitrate (CBR)",
                _ => aem.ToString()
            },

            AudioChannelMode acm => acm switch
            {
                AudioChannelMode.Auto => vi ? "Tự động (Giữ nguyên)" : "Auto (Original)",
                AudioChannelMode.Mono => vi ? "Đơn kênh (Mono)" : "Mono (1 ch)",
                AudioChannelMode.Stereo => vi ? "Âm thanh nổi (Stereo)" : "Stereo (2 ch)",
                _ => acm.ToString()
            },

            HardwareAccelerationMode hw => hw switch
            {
                HardwareAccelerationMode.Auto => vi ? "Tự động (Ưu tiên GPU)" : "Auto (Prefer GPU)",
                HardwareAccelerationMode.Off => vi ? "Tắt (Chỉ dùng CPU)" : "Off (CPU Only)",
                HardwareAccelerationMode.NvidiaNvenc => "NVIDIA NVENC (H.264)",
                HardwareAccelerationMode.AmdAmf => "AMD AMF (H.264)",
                HardwareAccelerationMode.IntelQsv => "Intel QuickSync (H.264)",
                _ => hw.ToString()
            },

            VideoEncodingSpeed spd => spd switch
            {
                VideoEncodingSpeed.UltraFast => vi ? "Cực nhanh (UltraFast)" : "UltraFast",
                VideoEncodingSpeed.SuperFast => vi ? "Rất nhanh (SuperFast)" : "SuperFast",
                VideoEncodingSpeed.VeryFast => vi ? "Nhanh hơn (VeryFast)" : "VeryFast",
                VideoEncodingSpeed.Faster => vi ? "Nhanh (Faster)" : "Faster",
                VideoEncodingSpeed.Fast => vi ? "Khá nhanh (Fast)" : "Fast",
                VideoEncodingSpeed.Medium => vi ? "Cân bằng (Medium - Khuyên dùng)" : "Medium (Balanced)",
                VideoEncodingSpeed.Slow => vi ? "Chất lượng cao (Slow)" : "Slow (High Quality)",
                VideoEncodingSpeed.Slower => vi ? "Nén kỹ (Slower)" : "Slower",
                VideoEncodingSpeed.VerySlow => vi ? "Nén tối đa (VerySlow)" : "VerySlow",
                _ => spd.ToString()
            },

            int n when n == 0 => vi ? "Tự động / Giữ nguyên (0)" : "Auto / Keep Original (0)",
            _ => value.ToString() ?? string.Empty
        };
    }

    public static string GetLocalizedOutputTypeLabel(OutputType type, bool vi) => type switch
    {
        OutputType.Mp3 => vi ? "Âm thanh MP3 (.mp3)" : "MP3 Audio (.mp3)",
        OutputType.Flac => vi ? "Âm thanh gốc FLAC (.flac)" : "FLAC Lossless Audio (.flac)",
        OutputType.Aac => vi ? "Âm thanh AAC (.aac)" : "AAC Audio (.aac)",
        OutputType.Ogg => vi ? "Âm thanh Ogg Vorbis (.ogg)" : "Ogg Vorbis Audio (.ogg)",
        OutputType.Wav => vi ? "Âm thanh WAV PCM (.wav)" : "WAV PCM Audio (.wav)",
        OutputType.Opus => vi ? "Âm thanh Opus (.opus)" : "Opus Audio (.opus)",
        OutputType.M4a => vi ? "Âm thanh M4A (.m4a)" : "M4A Audio (.m4a)",
        OutputType.Mp4 => vi ? "Video MP4 H.264 (.mp4)" : "MP4 Video H.264 (.mp4)",
        OutputType.Mkv => vi ? "Video Matroska H.264 (.mkv)" : "Matroska Video H.264 (.mkv)",
        OutputType.Webm => vi ? "Video WebM VP9 (.webm)" : "WebM Video VP9 (.webm)",
        OutputType.Avi => vi ? "Video AVI (.avi)" : "AVI Video (.avi)",
        OutputType.Ogv => vi ? "Video Ogg Theora (.ogv)" : "Ogg Theora Video (.ogv)",
        OutputType.Gif => vi ? "Ảnh động GIF (.gif)" : "Animated GIF (.gif)",
        OutputType.Png => vi ? "Hình ảnh PNG (.png)" : "PNG Image (.png)",
        OutputType.Jpg => vi ? "Hình ảnh JPEG (.jpg)" : "JPEG Image (.jpg)",
        OutputType.Webp => vi ? "Hình ảnh WebP (.webp)" : "WebP Image (.webp)",
        OutputType.Avif => vi ? "Hình ảnh AVIF (.avif)" : "AVIF Image (.avif)",
        OutputType.Ico => vi ? "Biểu tượng Windows (.ico)" : "Windows Icon (.ico)",
        OutputType.Bmp => vi ? "Hình ảnh Bitmap (.bmp)" : "Bitmap Image (.bmp)",
        OutputType.Tiff => vi ? "Hình ảnh TIFF (.tiff)" : "TIFF Image (.tiff)",
        OutputType.Pdf => vi ? "Tài liệu PDF / Resize PDF (.pdf)" : "PDF Document / Resize PDF (.pdf)",
        _ => OutputTypeMetadata.GetDisplayName(type)
    };

    public event EventHandler<string>? LanguageChanged;
}
