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
            failedPages.Add(exception.Message);
        }

        if (integrated > 0 && failedPages.Count == 0)
        {
            await _store.DeactivateMissingAsync(runId, cancellationToken);
        }

        var error = failedPages.Count == 0
            ? integrated == 0 ? "Yahoo nie zwróciło symboli." : null
            : string.Join(" ", failedPages);
        _status.MarkFinished(error);
        _logger.LogInformation("Integracja symboli zakończona: {Count}", integrated);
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
        var events = await _source.GetDividendsAsync(listing.Symbol, today.AddYears(-15), today, cancellationToken);
        var payments = events
            .Select(item => DividendPayment.Create(listing.Id, item.ExDate, item.Amount))
            .ToArray();
        await _store.ReplaceDividendsAsync(listing.Id, payments, cancellationToken);
        listing.MarkDividendsLoaded();
        await _store.SaveChangesAsync(cancellationToken);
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
