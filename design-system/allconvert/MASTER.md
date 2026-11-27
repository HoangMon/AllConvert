# AllConvert Design System — MASTER Source of Truth

Generated & aligned with `ui-ux-pro-max-skill-2.15.0` (`Product #118: File Manager & Transfer` + `Product #109: Document Manager` + `Stack: wpf`).

---

## 1. Visual Direction & Style Priority

- **Primary Style:** Flat Design + Minimalism & Swiss Style
- **Secondary Styles:** Accessible & Ethical (WCAG 2.2 AA), Dark Mode Pairing
- **Stack:** `.NET 8 WPF` (`PerMonitorV2` High-DPI Aware)
- **Motion & Effects:** Fast `120ms–150ms` color/border shift on hover & press; zero layout-shifting transforms; zero heavy 3D/drop shadows; zero emojis used as structural icons.
- **Single Primary CTA Rule:** Each window exposes **one** `PrimaryButtonStyle` CTA (`+ Add Files...` in `MainWindow`; `Save Settings` in `SettingsWindow`). All other actions use `SecondaryButtonStyle`, `SubtleIconButtonStyle`, `ChipButtonStyle`, or `DangerButtonStyle` (visually separated for destructive actions).

---

## 2. Three-Layer Token Architecture

`Primitive Tokens` → `Semantic Theme Tokens (LightTheme.xaml / DarkTheme.xaml)` → `Component Styles (AppTheme.xaml)`.
**Strict Rule:** Zero raw `#HEX` values inside Window/View XAML (`MainWindow.xaml`, `SettingsWindow.xaml`, `DiagnosticsWindow.xaml`, `HelpWindow.xaml`).

### Semantic Color Palette (Verified WCAG AA >= 4.5:1 Text, >= 3:1 UI Boundaries)

| Semantic Token | Light Mode (`#118`) | Dark Mode (`#81/#157`) | Role & Contrast |
|----------------|---------------------|------------------------|-----------------|
| `SurfaceBgBrush` | `#F8FAFC` | `#0F172A` | App canvas background |
| `CardBgBrush` | `#FFFFFF` | `#192134` | Elevated surface / panel |
| `SubtleBgBrush` | `#F1F5FD` | `#222D45` | Grouped sub-card surface |
| `BorderBrushLight` | `#DCE6F7` | `#2D3B55` | Card & section dividers |
| `BorderBrushStrong` | `#94A3B8` | `#475569` | Interactive input & button borders (>= 3:1) |
| `PrimaryBrush` | `#2563EB` | `#3B82F6` | Primary CTA & active indicator |
| `PrimaryHoverBrush` | `#1D4ED8` | `#2563EB` | Primary hover state |
| `PrimaryPressedBrush` | `#1E40AF` | `#1D4ED8` | Primary active/pressed state |
| `PrimarySoftBrush` | `#EFF6FF` | `#1E3A5F` | Soft accent fill / empty drop icon circle |
| `FocusRingBrush` | `#2563EB` | `#60A5FA` | 2px keyboard focus ring (>= 3:1) |
| `TextPrimaryBrush` | `#0F172A` (17.4:1) | `#F8FAFC` (17.4:1) | Headings, filenames, primary controls |
| `TextSecondaryBrush` | `#334155` (10.3:1) | `#CBD5E1` (10.8:1) | Form labels, body copy |
| `TextMutedBrush` | `#475569` (7.1:1) | `#94A3B8` (5.6:1) | Helper text, folder paths, metadata |
| `AccentBannerBgBrush` | `#FFF7ED` | `#2C1D11` | Inline PDF Resize toolbar surface |
| `AccentBannerBorderBrush` | `#FB923C` | `#9A3412` | Inline PDF Resize toolbar border |
| `AccentBannerFgBrush` | `#9A3412` | `#FDBA74` | Inline PDF Resize heading text |
| `SuccessBrush` / `SuccessSoftBrush` | `#047857` / `#ECFDF5` | `#34D399` / `#064E3B` | Completed job badge & banner |
| `DangerBrush` / `DangerSoftBrush` | `#DC2626` / `#FEF2F2` | `#F87171` / `#451A1A` | Error message & destructive buttons |
| `WarningBrush` / `WarningSoftBrush` | `#B45309` / `#FFFBEB` | `#FBBF24` / `#452B09` | Canceled state badge |

### File-Category Functional Badges (`#118` File Type Color Coding)

- **Document / PDF:** `#EA580C` (Amber-Orange)
- **Image:** `#7C3AED` (Violet)
- **Video:** `#DB2777` (Rose)
- **Audio:** `#0D9488` (Teal)

---

## 3. Typography, Spacing & Iconography Scales

- **Font Stack:** `Segoe UI` (UI & Vietnamese diacritics), `Consolas` (Templates, CLI args, Diagnostics logs).
- **Type Scale:** `11.5px` (Badge/Code meta), `12.5px` (Form label), `13.5px` (Body/Input), `15.5px` (Section/Card title), `20px` (App header).
- **Tabular Figures:** `Typography.NumeralAlignment="Tabular"` on progress percentages, counters, and ETA timers to prevent layout jitter.
- **Spacing Scale (4/8dp rhythm):** `4`, `8`, `12`, `16`, `24` dip (`Margin` / `Padding`). Minimum `8px` gap between adjacent interactive buttons.
- **Control Hit Targets:** Standard buttons `MinHeight="36"`, Icon-only action buttons `Width="36" Height="36"`.
- **Vector Icon System (`Themes/Icons.xaml`):**
  - 100% `StreamGeometry` vector paths (`StrokeThickness="1.75"`, `StrokeStartLineCap="Round"`, `StrokeEndLineCap="Round"`, `StrokeLineJoin="Round"`).
  - Tokenized sizes: `IconSm = 14`, `IconMd = 16`, `IconLg = 24`.
  - **Zero emojis** in structural UI, tabs, headers, badges, or buttons.

---

## 4. WPF Architecture & Accessibility Checklist (`wpf.csv` + WCAG 2.2 AA)

- **High-DPI:** `PerMonitorV2` declared in `app.manifest`.
- **List Virtualization:** `VirtualizingPanel.IsVirtualizing="True"` + `VirtualizationMode="Recycling"` on conversion queue and preset lists.
- **Proportional Layout:** Star-sized (`*`) responsive columns with `MinWidth` instead of rigid pixel widths.
- **Keyboard Shortcuts (`Window.InputBindings`):**
  - `MainWindow`: `Ctrl+O` (Add Files), `F2` (Settings), `Ctrl+L` (Diagnostics), `F1` (Help), `Esc` (Stop auto-close countdown).
  - `SettingsWindow`: `Ctrl+S` (Save), `Ctrl+N` (New Preset), `Ctrl+D` (Duplicate), `Esc` (Close).
- **Screen Reader & Focus:**
  - `AutomationProperties.Name` set on every icon-only button and interactive control.
  - `AutomationProperties.AccessibilityView="Raw"` set on decorative vector icons adjacent to visible text.
  - `FocusVisualStyle` renders a clear `2px` `FocusRingBrush` outline on keyboard tab focus.
  - Drag-and-drop interactions always have full single-click & keyboard equivalents (`+ Add Files`, `Move Up`, `Move Down`).
