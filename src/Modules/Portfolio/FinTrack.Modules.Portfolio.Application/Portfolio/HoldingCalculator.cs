using FinTrack.Modules.Portfolio.Core.Exceptions;
using FinTrack.Modules.Portfolio.Core.Trades;

namespace FinTrack.Modules.Portfolio.Application.Portfolio;

internal static class HoldingCalculator
{
    public static IReadOnlyDictionary<string, PositionState> BuildPositions(
        IEnumerable<Trade> trades,
        bool strict = true)
    {
        var positions = new Dictionary<string, PositionState>(StringComparer.OrdinalIgnoreCase);

        foreach (var trade in trades.OrderBy(item => item.TradedAt).ThenBy(item => item.CreatedAtUtc))
        {
            if (!positions.TryGetValue(trade.Symbol, out var state))
            {
                state = new PositionState(trade.Symbol);
                positions[trade.Symbol] = state;
            }

            state.Apply(trade, strict);
        }

        return positions;
    }

    public static decimal GetOpenQuantity(IEnumerable<Trade> trades, string symbol)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var positions = BuildPositions(trades.Where(trade => trade.Symbol == normalized), strict: false);
        return positions.TryGetValue(normalized, out var state) ? state.Quantity : 0m;
    }

    public static decimal GetOpenQuantityAsOf(
        IEnumerable<Trade> trades,
        string symbol,
        DateTimeOffset tradedAt,
        DateTimeOffset createdAtUtc)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var prior = trades.Where(trade =>
            trade.Symbol == normalized
            && (trade.TradedAt < tradedAt
                || (trade.TradedAt == tradedAt && trade.CreatedAtUtc < createdAtUtc)));
        return GetOpenQuantity(prior, normalized);
    }

    public static void EnsureCanAdd(IEnumerable<Trade> existing, Trade proposed)
    {
        if (proposed.Side != TradeSide.Sell)
        {
            return;
        }

        try
        {
            BuildPositions(existing.Append(proposed), strict: true);
        }
        catch (PortfolioException)
        {
            var available = GetOpenQuantityAsOf(
                existing,
                proposed.Symbol,
                proposed.TradedAt,
                proposed.CreatedAtUtc);
            throw new PortfolioException(
                $"Nie możesz sprzedać {proposed.Quantity:0.####} szt. {proposed.Symbol} " +
                $"w dniu {proposed.TradedAt.ToLocalTime():yyyy-MM-dd} — dostępne wtedy: {available:0.####}.");
        }
    }
}

internal sealed class PositionState
{
    public PositionState(string symbol)
    {
        Symbol = symbol;
    }

    public string Symbol { get; }

    public decimal Quantity { get; private set; }

    public decimal AverageCost { get; private set; }

    public decimal CostBasis => Quantity * AverageCost;

    public decimal InvestedCash { get; private set; }

    public decimal ProceedsCash { get; private set; }

    public void Apply(Trade trade, bool strict = true)
    {
        if (trade.Side == TradeSide.Buy)
        {
            var newCost = CostBasis + (trade.Quantity * trade.UnitPrice) + trade.Fee;
            Quantity += trade.Quantity;
            AverageCost = Quantity == 0 ? 0 : newCost / Quantity;
            InvestedCash += (trade.Quantity * trade.UnitPrice) + trade.Fee;
            return;
        }

        if (trade.Quantity > Quantity)
        {
            if (strict)
            {
                throw new PortfolioException(
                    $"Historyczna sprzedaż {trade.Symbol} przekracza posiadaną ilość.");
            }

            // Przy odczycie nie walimy całego portfela — sprzedajemy tylko to, co było.
            if (Quantity <= 0)
            {
                return;
            }

            ProceedsCash += (Quantity * trade.UnitPrice) - trade.Fee;
            Quantity = 0;
            AverageCost = 0;
            return;
        }

        Quantity -= trade.Quantity;
        ProceedsCash += (trade.Quantity * trade.UnitPrice) - trade.Fee;
        if (Quantity == 0)
        {
            AverageCost = 0;
        }
    }
}
