namespace FinTrack.Modules.Markets.Core.Listings;

public sealed class Listing
{
    private Listing()
    {
        Symbol = "";
        Name = "";
        Exchange = "";
        Currency = "";
    }

    public Guid Id { get; private set; }

    public string Symbol { get; private set; }

    public string Name { get; private set; }

    public string Exchange { get; private set; }

    public string Currency { get; private set; }

    public string QuoteType { get; private set; } = "";

    public bool IsActive { get; private set; } = true;

    public long CatalogRunId { get; private set; }

    public decimal? LastPrice { get; private set; }

    public decimal? PreviousClose { get; private set; }

    public decimal? MarketCap { get; private set; }

    public decimal? TrailingPe { get; private set; }

    public decimal? WeekHigh { get; private set; }

    public decimal? WeekLow { get; private set; }

    public long? Volume { get; private set; }

    public decimal? DividendYield { get; private set; }

    public DateTimeOffset? ProfileLoadedAtUtc { get; private set; }

    public DateTimeOffset? PricesLoadedAtUtc { get; private set; }

    public DateTimeOffset? DividendsLoadedAtUtc { get; private set; }

    public DateTimeOffset? SplitsLoadedAtUtc { get; private set; }

    public DateTimeOffset? FinancialsLoadedAtUtc { get; private set; }

    public DateTimeOffset SyncedAtUtc { get; private set; }

    public static Listing Create(
        string symbol,
        string name,
        string exchange,
        string currency,
        decimal? lastPrice,
        decimal? previousClose)
    {
        return new Listing
        {
            Id = Guid.NewGuid(),
            Symbol = symbol.Trim().ToUpperInvariant(),
            Name = name,
            Exchange = exchange,
            Currency = currency,
            LastPrice = lastPrice,
            PreviousClose = previousClose,
            SyncedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    public static Listing CreateCatalog(string symbol, string name, string exchange, string quoteType, long catalogRunId)
    {
        return new Listing
        {
            Id = Guid.NewGuid(),
            Symbol = symbol.Trim().ToUpperInvariant(),
            Name = name,
            Exchange = exchange,
            Currency = "",
            QuoteType = quoteType,
            IsActive = true,
            CatalogRunId = catalogRunId,
            SyncedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    public void RefreshCatalog(string name, string exchange, string quoteType, long catalogRunId)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Name = name;
        }

        if (!string.IsNullOrWhiteSpace(exchange))
        {
            Exchange = exchange;
        }

        if (!string.IsNullOrWhiteSpace(quoteType))
        {
            QuoteType = quoteType;
        }

        IsActive = true;
        CatalogRunId = catalogRunId;
    }

    public void UpdateQuote(
        string name,
        string exchange,
        string currency,
        decimal? lastPrice,
        decimal? previousClose,
        decimal? marketCap,
        decimal? trailingPe,
        decimal? weekHigh,
        decimal? weekLow,
        long? volume,
        decimal? dividendYield)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Name = name;
        }

        Exchange = exchange;
        Currency = currency;
        LastPrice = lastPrice;
        PreviousClose = previousClose;
        MarketCap = marketCap;
        TrailingPe = trailingPe;
        WeekHigh = weekHigh;
        WeekLow = weekLow;
        Volume = volume;
        DividendYield = dividendYield;
        SyncedAtUtc = DateTimeOffset.UtcNow;
    }

    public void MarkProfileLoaded() => ProfileLoadedAtUtc = DateTimeOffset.UtcNow;

    public void MarkPricesLoaded() => PricesLoadedAtUtc = DateTimeOffset.UtcNow;

    public void MarkDividendsLoaded() => DividendsLoadedAtUtc = DateTimeOffset.UtcNow;

    public void MarkSplitsLoaded() => SplitsLoadedAtUtc = DateTimeOffset.UtcNow;

    public void MarkFinancialsLoaded() => FinancialsLoadedAtUtc = DateTimeOffset.UtcNow;
}
