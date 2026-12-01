namespace FinTrack.Modules.Markets.Application.Markets;

public static class PriceChartBuilder
{
    public const decimal Width = 760m;
    public const decimal PriceHeight = 268m;
    public const decimal VolumeHeight = 112m;
    public const decimal VolumePlotTop = 16m;
    public const decimal VolumePlotBottom = 100m;
    private const decimal PlotLeft = 72m;
    private const decimal PlotRight = 744m;
    private const decimal PriceTop = 16m;
    private const decimal PriceBottom = 228m;
    private const int MaxPoints = 320;

    public static PriceChart? Build(IReadOnlyList<MarketBarItem> chronological)
    {
        if (chronological.Count == 0)
        {
            return null;
        }

        var indexes = SampleIndexes(chronological.Count, MaxPoints);
        var closes = indexes.Select(index => chronological[index].Close).ToArray();
        var volumes = indexes.Select(index => (decimal)chronological[index].Volume).ToArray();
        var (axisMin, axisMax) = PaddedScale(closes.Min(), closes.Max(), false);
        var (volumeMin, volumeMax) = PaddedScale(volumes.Min(), volumes.Max(), true);
        var plotWidth = PlotRight - PlotLeft;
        var plotHeight = PriceBottom - PriceTop;
        var volumeHeight = VolumePlotBottom - VolumePlotTop;
        var points = indexes.Select((index, position) =>
        {
            var bar = chronological[index];
            var x = X(position, indexes.Length, plotWidth);
            var y = Map(bar.Close, axisMin, axisMax, PriceTop, plotHeight);
            return (X: x, Y: y, Bar: bar, Position: position);
        }).ToArray();

        var line = string.Join(" ", points.Select(point => Point(point.X, point.Y)));
        var area = line
            + " "
            + Point(points[^1].X, PriceBottom)
            + " "
            + Point(points[0].X, PriceBottom);
        var ticks = new[] { 0m, 0.5m, 1m }
            .Select(fraction =>
            {
                var y = PriceTop + (fraction * plotHeight);
                var value = axisMax - (fraction * (axisMax - axisMin));
                return new AxisTick(y, value.ToString("N2"));
            })
            .ToArray();
        var volumeTicks = new[]
        {
            new AxisTick(VolumePlotTop, volumeMax.ToString("N0")),
            new AxisTick(VolumePlotBottom, volumeMin.ToString("N0")),
        };
        var dateSlots = DateSlots(chronological, indexes, points.Select(point => point.X).ToArray());
        var slot = indexes.Length <= 1 ? 12m : plotWidth / (indexes.Length - 1);
        var barWidth = Math.Max(1.5m, slot * 0.62m);
        var volume = points.Select(point =>
        {
            var top = Map(point.Bar.Volume, volumeMin, volumeMax, VolumePlotTop, volumeHeight);
            var height = Math.Max(0m, VolumePlotBottom - top);
            return new VolumeBar(point.X - (barWidth / 2m), VolumePlotBottom - height, barWidth, height);
        }).ToArray();
        var probes = points.Select(point =>
        {
            var change = "—";
            var rise = false;
            if (point.Position > 0)
            {
                var previous = points[point.Position - 1].Bar.Close;
                if (previous != 0)
                {
                    var percent = (point.Bar.Close - previous) / previous * 100m;
                    rise = percent > 0;
                    change = percent.ToString("+0.00;-0.00;0.00") + "%";
                }
            }

            return new ChartProbe(
                point.X,
                point.Y,
                point.Bar.SessionDate.ToString("yyyy-MM-dd"),
                point.Bar.Open.ToString("N2"),
                point.Bar.High.ToString("N2"),
                point.Bar.Low.ToString("N2"),
                point.Bar.Close.ToString("N2"),
                point.Bar.Volume.ToString("N0"),
                change,
                rise);
        }).ToArray();

        return new PriceChart(
            line,
            area,
            PlotLeft,
            PlotRight,
            PriceTop,
            PriceBottom,
            points[^1].X,
            points[^1].Y,
            ticks,
            volumeTicks,
            dateSlots,
            volume,
            probes);
    }

    private static (decimal Min, decimal Max) PaddedScale(decimal min, decimal max, bool clampAtZero)
    {
        var span = max - min;
        if (span == 0)
        {
            span = max == 0 ? 1m : Math.Abs(max) * 0.04m;
        }

        var axisMin = min - (span * 0.18m);
        var axisMax = max + (span * 0.08m);
        if (clampAtZero && axisMin < 0)
        {
            axisMin = 0;
        }

        return (axisMin, axisMax);
    }

    private static decimal Map(decimal value, decimal axisMin, decimal axisMax, decimal top, decimal height)
    {
        var span = axisMax - axisMin;
        if (span == 0)
        {
            span = 1;
        }

        return top + ((axisMax - value) / span * height);
    }

    private static decimal X(int position, int count, decimal plotWidth)
    {
        if (count <= 1)
        {
            return PlotLeft + (plotWidth / 2m);
        }

        return PlotLeft + (plotWidth * position / (count - 1));
    }

    private static DateTick[] DateSlots(IReadOnlyList<MarketBarItem> bars, int[] indexes, decimal[] xs)
    {
        var marks = bars.Count == 1
            ? new[] { (Index: 0, Anchor: "middle") }
            : new[]
            {
                (Index: 0, Anchor: "start"),
                (Index: bars.Count / 2, Anchor: "middle"),
                (Index: bars.Count - 1, Anchor: "end"),
            };

        return marks
            .GroupBy(mark => mark.Index)
            .Select(group => group.First())
            .Select(mark =>
            {
                var position = Array.IndexOf(indexes, NearestSample(indexes, mark.Index));
                if (position < 0)
                {
                    position = 0;
                }

                return new DateTick(xs[position], bars[mark.Index].SessionDate.ToString("yyyy-MM-dd"), mark.Anchor);
            })
            .ToArray();
    }

    private static int[] SampleIndexes(int count, int maxPoints)
    {
        if (count <= maxPoints)
        {
            return Enumerable.Range(0, count).ToArray();
        }

        var indexes = new int[maxPoints];
        var step = (count - 1) / (decimal)(maxPoints - 1);
        for (var position = 0; position < maxPoints; position++)
        {
            indexes[position] = (int)Math.Round(position * step);
        }

        indexes[^1] = count - 1;
        return indexes;
    }

    private static int NearestSample(int[] indexes, int index)
    {
        var nearest = indexes[0];
        var distance = Math.Abs(index - nearest);
        foreach (var candidate in indexes)
        {
            var next = Math.Abs(index - candidate);
            if (next < distance)
            {
                nearest = candidate;
                distance = next;
            }
        }

        return nearest;
    }

    private static string Point(decimal x, decimal y)
    {
        return FormattableString.Invariant($"{x:0.##},{y:0.##}");
    }
}
