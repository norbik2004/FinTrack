using FinTrack.Modules.Portfolio.Application.Portfolio;
using FinTrack.Modules.Portfolio.Core.Exceptions;
using FinTrack.Modules.Portfolio.Core.Trades;
using FinTrack.Modules.Portfolio.Core.Watchlists;
using FinTrack.Modules.Portfolio.Infrastructure.EF;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Modules.Portfolio.Infrastructure.Portfolio;

internal sealed class PortfolioService : IPortfolioService, IPortfolioSummaryReader
{
    private const int PageSize = 20;
    private readonly PortfolioDbContext _db;
    private readonly ISymbolQuoteProvider _quotes;

    public PortfolioService(PortfolioDbContext db, ISymbolQuoteProvider quotes)
    {
        _db = db;
        _quotes = quotes;
    }

    public async Task<PortfolioOverview> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var trades = await _db.Trades.AsNoTracking().ToListAsync(cancellationToken);
        var positions = HoldingCalculator.BuildPositions(trades, strict: false);
        var open = positions.Values.Where(position => position.Quantity > 0).ToArray();
        var quoteMap = await _quotes.GetQuotesAsync(open.Select(position => position.Symbol), cancellationToken);

        var holdings = open
            .Select(position => ToHoldingRow(position, quoteMap))
            .OrderByDescending(row => row.MarketValue ?? row.CostBasis)
            .ThenBy(row => row.Symbol)
            .ToArray();

