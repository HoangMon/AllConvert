using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AllConvert.App.Services;
using AllConvert.Core.Services;

namespace AllConvert.App.Controls;

/// <summary>
/// Hardware-accelerated vector Radial Donut Wheel control inspired by KnifeLemon/Filee.
/// Supports smooth 60fps wedge pop-out on hover/drag, Tab/MouseWheel 2-face flip,
/// keyboard navigation (Arrows, 1..9, Enter, Esc), and live center-hub progress arc.
/// </summary>
public sealed class DonutWheelControl : FrameworkElement
{
    public const double DefaultControlSize = 376.0;
    public const double HubRadius = 56.0;
    public const double InnerRingRadius = 70.0;
    public const double OuterRingRadius = 154.0;
    public const double HoverPopPixels = 14.0;

    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface UiMediumTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

    private readonly DispatcherTimer _animTimer;
    private IReadOnlyList<DonutSliceDescriptor> _frontSlices = [];
    private IReadOnlyList<DonutSliceDescriptor> _backSlices = [];
    private bool _showingBackFace;
    private double[] _hoverAmounts = [];
    private int _hoveredIndex = -1;

    // 200ms horizontal flip state
    private bool _isFlipping;
    private int _flipPhase; // 0 = shrinking to edge-on, 1 = expanding new face
    private double _flipScaleX = 1.0;
    private DateTime _lastWheelFlipUtc = DateTime.MinValue;

    private string _centerTitle = "Drop files";
    private string _centerSubtitle = "Esc to close";
    private double _conversionProgress;
    private bool _isConverting;
    private bool _isCompleted;

    public DonutWheelControl()
    {
        Width = DefaultControlSize;
        Height = DefaultControlSize;
        Focusable = true;
        FocusVisualStyle = null;
        AllowDrop = true;
        SnapsToDevicePixels = true;

        _animTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _animTimer.Tick += OnAnimationTick;

        ThemeService.ThemeChanged += (_, _) => InvalidateVisual();
        LocalizationService.Instance.LanguageChanged += (_, _) => InvalidateVisual();
    }

    public bool IsEmbeddedMode { get; set; }

    public IReadOnlyList<DonutSliceDescriptor> ActiveSlices
        => _showingBackFace && _backSlices.Count > 0 ? _backSlices : _frontSlices;

    public bool HasBackFace => _backSlices.Count > 0;

    public int HoveredIndex
    {
        get => _hoveredIndex;
        private set
        {
            if (_hoveredIndex == value) return;
            _hoveredIndex = value;
            EnsureAnimationRunning();
            InvalidateVisual();
        }
    }

    public DonutSliceDescriptor? HoveredSlice
    {
        get
        {
            var slices = ActiveSlices;
            return _hoveredIndex >= 0 && _hoveredIndex < slices.Count ? slices[_hoveredIndex] : null;
        }
    }

    public event EventHandler<DonutSliceDescriptor>? SliceInvoked;
    public event EventHandler? DismissRequested;

    public void SetFaces(DonutFaceSet faceSet, string? customSubtitle = null)
    {
        _frontSlices = faceSet.FrontSlices;
        _backSlices = faceSet.BackSlices;
        _showingBackFace = false;
        _centerTitle = faceSet.CenterSummary;
        _centerSubtitle = customSubtitle ?? GetDefaultHubSubtitle();
        _isConverting = false;
        _isCompleted = false;
        _conversionProgress = 0.0;

        ResetHoverBuffer();
        InvalidateVisual();
    }

    public void SetProgressState(double progress, string statusTitle, bool completed = false)
    {
        _isConverting = !completed;
        _isCompleted = completed;
        _conversionProgress = Math.Clamp(progress, 0.0, 1.0);
        _centerTitle = statusTitle;
        _centerSubtitle = completed
            ? LocalizationService.Instance["Done"]
            : $"{(int)Math.Round(_conversionProgress * 100)}%";
        InvalidateVisual();
    }

    public void FlipFace()
    {
        if (!HasBackFace || _isFlipping || _isConverting) return;

        // Respect OS reduced-motion preference (ui-ux-pro-max reduced-motion rule)
        if (!SystemParameters.ClientAreaAnimation)
        {
            _showingBackFace = !_showingBackFace;
            ResetHoverBuffer();
            _centerSubtitle = GetDefaultHubSubtitle();
            InvalidateVisual();
            return;
        }

        _isFlipping = true;
        _flipPhase = 0;
        EnsureAnimationRunning();
    }

