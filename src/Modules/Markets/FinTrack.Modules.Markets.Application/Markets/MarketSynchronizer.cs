using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.Extensions.Logging;

namespace FinTrack.Modules.Markets.Application.Markets;

internal sealed class MarketSynchronizer : IMarketSynchronizer
{
    private readonly IMarketStore _store;
    private readonly IMarketDataSource _source;
    private readonly ISymbolCatalogSource _catalogSource;
    private readonly IMarketSyncSettings _settings;
    private readonly IMarketSyncStatus _status;
    private readonly ILogger<MarketSynchronizer> _logger;

    public MarketSynchronizer(
        IMarketStore store,
        IMarketDataSource source,
        ISymbolCatalogSource catalogSource,
        IMarketSyncSettings settings,
        IMarketSyncStatus status,
        ILogger<MarketSynchronizer> logger)
    {
        _store = store;
        _source = source;
        _catalogSource = catalogSource;
        _settings = settings;
        _status = status;
        _logger = logger;
    }

    public async Task IntegrateSymbolsAsync(CancellationToken cancellationToken)
    {
        _status.MarkRunning();
        var runId = DateTimeOffset.UtcNow.Ticks;
        var integrated = 0;
        var failedPages = new List<string>();

        try
        {
            await foreach (var page in _catalogSource.ReadPagesAsync(cancellationToken))
            {
                await _store.UpsertCatalogAsync(page, runId, cancellationToken);
                integrated += page.Count;
                _status.ReportProgress(integrated);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Integracja symboli przerwana po {Count}", integrated);
            failedPages.Add(SanitizeSyncError(exception.Message));
        }

        if (integrated > 0 && failedPages.Count == 0)
        {
            await _store.DeactivateMissingAsync(runId, cancellationToken);
        }

        var error = failedPages.Count == 0
            ? integrated == 0 ? "Yahoo nie zwróciło symboli." : null
            // Przy częściowym sukcesie nie straszymy UI surowym błędem Yahoo.
            : integrated > 0
                ? null
                : string.Join(" ", failedPages);
        _status.MarkFinished(error);
        _logger.LogInformation("Integracja symboli zakończona: {Count}", integrated);
    }

    private static string SanitizeSyncError(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Błąd integracji Yahoo.";
        }

        var text = message.Trim();
        if (text.Contains('<') || text.Contains("DOCTYPE", StringComparison.OrdinalIgnoreCase))
        {
            return "Yahoo nie odpowiedziało (timeout/brama). Spróbuj ponownie później.";
        }

        return text.Length <= 220 ? text : text[..220];
    }

    public async Task EnsureShowcaseAsync(CancellationToken cancellationToken)
    {
        foreach (var symbol in PopularSymbols.Showcase)
        {
            try
            {
                await EnsureListingFromQuoteAsync(symbol, cancellationToken);
                await LoadPricesAsync(symbol, cancellationToken);
                _logger.LogInformation("Przygotowano symbol pokazowy {Symbol}", symbol);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Nie udało się przygotować symbolu pokazowego {Symbol}", symbol);
            }
        }
    }

