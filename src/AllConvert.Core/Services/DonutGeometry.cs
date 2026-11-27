namespace AllConvert.Core.Services;

public enum DonutHitKind
{
    None,
    CenterHub,
    Slice,
    Outside
}

public readonly record struct DonutHitResult(DonutHitKind Kind, int SliceIndex);

public readonly record struct DonutSliceArc(
    int Index,
    double CenterAngleDeg,
    (double X, double Y) InnerStart,
    (double X, double Y) OuterStart,
    (double X, double Y) OuterEnd,
    (double X, double Y) InnerEnd,
    bool IsLargeArc,
    (double X, double Y) LabelCenter);

/// <summary>
/// Pure geometry & hit-testing math for the Filee-inspired Radial Donut menu.
/// Slice 0 is centered at 12 o'clock (-90 degrees) and slices proceed clockwise
/// with a constant parallel pixel gap between adjacent wedges.
/// </summary>
public static class DonutGeometry
{
    public static IReadOnlyList<DonutSliceArc> ComputeSlices(
        int sliceCount,
        double centerX,
        double centerY,
        double baseInnerRadius,
        double baseOuterRadius,
        double gapPixels = 5.0,
        Func<int, double>? hoverAmountPerSlice = null,
        double hoverPopOutPixels = 14.0)
    {
        if (sliceCount <= 0) return [];

        var result = new List<DonutSliceArc>(sliceCount);
        var stepDeg = 360.0 / sliceCount;
        var halfGap = Math.Max(0.0, gapPixels * 0.5);

        for (var i = 0; i < sliceCount; i++)
        {
            var t = Math.Clamp(hoverAmountPerSlice?.Invoke(i) ?? 0.0, 0.0, 1.0);
            var rIn = baseInnerRadius + t * (hoverPopOutPixels * 0.30);
            var rOut = baseOuterRadius + t * hoverPopOutPixels;

            var centerDeg = -90.0 + i * stepDeg;

            if (sliceCount == 1)
            {
                // Single full-circle fallback split slightly at bottom
                var a1 = -89.0 * Math.PI / 180.0;
                var a2 = 269.0 * Math.PI / 180.0;
                var rMid = (rIn + rOut) * 0.5;
                result.Add(new DonutSliceArc(
                    0,
                    centerDeg,
                    Polar(centerX, centerY, rIn, a1),
                    Polar(centerX, centerY, rOut, a1),
                    Polar(centerX, centerY, rOut, a2),
                    Polar(centerX, centerY, rIn, a2),
                    IsLargeArc: true,
                    Polar(centerX, centerY, rMid, -Math.PI * 0.5)));
                continue;
            }

            var startRayRad = (centerDeg - stepDeg * 0.5) * Math.PI / 180.0;
            var endRayRad = (centerDeg + stepDeg * 0.5) * Math.PI / 180.0;

            // Parallel pixel gap offset: delta = asin(halfGap / R)
            var inDelta = Math.Asin(Math.Min(0.45, halfGap / Math.Max(10.0, rIn)));
            var outDelta = Math.Asin(Math.Min(0.45, halfGap / Math.Max(10.0, rOut)));

            var inStartAngle = startRayRad + inDelta;
            var inEndAngle = endRayRad - inDelta;
            var outStartAngle = startRayRad + outDelta;
            var outEndAngle = endRayRad - outDelta;

            if (inEndAngle <= inStartAngle)
            {
                var mid = (startRayRad + endRayRad) * 0.5;
                inStartAngle = mid - 0.02;
                inEndAngle = mid + 0.02;
            }

            if (outEndAngle <= outStartAngle)
            {
                var mid = (startRayRad + endRayRad) * 0.5;
                outStartAngle = mid - 0.02;
                outEndAngle = mid + 0.02;
            }

            var centerRad = centerDeg * Math.PI / 180.0;
            var labelRadius = (rIn + rOut) * 0.5;
            var isLargeArc = (outEndAngle - outStartAngle) > Math.PI;

            result.Add(new DonutSliceArc(
                i,
                centerDeg,
                Polar(centerX, centerY, rIn, inStartAngle),
                Polar(centerX, centerY, rOut, outStartAngle),
                Polar(centerX, centerY, rOut, outEndAngle),
                Polar(centerX, centerY, rIn, inEndAngle),
                isLargeArc,
                Polar(centerX, centerY, labelRadius, centerRad)));
        }

        return result;
    }

    public static DonutHitResult HitTest(
        double x,
        double y,
        double centerX,
        double centerY,
        int sliceCount,
        double hubRadius,
        double innerRadius,
        double outerRadius,
        double outerDismissBuffer = 45.0)
    {
        var dx = x - centerX;
        var dy = y - centerY;
        var dist = Math.Sqrt(dx * dx + dy * dy);

        if (dist <= hubRadius)
        {
            return new DonutHitResult(DonutHitKind.CenterHub, -1);
        }

        if (dist > outerRadius + outerDismissBuffer)
        {
            return new DonutHitResult(DonutHitKind.Outside, -1);
        }

        if (sliceCount <= 0 || dist < innerRadius - 8.0)
        {
            return new DonutHitResult(DonutHitKind.None, -1);
        }

        // Angle where 12 o'clock (-90 deg) is the center of slice 0
        var angleDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        var stepDeg = 360.0 / sliceCount;
        var shifted = (angleDeg + 90.0 + stepDeg * 0.5) % 360.0;
        if (shifted < 0) shifted += 360.0;

        var index = (int)Math.Floor(shifted / stepDeg) % sliceCount;
        return new DonutHitResult(DonutHitKind.Slice, index);
    }

    private static (double X, double Y) Polar(double cx, double cy, double r, double angleRad)
        => (cx + r * Math.Cos(angleRad), cy + r * Math.Sin(angleRad));
}