    public DonutHitResult UpdatePointerPosition(Point localPoint)
    {
        var cx = ActualWidth > 0 ? ActualWidth * 0.5 : DefaultControlSize * 0.5;
        var cy = ActualHeight > 0 ? ActualHeight * 0.5 : DefaultControlSize * 0.5;
        var slices = ActiveSlices;

        var hit = DonutGeometry.HitTest(
            localPoint.X,
            localPoint.Y,
            cx,
            cy,
            slices.Count,
            HubRadius,
            InnerRingRadius,
            OuterRingRadius + HoverPopPixels);

        HoveredIndex = hit.Kind == DonutHitKind.Slice ? hit.SliceIndex : -1;
        Cursor = hit.Kind is DonutHitKind.Slice or DonutHitKind.CenterHub ? Cursors.Hand : Cursors.Arrow;
        return hit;
    }

    public void ClearHover()
    {
        HoveredIndex = -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UpdatePointerPosition(e.GetPosition(this));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ClearHover();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var hit = UpdatePointerPosition(e.GetPosition(this));

        if (hit.Kind == DonutHitKind.Slice && HoveredSlice is { } slice)
        {
            e.Handled = true;
            SliceInvoked?.Invoke(this, slice);
        }
        else if (!IsEmbeddedMode && hit.Kind is DonutHitKind.CenterHub or DonutHitKind.Outside)
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!HasBackFace) return;

        var now = DateTime.UtcNow;
        if ((now - _lastWheelFlipUtc).TotalMilliseconds < 220) return;
        _lastWheelFlipUtc = now;
        FlipFace();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var slices = ActiveSlices;
        if (slices.Count == 0) return;

        if (e.Key == Key.Escape)
        {
            DismissRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Tab)
        {
            FlipFace();
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Right or Key.Down)
        {
            HoveredIndex = (_hoveredIndex + 1 + slices.Count) % slices.Count;
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Left or Key.Up)
        {
            HoveredIndex = (_hoveredIndex - 1 + slices.Count) % slices.Count;
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Enter or Key.Space && HoveredSlice is { } active)
        {
            SliceInvoked?.Invoke(this, active);
            e.Handled = true;
            return;
        }

