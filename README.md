# AllConvert — Windows File Converter & Explorer Context Menu Studio

**AllConvert** là bản tái thiết kế hoàn chỉnh (clean-room C# / .NET 8 WPF clone) lấy cảm hứng từ [Tichau/FileConverter](https://github.com/Tichau/FileConverter) (v2.2), cho phép chuyển đổi và nén hàng loạt tập tin cực nhanh ngay từ **Menu Chuột phải Windows Explorer** hoặc **Kéo & thả trực tiếp (Drag & Drop)** trên giao diện chính.

---

## Tính năng nổi bật

1. **Vòng Xoay Chuyển Nhanh tại Con trỏ Chuột (Radial Donut Wheel — lấy cảm hứng từ `KnifeLemon/Filee`)**
   - **Giữ `Ctrl` + Kéo file từ Windows Explorer / Desktop:** Vòng xoay định dạng bật ngay tại vị trí con trỏ chuột (không chiếm quyền điều khiển cửa sổ nên luồng kéo-thả của Explorer không bị ngắt). Rê vào ô định dạng (`PNG`, `WEBP`, `PDF`, `JPG 70%`, `ICO`, `BMP`, `TIFF`, `AVIF`...) và thả chuột để chuyển đổi ngay kèm vòng tiến trình tròn ở tâm!
   - **Lật 2 mặt Vòng xoay (`Tab` hoặc Lăn con lăn chuột):** Đổi nhanh giữa mặt định dạng phổ biến và mặt các Preset thu phóng / nén tuỳ chỉnh.
   - **Tích hợp trực tiếp ngay trên màn hình chính (`MainWindow`)**, phím tắt `Ctrl+Space`, và mục `Vòng xoay chuyển nhanh...` (`--wheel`) trên Menu Chuột phải Windows Explorer.

2. **Tích hợp Menu Chuột phải Windows Explorer (Không cần quyền Admin)**
   - Đăng ký trực tiếp trên `HKCU\Software\Classes\SystemFileAssociations` theo từng đuôi file tương thích.
   - Hỗ trợ **Thư mục Preset lồng nhau (Preset Folders)** ngay trong menu chuột phải.
   - Không giới hạn số lượng file chọn cùng lúc (`MultiSelectModel = Player` vượt giới hạn 15 file của Windows) và tự động gom nhóm nhiều file vào **một cửa sổ xử lý duy nhất** qua giao thức **Named Pipe IPC**.

2. **Đầy đủ các nhóm Định dạng & Engine xử lý**
   - **Hình ảnh (`Magick.NET` tích hợp sẵn — chạy ngay lập tức):**
     - Đầu ra: `PNG`, `JPG`, `WEBP`, `AVIF`, `ICO` đa độ phân giải (`16x16` đến `256x256`), `BMP`, `TIFF`, `GIF`.
     - Đầu vào: `arw, avif, bmp, cr2, dds, dng, exr, gif, heic, heif, ico, jfif, jpg, jpeg, nef, png, psd, raf, svg, tga, tif, tiff, webp, pdf`.
     - Tuỳ chỉnh chất lượng nén, phóng to/thu nhỏ theo `%`, tự động xoay EXIF (`AutoOrient`) & xoay góc `90°/180°/270°`.
   - **Âm thanh & Video (`FFmpeg` kèm trình tải tự động 1-Click trong Cài đặt):**
     - Âm thanh đầu ra: `MP3`, `FLAC`, `AAC`, `OGG`, `WAV`, `OPUS`, `M4A` (hỗ trợ trích xuất âm thanh từ video, VBR/CBR, Mono/Stereo, Sample Rate, chỉnh **Tốc độ Tempo `0.5x..2.0x`** và **Cao độ Pitch `-12..+12 semitones`**).
     - Video đầu ra: `MP4 (H.264)`, `MKV`, `WEBM (VP9)`, `AVI`, `OGV`, `GIF động` chất lượng cao (bảng màu `palettegen + paletteuse`).
     - Hỗ trợ tăng tốc phần cứng GPU: **NVIDIA NVENC**, **AMD AMF**, **Intel QSV** (tự động fallback sang CPU `libx264` nếu máy không có GPU tương ứng) và tuỳ chọn ghi đè tham số dòng lệnh FFmpeg tuỳ chỉnh.
   - **Tài liệu & Resize / Nén PDF (`PDFsharp` + `Magick.NET` + Microsoft Office COM / LibreOffice):**
     - **Resize trang PDF trực tiếp (`PDF → PDF` giữ nguyên chữ & đồ hoạ vector):** Thu phóng theo tỉ lệ `%` (`25%..200%`), đổi sang khổ giấy chuẩn (`A4`, `A3`, `A5`, `B5`, `Letter`, `Legal`) hoặc kích thước `Rộng × Cao (mm)` tuỳ chỉnh, chọn chiều trang (`Auto` / `Portrait` / `Landscape`), chừa lề trang (`mm`) và xoay trang (`90°/180°/270°`).
     - **Nén giảm dung lượng file PDF:** Nén luồng Flate tối đa + tự động tối ưu độ phân giải & chất lượng các ảnh nhúng bên trong PDF để giảm mạnh dung lượng MB.
     - Chuyển mọi định dạng Ảnh, `TXT`, `MD` (Markdown), `CSV`, `HTML` tiếng Việt Unicode, và `DOC/DOCX/ODT/RTF`, `XLS/XLSX/ODS`, `PPT/PPTX/ODP` sang `PDF`.

3. **Preset Studio 3 Cột & Mẫu Đường dẫn Đầu ra (`Output File Path Template`)**
   - Tạo mới, nhân bản, xoá, kéo-thả sắp xếp thứ tự, nhập/xuất Preset ra file `.xml`.
   - Hỗ trợ đầy đủ cú pháp mẫu đường dẫn của FileConverter:
     `(p)`, `(p:d)`, `(p:m)`, `(p:v)`, `(p:p)`, `(f)`/`(F)`, `(o)`/`(O)`, `(i)`/`(I)`, `(d0)`/`(D0)`, `(d1)`/`(D1)`, `(n:i)`, `(n:c)`, `(d:yyyy-MM-dd)` kèm khung xem trước trực tiếp (Live Preview).
   - Hậu xử lý file gốc sau khi thành công: Giữ nguyên, chuyển vào thư mục `Conversion Archives`, chuyển vào `Recycle Bin`, hoặc xoá file gốc; tuỳ chọn tự động copy file kết quả vào Clipboard.

4. **Hiển thị Tiến trình Hiện đại**
   - Thanh tiến trình từng tác vụ + ước tính thời gian còn lại (ETA) + **Thanh tiến trình trên Windows Taskbar (`TaskbarItemInfo`)**.
   - Hỗ trợ song ngữ **Tiếng Việt (`vi-VN`)** và **English (`en-US`)**.

---

## Cấu trúc Dự án

```text
AllConvert/
├── AllConvert.sln
├── src/
│   ├── AllConvert.Core/          # Models, Preset Engine, Template Engine, Image/FFmpeg/Document Engines, IPC & Registry Menu
│   └── AllConvert.App/           # Ứng dụng giao diện WPF (.NET 8): MainWindow, SettingsWindow, DiagnosticsWindow, HelpWindow
└── tests/
    └── AllConvert.Tests/         # Bộ kiểm thử tự động xUnit (End-to-end Image, PDF, Template, Settings XML, IPC, Registry)
```

---

## Cách Build, Kiểm thử & Chạy Ứng dụng

```powershell
# Build toàn bộ solution
dotnet build AllConvert.sln

# Chạy bộ kiểm thử tự động
dotnet test AllConvert.sln

# Khởi chạy ứng dụng chính
dotnet run --project src/AllConvert.App/AllConvert.App.csproj
```

### Tham số Dòng lệnh (CLI)
```powershell
# Mở trực tiếp cửa sổ Cài đặt & Preset Studio
AllConvert.App.exe --settings

# Chuyển đổi file theo tên hoặc ID Preset
AllConvert.App.exe --convert --preset "To Webp" "D:\Photos\img1.png" "D:\Photos\img2.png"

# Đăng ký / gỡ đăng ký Menu Chuột phải Windows Explorer
AllConvert.App.exe --register-menu
AllConvert.App.exe --unregister-menu
```
