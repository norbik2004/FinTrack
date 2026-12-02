using System.Globalization;
using FinTrack.Modules.Portfolio.Core.Trades;

namespace FinTrack.Modules.Portfolio.Application.Portfolio;

public static class TradeCashflowChartBuilder
{
    public const decimal Width = 760m;
    public const decimal Height = 268m;
    private const decimal PlotLeft = 72m;
    private const decimal PlotRight = 744m;
    private const decimal PlotTop = 16m;
    private const decimal PlotBottom = 228m;
    private const int MaxPoints = 320;

    public static TradeCashflowChart? Build(IReadOnlyList<Trade> trades)
    {
        if (trades.Count == 0)
        {
            return null;
        }

        var chronological = trades
            .OrderBy(trade => trade.TradedAt)
            .ThenBy(trade => trade.CreatedAtUtc)
            .ToArray();

        var balances = new decimal[chronological.Length];
        var running = 0m;
        for (var index = 0; index < chronological.Length; index++)
        {
            var trade = chronological[index];
            var delta = trade.Side == TradeSide.Buy
                ? -((trade.Quantity * trade.UnitPrice) + trade.Fee)
                : (trade.Quantity * trade.UnitPrice) - trade.Fee;
            running += delta;
            balances[index] = running;
        }

        var indexes = SampleIndexes(chronological.Length, MaxPoints);
        var sampledBalances = indexes.Select(index => balances[index]).ToArray();
        var (axisMin, axisMax) = PaddedScale(sampledBalances.Min(), sampledBalances.Max());
        var plotWidth = PlotRight - PlotLeft;
        var plotHeight = PlotBottom - PlotTop;

        var points = indexes.Select((sourceIndex, position) =>
        {
            var trade = chronological[sourceIndex];
            var balance = balances[sourceIndex];
            var x = X(position, indexes.Length, plotWidth);
            var y = Map(balance, axisMin, axisMax, PlotTop, plotHeight);
            return new Point(x, y, trade, balance);
        }).ToArray();

        var line = string.Join(" ", points.Select(point => FormatPoint(point.X, point.Y)));
        var areaBaseline = Map(0m, axisMin, axisMax, PlotTop, plotHeight);
        areaBaseline = Math.Clamp(areaBaseline, PlotTop, PlotBottom);
        var area = line
            + " "
            + FormatPoint(points[^1].X, areaBaseline)
            + " "
            + FormatPoint(points[0].X, areaBaseline);

        var ticks = new[] { 0m, 0.5m, 1m }
            .Select(fraction =>
            {
                var y = PlotTop + (fraction * plotHeight);
                var value = axisMax - (fraction * (axisMax - axisMin));
                return new TradeChartAxisTick(y, value.ToString("N0", CultureInfo.CurrentCulture));
            })
            .ToArray();

        var showZero = axisMin < 0 && axisMax > 0;
        var zeroY = Map(0m, axisMin, axisMax, PlotTop, plotHeight);
        var dates = DateSlots(chronological, indexes, points.Select(point => point.X).ToArray());
        var markers = points
            .Select(point => new TradeChartMarker(point.X, point.Y, point.Trade.Side == TradeSide.Buy))
            .ToArray();
        var probes = points.Select(point =>
        {
            var notional = point.Trade.Quantity * point.Trade.UnitPrice;
            var isBuy = point.Trade.Side == TradeSide.Buy;
            return new TradeChartProbe(
                point.X,
                point.Y,
                point.Trade.TradedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                point.Trade.Symbol,
                isBuy ? "Kupno" : "Sprzedaż",
                point.Trade.Quantity.ToString("0.####", CultureInfo.InvariantCulture),
                point.Trade.UnitPrice.ToString("N4", CultureInfo.CurrentCulture),
                (isBuy ? -notional - point.Trade.Fee : notional - point.Trade.Fee)
                    .ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture),
                point.Balance.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture),
                isBuy,
                point.Balance >= 0);
        }).ToArray();

        return new TradeCashflowChart(
            line,
            area,
            PlotLeft,
            PlotRight,
            PlotTop,
            PlotBottom,
            zeroY,
            showZero,
            points[^1].X,
            points[^1].Y,
            ticks,
            dates,
            markers,
            probes);
    }

    private static (decimal Min, decimal Max) PaddedScale(decimal min, decimal max)
    {
        var span = max - min;
        if (span == 0)
        {
            span = max == 0 ? 1m : Math.Abs(max) * 0.2m;
            if (span == 0)
            {
                span = 1m;
            }
        }

        var axisMin = min - (span * 0.18m);
        var axisMax = max + (span * 0.12m);
        if (min >= 0 && axisMin > 0)
        {
            axisMin = Math.Min(axisMin, 0);
        }

        if (max <= 0 && axisMax < 0)
        {
            axisMax = Math.Max(axisMax, 0);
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

    private static TradeChartDateTick[] DateSlots(IReadOnlyList<Trade> trades, int[] indexes, decimal[] xs)
    {
        var marks = trades.Count == 1
            ? new[] { (Index: 0, Anchor: "start") }
            : new[]
            {
                (Index: 0, Anchor: "start"),
                (Index: trades.Count / 2, Anchor: "middle"),
                (Index: trades.Count - 1, Anchor: "end"),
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

                return new TradeChartDateTick(
                    xs[position],
                    trades[mark.Index].TradedAt.ToLocalTime().ToString("yyyy-MM-dd"),
                    mark.Anchor);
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

    private static string FormatPoint(decimal x, decimal y) =>
        FormattableString.Invariant($"{x:0.##},{y:0.##}");

    private sealed record Point(decimal X, decimal Y, Trade Trade, decimal Balance);
}