        // Number keys 1..9 invoke slice directly
        if (e.Key is >= Key.D1 and <= Key.D9)
        {
            var idx = e.Key - Key.D1;
            if (idx < slices.Count)
            {
                HoveredIndex = idx;
                SliceInvoked?.Invoke(this, slices[idx]);
                e.Handled = true;
            }
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var w = ActualWidth > 0 ? ActualWidth : DefaultControlSize;
        var h = ActualHeight > 0 ? ActualHeight : DefaultControlSize;
        var cx = w * 0.5;
        var cy = h * 0.5;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Soft vector ambient halo so transparent hit testing works across the ring
        var ambientBrush = new RadialGradientBrush(
            Color.FromArgb((byte)(ThemeService.IsDarkMode ? 95 : 38), 15, 23, 42),
            Color.FromArgb(0, 15, 23, 42));
        ambientBrush.Freeze();
        dc.DrawEllipse(ambientBrush, null, new Point(cx, cy + 3), OuterRingRadius + 18, OuterRingRadius + 18);

        var sliceBg = GetBrush("DonutSliceBgBrush", Colors.WhiteSmoke);
        var sliceBorder = GetBrush("DonutSliceBorderBrush", Colors.White);
        var hoverBg = GetBrush("DonutSliceHoverBgBrush", Color.FromRgb(110, 104, 238));
        var hoverBorder = GetBrush("DonutSliceHoverBorderBrush", Colors.White);
        var sliceFg = GetBrush("DonutSliceFgBrush", Color.FromRgb(24, 24, 27));
        var sliceSubFg = GetBrush("DonutSliceSubFgBrush", Color.FromRgb(82, 82, 91));
        var hoverFg = GetBrush("DonutSliceHoverFgBrush", Colors.White);
        var hoverSubFg = GetBrush("DonutSliceHoverSubFgBrush", Color.FromRgb(224, 231, 255));
        var hubBg = GetBrush("DonutHubBgBrush", Colors.White);
        var hubBorder = GetBrush("DonutHubBorderBrush", Color.FromRgb(228, 228, 231));
        var primaryBrush = GetBrush("PrimaryBrush", Color.FromRgb(37, 99, 235));
        var successBrush = GetBrush("SuccessBrush", Color.FromRgb(4, 120, 87));
        var textPrimary = GetBrush("TextPrimaryBrush", Color.FromRgb(15, 23, 42));
        var textMuted = GetBrush("TextMutedBrush", Color.FromRgb(71, 85, 105));

        var normalPen = new Pen(sliceBorder, 1.8);
        normalPen.Freeze();
        var hoverPen = new Pen(hoverBorder, 2.4);
        hoverPen.Freeze();

        var slices = ActiveSlices;
        if (slices.Count > 0)
        {
            dc.PushTransform(new ScaleTransform(_flipScaleX, 1.0, cx, cy));

            var arcs = DonutGeometry.ComputeSlices(
                slices.Count,
                cx,
                cy,
                InnerRingRadius,
                OuterRingRadius,
                gapPixels: 5.0,
                i => i < _hoverAmounts.Length ? _hoverAmounts[i] : 0.0,
                HoverPopPixels);

            // Draw non-hovered slices first, then hovered slice on top for clean rim overlap
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < arcs.Count; i++)
                {
                    var isHovered = i == _hoveredIndex;
                    if ((pass == 0 && isHovered) || (pass == 1 && !isHovered))
                    {
                        continue;
                    }

                    var arc = arcs[i];
                    var t = i < _hoverAmounts.Length ? _hoverAmounts[i] : 0.0;
                    var rIn = InnerRingRadius + t * (HoverPopPixels * 0.30);
                    var rOut = OuterRingRadius + t * HoverPopPixels;

                    var geo = BuildSectorGeometry(arc, rIn, rOut);
                    var fill = t > 0.45 ? hoverBg : sliceBg;
                    var pen = t > 0.45 ? hoverPen : normalPen;
                    dc.DrawGeometry(fill, pen, geo);

                    // Draw slice Title & optional Subtitle
                    var desc = slices[i];
                    var fg = t > 0.45 ? hoverFg : sliceFg;
                    var subFg = t > 0.45 ? hoverSubFg : sliceSubFg;

                    var titleFt = new FormattedText(
                        desc.Title,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        UiBoldTypeface,
                        14.5,
                        fg,
                        dpi);

                    if (string.IsNullOrWhiteSpace(desc.Subtitle))
                    {
                        dc.DrawText(
                            titleFt,
                            new Point(arc.LabelCenter.X - titleFt.Width * 0.5, arc.LabelCenter.Y - titleFt.Height * 0.5));
                    }
                    else
                    {
                        var subFt = new FormattedText(
                            desc.Subtitle,
                            CultureInfo.CurrentUICulture,
                            FlowDirection.LeftToRight,
                            UiMediumTypeface,
                            11.5,
                            subFg,
                            dpi);

                        var totalH = titleFt.Height + subFt.Height - 1.0;
                        var topY = arc.LabelCenter.Y - totalH * 0.5;
                        dc.DrawText(titleFt, new Point(arc.LabelCenter.X - titleFt.Width * 0.5, topY));
                        dc.DrawText(subFt, new Point(arc.LabelCenter.X - subFt.Width * 0.5, topY + titleFt.Height - 1.5));
                    }
                }
            }