        return Summarize(holdings, positions.Values);
    }

    public async Task<TradesPage> GetTradesAsync(string? symbol, int page, CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(symbol) ? null : symbol.Trim().ToUpperInvariant();
        var query = _db.Trades.AsNoTracking().AsQueryable();
        if (normalized is not null)
        {
            query = query.Where(trade => trade.Symbol == normalized);
        }

        var total = await query.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var current = Math.Clamp(page < 1 ? 1 : page, 1, pageCount);

        var allForTotals = await query.ToListAsync(cancellationToken);
        var buyVolume = allForTotals
            .Where(trade => trade.Side == TradeSide.Buy)
            .Sum(trade => trade.Quantity * trade.UnitPrice + trade.Fee);
        var sellVolume = allForTotals
            .Where(trade => trade.Side == TradeSide.Sell)
            .Sum(trade => trade.Quantity * trade.UnitPrice - trade.Fee);

        var trades = allForTotals
            .OrderByDescending(trade => trade.TradedAt)
            .ThenByDescending(trade => trade.CreatedAtUtc)
            .Skip((current - 1) * PageSize)
            .Take(PageSize)
            .Select(ToTradeRow)
            .ToArray();

        return new TradesPage(
            normalized,
            current,
            pageCount,
            total,
            buyVolume,
            sellVolume,
            trades,
            TradeCashflowChartBuilder.Build(allForTotals));
    }

    public async Task<IReadOnlyList<TradeRow>> GetAllTradesAsync(string? symbol, CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(symbol) ? null : symbol.Trim().ToUpperInvariant();
        var query = _db.Trades.AsNoTracking().AsQueryable();
        if (normalized is not null)
        {
            query = query.Where(trade => trade.Symbol == normalized);
        }

        var trades = await query.ToListAsync(cancellationToken);
        return trades
            .OrderByDescending(trade => trade.TradedAt)
            .ThenByDescending(trade => trade.CreatedAtUtc)
            .Select(ToTradeRow)
            .ToArray();
    }

    public async Task AddTradeAsync(
        string symbol,
        TradeSide side,
        decimal quantity,
        decimal unitPrice,
        decimal fee,
        DateTimeOffset tradedAt,
        string? note,
        CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        if (quantity <= 0)
        {
            throw new PortfolioException("Ilość musi być większa od zera.");
        }

        if (unitPrice <= 0)
        {
            throw new PortfolioException("Cena musi być większa od zera — poczekaj na zaciągnięcie ceny z daty albo wpisz ją ręcznie.");
        }

        if (fee < 0)
        {
            throw new PortfolioException("Prowizja nie może być ujemna.");
        }

        var trade = Trade.Create(normalized, side, quantity, unitPrice, fee, tradedAt, note);
        var existing = await _db.Trades.AsNoTracking().ToListAsync(cancellationToken);
        HoldingCalculator.EnsureCanAdd(existing, trade);

        _db.Trades.Add(trade);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteTradeAsync(Guid id, CancellationToken cancellationToken)
    {
        var trade = await _db.Trades.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (trade is null)
        {
            throw new PortfolioException("Nie znaleziono transakcji.");
        }

        _db.Trades.Remove(trade);

        var remaining = await _db.Trades
            .AsNoTracking()
            .Where(item => item.Id != id)
            .ToListAsync(cancellationToken);

        try
        {
            _ = HoldingCalculator.BuildPositions(remaining);
        }
        catch (PortfolioException)
        {
            throw new PortfolioException(
                "Usunięcie tej transakcji sprawiłoby, że historia sprzedaży przekroczy zakupy.");
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<WatchlistPage> GetWatchlistAsync(CancellationToken cancellationToken)
    {
        var items = (await _db.WatchlistItems
            .AsNoTracking()
            .ToListAsync(cancellationToken))
            .OrderByDescending(item => item.AddedAtUtc)
            .ToList();

        var quotes = await _quotes.GetQuotesAsync(items.Select(item => item.Symbol), cancellationToken);
        var rows = items.Select(item =>
        {
            quotes.TryGetValue(item.Symbol, out var quote);
            decimal? change = null;
            if (quote?.LastPrice is decimal last && quote.PreviousClose is decimal previous && previous != 0)
            {
                change = (last - previous) / previous * 100m;
            }

            return new WatchlistRow(
                item.Id,
                item.Symbol,
                quote?.Name ?? item.Name,
                quote?.LastPrice,
                change,
                quote?.Currency ?? "");
        }).ToArray();

        return new WatchlistPage(rows);
    }

    public async Task<IReadOnlyList<SymbolSuggestionItem>> GetWatchlistSuggestionsAsync(
        CancellationToken cancellationToken)
    {
        var items = (await _db.WatchlistItems
            .AsNoTracking()
            .ToListAsync(cancellationToken))
            .OrderByDescending(item => item.AddedAtUtc)
            .Select(item => new SymbolSuggestionItem(item.Symbol, item.Name))
            .ToArray();

        return items;
    }

    public async Task AddWatchlistAsync(string symbol, string? name, CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var exists = await _db.WatchlistItems.AnyAsync(item => item.Symbol == normalized, cancellationToken);
        if (exists)
        {
            throw new PortfolioException($"Symbol {normalized} jest już na watchliście.");
        }

        var quotes = await _quotes.GetQuotesAsync([normalized], cancellationToken);
        quotes.TryGetValue(normalized, out var quote);
        var item = WatchlistItem.Create(normalized, string.IsNullOrWhiteSpace(name) ? quote?.Name : name);
        _db.WatchlistItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveWatchlistAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await _db.WatchlistItems.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (item is null)
        {
            throw new PortfolioException("Nie znaleziono pozycji na watchliście.");
        }

        _db.WatchlistItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PortfolioSummary> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var overview = await GetOverviewAsync(cancellationToken);
        var watchlist = await GetWatchlistAsync(cancellationToken);

        return new PortfolioSummary(
            overview.CostBasis,
            overview.MarketValue,
            overview.UnrealizedPl,
            overview.UnrealizedPlPercent,
            overview.PositionCount,
            watchlist.Items.Count,
            overview.Holdings
                .Take(4)
                .Select(row => new PortfolioSummaryItem(
                    row.Symbol,
                    row.Name,
                    row.LastPrice,
                    row.UnrealizedPlPercent,
                    row.MarketValue,
                    row.UnrealizedPlPercent))
                .ToArray(),
            watchlist.Items
                .Take(4)
                .Select(row => new PortfolioSummaryItem(
                    row.Symbol,
                    row.Name,
                    row.LastPrice,
                    row.ChangePercent,
                    null,
                    row.ChangePercent))
                .ToArray());
    }

    private static PortfolioOverview Summarize(
        IReadOnlyList<HoldingRow> holdings,
        IEnumerable<PositionState> allPositions)
    {
        var cost = holdings.Sum(row => row.CostBasis);
        var marketValues = holdings.Select(row => row.MarketValue).ToArray();
        decimal? market = marketValues.Any(value => value is null)
            ? (marketValues.Any(value => value is not null)
                ? marketValues.Where(value => value is not null).Sum()
                : null)
            : marketValues.Sum();

        decimal? pl = null;
        decimal? plPercent = null;
        if (market is decimal marketValue)
        {
            pl = marketValue - cost;
            plPercent = cost == 0 ? null : pl / cost * 100m;
        }

        return new PortfolioOverview(
            cost,
            market,
            pl,
            plPercent,
            allPositions.Sum(position => position.InvestedCash),
            allPositions.Sum(position => position.ProceedsCash),
            holdings.Count,
            holdings);
    }

    private static HoldingRow ToHoldingRow(
        PositionState position,
        IReadOnlyDictionary<string, SymbolQuote> quotes)
    {
        quotes.TryGetValue(position.Symbol, out var quote);
        decimal? marketValue = quote?.LastPrice is decimal price ? price * position.Quantity : null;
        decimal? pl = marketValue is decimal value ? value - position.CostBasis : null;
        decimal? plPercent = pl is decimal gain && position.CostBasis != 0
            ? gain / position.CostBasis * 100m
            : null;

        return new HoldingRow(
            position.Symbol,
            quote?.Name ?? position.Symbol,
            position.Quantity,
            position.AverageCost,
            position.CostBasis,
            quote?.LastPrice,
            marketValue,
            pl,
            plPercent,
            quote?.Currency ?? "");
    }

    private static TradeRow ToTradeRow(Trade trade)
    {
        var notional = trade.Side == TradeSide.Buy
            ? trade.Quantity * trade.UnitPrice + trade.Fee
            : trade.Quantity * trade.UnitPrice - trade.Fee;

        return new TradeRow(
            trade.Id,
            trade.Symbol,
            trade.Side,
            trade.Quantity,
            trade.UnitPrice,
            trade.Fee,
            notional,
            trade.TradedAt,
            trade.Note);
    }
}