    public async Task LoadProfileAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var quote = await _source.GetQuoteAsync(listing.Symbol, cancellationToken);
        listing.UpdateQuote(
            quote.Name,
            quote.Exchange,
            quote.Currency,
            quote.LastPrice,
            quote.PreviousClose,
            quote.MarketCap,
            quote.TrailingPe,
            quote.WeekHigh,
            quote.WeekLow,
            quote.Volume,
            quote.DividendYield);
        listing.MarkProfileLoaded();
        await _store.SaveChangesAsync(cancellationToken);
    }

    public async Task LoadPricesAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var quote = await _source.GetQuoteAsync(listing.Symbol, cancellationToken);
        listing.UpdateQuote(
            quote.Name,
            quote.Exchange,
            quote.Currency,
            quote.LastPrice,
            quote.PreviousClose,
            quote.MarketCap,
            quote.TrailingPe,
            quote.WeekHigh,
            quote.WeekLow,
            quote.Volume,
            quote.DividendYield);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var latest = await _store.GetLatestSessionAsync(listing.Id, cancellationToken);
        var historyStart = today.AddYears(-Math.Max(_settings.HistoryYears, 1));
        var from = latest is null
            ? historyStart
            : latest.Value.AddDays(-5) < historyStart ? historyStart : latest.Value.AddDays(-5);

        if (latest is null || latest.Value < LastWeekday(today))
        {
            var candles = await _source.GetDailyCandlesAsync(listing.Symbol, from, today, cancellationToken);
            var bars = candles
                .Select(candle => DailyBar.Create(
                    listing.Id,
                    candle.SessionDate,
                    candle.Open,
                    candle.High,
                    candle.Low,
                    candle.Close,
                    candle.AdjustedClose,
                    candle.Volume))
                .ToArray();
            await _store.UpsertBarsAsync(listing.Id, bars, cancellationToken);
            _logger.LogInformation("Zapisano {Count} świec dla {Symbol}", bars.Length, listing.Symbol);
        }

        listing.MarkProfileLoaded();
        listing.MarkPricesLoaded();
        await _store.SaveChangesAsync(cancellationToken);
    }

    public async Task<DateOnly?> LoadEarlierPricesAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var oldest = await _store.GetOldestSessionAsync(listing.Id, cancellationToken);
        if (oldest is null)
        {
            await LoadPricesAsync(symbol, cancellationToken);
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (oldest.Value <= today.AddYears(-30))
        {
            throw new InvalidOperationException("To już najstarszy zakres notowań.");
        }

        var from = oldest.Value.AddYears(-1);
        var candles = await _source.GetDailyCandlesAsync(listing.Symbol, from, oldest.Value, cancellationToken);
        var older = candles.Where(candle => candle.SessionDate < oldest.Value).ToArray();
        if (older.Length == 0)
        {
            throw new InvalidOperationException("Yahoo nie zwróciło starszych sesji.");
        }

        var bars = older
            .Select(candle => DailyBar.Create(
                listing.Id,
                candle.SessionDate,
                candle.Open,
                candle.High,
                candle.Low,
                candle.Close,
                candle.AdjustedClose,
                candle.Volume))
            .ToArray();
        await _store.UpsertBarsAsync(listing.Id, bars, cancellationToken);
        listing.MarkPricesLoaded();
        await _store.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Zapisano {Count} wcześniejszych świec dla {Symbol}", bars.Length, listing.Symbol);
        return bars.Min(bar => bar.SessionDate);
    }

    public async Task LoadDividendsAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddYears(-15);
        var events = await _source.GetDividendsAsync(listing.Symbol, from, today, cancellationToken);
        var payments = events
            .Select(item => DividendPayment.Create(listing.Id, item.ExDate, item.Amount))
            .ToArray();
        await _store.ReplaceDividendsAsync(listing.Id, payments, cancellationToken);
        listing.MarkDividendsLoaded();
        await _store.SaveChangesAsync(cancellationToken);

        var historyFrom = payments.Length == 0
            ? from
            : payments.Min(payment => payment.ExDate).AddMonths(-1);
        if (historyFrom < from)
        {
            historyFrom = from;
        }

        await EnsurePriceHistoryFromAsync(listing, historyFrom, cancellationToken);
    }

    public async Task EnsureDividendPriceHistoryAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddYears(-15);
        var oldestDividend = await _store.GetOldestDividendExDateAsync(listing.Id, cancellationToken);
        var historyFrom = oldestDividend is DateOnly exDate ? exDate.AddMonths(-1) : from;
        if (historyFrom < from)
        {
            historyFrom = from;
        }

        await EnsurePriceHistoryFromAsync(listing, historyFrom, cancellationToken);
    }

    public async Task<SessionClose?> ResolveCloseOnDateAsync(
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        await EnsureListingFromQuoteAsync(symbol, cancellationToken);
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var historyFrom = date.AddMonths(-1);
        await EnsurePriceHistoryFromAsync(listing, historyFrom, cancellationToken);

        var close = await _store.GetCloseOnOrBeforeAsync(listing.Id, date, cancellationToken);
        if (close is null)
        {
            return null;
        }

        return new SessionClose(listing.Symbol, close.Value.SessionDate, close.Value.Close);
    }

    public async Task LoadSplitsAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var events = await _source.GetSplitsAsync(listing.Symbol, today.AddYears(-20), today, cancellationToken);
        var splits = events
            .Select(item => ShareSplit.Create(listing.Id, item.SplitDate, item.BeforeSplit, item.AfterSplit))
            .ToArray();
        await _store.ReplaceSplitsAsync(listing.Id, splits, cancellationToken);
        listing.MarkSplitsLoaded();
        await _store.SaveChangesAsync(cancellationToken);
    }

    public async Task LoadFinancialsAsync(string symbol, CancellationToken cancellationToken)
    {
        var listing = await RequireListingAsync(symbol, cancellationToken);
        var events = await _source.GetAnnualIncomeAsync(listing.Symbol, cancellationToken);
        var facts = events
            .Select(item => FinancialFact.Create(listing.Id, "Income", item.Line, item.PeriodEnd, item.Amount, item.Currency))
            .ToArray();
        await _store.ReplaceFinancialsAsync(listing.Id, facts, cancellationToken);
        listing.MarkFinancialsLoaded();
        await _store.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsurePriceHistoryFromAsync(Listing listing, DateOnly from, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var oldest = await _store.GetOldestSessionAsync(listing.Id, cancellationToken);
        var latest = await _store.GetLatestSessionAsync(listing.Id, cancellationToken);

        if (oldest is null)
        {
            var candles = await _source.GetDailyCandlesAsync(listing.Symbol, from, today, cancellationToken);
            var bars = candles
                .Select(candle => DailyBar.Create(
                    listing.Id,
                    candle.SessionDate,
                    candle.Open,
                    candle.High,
                    candle.Low,
                    candle.Close,
                    candle.AdjustedClose,
                    candle.Volume))
                .ToArray();
            await _store.UpsertBarsAsync(listing.Id, bars, cancellationToken);
            listing.MarkPricesLoaded();
            await _store.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Zapisano {Count} sesji pod dywidendy dla {Symbol} (od {From})",
                bars.Length,
                listing.Symbol,
                from);
            return;
        }

        if (oldest.Value > from)
        {
            var cursor = oldest.Value;
            while (cursor > from)
            {
                var chunkFrom = cursor.AddYears(-1);
                if (chunkFrom < from)
                {
                    chunkFrom = from;
                }

                var candles = await _source.GetDailyCandlesAsync(listing.Symbol, chunkFrom, cursor, cancellationToken);
                var older = candles.Where(candle => candle.SessionDate < cursor).ToArray();
                if (older.Length == 0)
                {
                    break;
                }

                var bars = older
                    .Select(candle => DailyBar.Create(
                        listing.Id,
                        candle.SessionDate,
                        candle.Open,
                        candle.High,
                        candle.Low,
                        candle.Close,
                        candle.AdjustedClose,
                        candle.Volume))
                    .ToArray();
                await _store.UpsertBarsAsync(listing.Id, bars, cancellationToken);
                cursor = bars.Min(bar => bar.SessionDate);
                _logger.LogInformation(
                    "Dociągnięto {Count} wcześniejszych sesji dla {Symbol} do {Cursor}",
                    bars.Length,
                    listing.Symbol,
                    cursor);
            }

            listing.MarkPricesLoaded();
            await _store.SaveChangesAsync(cancellationToken);
        }

        if (latest is null || latest.Value < LastWeekday(today))
        {
            var refreshFrom = latest?.AddDays(-5) ?? from;
            var candles = await _source.GetDailyCandlesAsync(listing.Symbol, refreshFrom, today, cancellationToken);
            var bars = candles
                .Select(candle => DailyBar.Create(
                    listing.Id,
                    candle.SessionDate,
                    candle.Open,
                    candle.High,
                    candle.Low,
                    candle.Close,
                    candle.AdjustedClose,
                    candle.Volume))
                .ToArray();
            await _store.UpsertBarsAsync(listing.Id, bars, cancellationToken);
            listing.MarkPricesLoaded();
            await _store.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task EnsureListingFromQuoteAsync(string symbol, CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var existing = await _store.FindBySymbolAsync(normalized, cancellationToken);
        if (existing is not null)
        {
            return;
        }

        var quote = await _source.GetQuoteAsync(normalized, cancellationToken);
        var listing = Listing.Create(
            normalized,
            string.IsNullOrWhiteSpace(quote.Name) ? normalized : quote.Name,
            quote.Exchange ?? "",
            quote.Currency ?? "",
            quote.LastPrice,
            quote.PreviousClose);
        await _store.AddAsync(listing, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
    }

    private async Task<Listing> RequireListingAsync(string symbol, CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var listing = await _store.FindBySymbolAsync(normalized, cancellationToken);
        if (listing is null)
        {
            throw new InvalidOperationException($"Symbolu {normalized} nie ma w katalogu.");
        }

        return listing;
    }

    private static DateOnly LastWeekday(DateOnly date)
    {
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            date = date.AddDays(-1);
        }

        return date;
    }
}