            dc.Pop();
        }

        // Draw Center Hub Circle
        var hubPen = new Pen(hubBorder, 1.5);
        hubPen.Freeze();
        dc.DrawEllipse(hubBg, hubPen, new Point(cx, cy), HubRadius, HubRadius);

        // Draw Circular Progress Ring inside Hub when converting or completed
        if ((_isConverting || _isCompleted) && _conversionProgress > 0.01)
        {
            var arcBrush = _isCompleted ? successBrush : primaryBrush;
            var ringPen = new Pen(arcBrush, 4.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            ringPen.Freeze();

            if (_conversionProgress >= 0.995)
            {
                dc.DrawEllipse(null, ringPen, new Point(cx, cy), HubRadius - 5.0, HubRadius - 5.0);
            }
            else
            {
                var ringR = HubRadius - 5.0;
                var startAngle = -Math.PI * 0.5;
                var endAngle = startAngle + _conversionProgress * Math.PI * 2.0;
                var pStart = new Point(cx + ringR * Math.Cos(startAngle), cy + ringR * Math.Sin(startAngle));
                var pEnd = new Point(cx + ringR * Math.Cos(endAngle), cy + ringR * Math.Sin(endAngle));

                var ringGeo = new StreamGeometry();
                using (var ctx = ringGeo.Open())
                {
                    ctx.BeginFigure(pStart, isFilled: false, isClosed: false);
                    ctx.ArcTo(pEnd, new Size(ringR, ringR), 0, _conversionProgress > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
                }
                ringGeo.Freeze();
                dc.DrawGeometry(null, ringPen, ringGeo);
            }
        }

        // Center Hub Primary & Secondary Text
        var hubTitleFt = new FormattedText(
            _centerTitle,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            UiBoldTypeface,
            15.0,
            textPrimary,
            dpi)
        {
            MaxTextWidth = HubRadius * 1.75,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };

        var hubSubFt = new FormattedText(
            _centerSubtitle,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            UiMediumTypeface,
            11.0,
            textMuted,
            dpi)
        {
            MaxTextWidth = HubRadius * 1.8,
            MaxLineCount = 2,
            TextAlignment = TextAlignment.Center
        };

        var hubTotalH = hubTitleFt.Height + hubSubFt.Height + 1.0;
        var hubStartY = cy - hubTotalH * 0.5;
        dc.DrawText(hubTitleFt, new Point(cx - HubRadius * 0.875, hubStartY));
        dc.DrawText(hubSubFt, new Point(cx - HubRadius * 0.9, hubStartY + hubTitleFt.Height + 1.0));
    }

    private static StreamGeometry BuildSectorGeometry(DonutSliceArc arc, double rIn, double rOut)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(arc.InnerStart.X, arc.InnerStart.Y), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(arc.OuterStart.X, arc.OuterStart.Y), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(
                new Point(arc.OuterEnd.X, arc.OuterEnd.Y),
                new Size(rOut, rOut),
                0,
                arc.IsLargeArc,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
            ctx.LineTo(new Point(arc.InnerEnd.X, arc.InnerEnd.Y), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(
                new Point(arc.InnerStart.X, arc.InnerStart.Y),
                new Size(rIn, rIn),
                0,
                arc.IsLargeArc,
                SweepDirection.Counterclockwise,
                isStroked: true,
                isSmoothJoin: true);
        }
        geo.Freeze();
        return geo;
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        var anyActive = false;

        // 1. Smooth wedge pop-out interpolation
        for (var i = 0; i < _hoverAmounts.Length; i++)
        {
            var target = i == _hoveredIndex ? 1.0 : 0.0;
            var diff = target - _hoverAmounts[i];
            if (Math.Abs(diff) > 0.008)
            {
                _hoverAmounts[i] += diff * 0.34;
                anyActive = true;
            }
            else
            {
                _hoverAmounts[i] = target;
            }
        }

        // 2. 2-face horizontal flip animation
        if (_isFlipping)
        {
            anyActive = true;
            if (_flipPhase == 0)
            {
                _flipScaleX -= 0.18;
                if (_flipScaleX <= 0.06)
                {
                    _flipScaleX = 0.06;
                    _showingBackFace = !_showingBackFace;
                    ResetHoverBuffer();
                    _centerSubtitle = GetDefaultHubSubtitle();
                    _flipPhase = 1;
                }
            }
            else
            {
                _flipScaleX += 0.18;
                if (_flipScaleX >= 1.0)
                {
                    _flipScaleX = 1.0;
                    _isFlipping = false;
                }
            }
        }

        InvalidateVisual();

        if (!anyActive)
        {
            _animTimer.Stop();
        }
    }

    private void ResetHoverBuffer()
    {
        var count = ActiveSlices.Count;
        _hoverAmounts = new double[count];
        if (_hoveredIndex >= count) _hoveredIndex = -1;
    }

    private void EnsureAnimationRunning()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            for (var i = 0; i < _hoverAmounts.Length; i++)
            {
                _hoverAmounts[i] = i == _hoveredIndex ? 1.0 : 0.0;
            }
            return;
        }

        if (!_animTimer.IsEnabled)
        {
            _animTimer.Start();
        }
    }

    private string GetDefaultHubSubtitle()
    {
        if (IsEmbeddedMode)
        {
            return HasBackFace
                ? LocalizationService.Instance["Wheel_TabFlip"]
                : (LocalizationService.Instance.IsVietnamese ? "Thả hoặc nhấn ô" : "Drop or click slice");
        }

        return HasBackFace
            ? $"{LocalizationService.Instance["Wheel_EscToClose"]}\n{LocalizationService.Instance["Wheel_TabFlip"]}"
            : LocalizationService.Instance["Wheel_EscToClose"];
    }

    private Brush GetBrush(string key, Color fallback)
    {
        if (Application.Current?.TryFindResource(key) is Brush b)
        {
            return b;
        }
        var solid = new SolidColorBrush(fallback);
        solid.Freeze();
        return solid;
    }
}
