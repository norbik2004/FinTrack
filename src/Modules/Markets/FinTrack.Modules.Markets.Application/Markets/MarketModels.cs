namespace FinTrack.Modules.Markets.Application.Markets;

public sealed record MarketSearchHit(
    string Symbol,
    string Name,
    string Exchange,
    string QuoteType,
    bool HasMarketData);

public sealed record MarketIndex(
    string Query,
    int CatalogCount,
    bool IsIntegrating,
    int IntegratedCount,
    DateTimeOffset? SyncedAtUtc,
    string? SyncError,
    IReadOnlyList<MarketSearchHit> Results);

public sealed record SymbolSuggestion(string Symbol, string Name, string Exchange);

public sealed record PopularCompany(
    string Symbol,
    string Name,
    string Exchange,
    bool InCatalog,
    decimal? LastPrice);

public sealed record DashboardPage(
    int CatalogCount,
    bool IsIntegrating,
    string? SyncError,
    IReadOnlyList<PopularCompany> Popular);

public sealed record MarketBarItem(
    DateOnly SessionDate,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal AdjustedClose,
    long Volume);

public sealed record DividendItem(DateOnly ExDate, decimal Amount);

public sealed record SplitItem(DateOnly SplitDate, decimal BeforeSplit, decimal AfterSplit);

public sealed record FinancialItem(string Line, DateOnly PeriodEnd, decimal? Amount, string Currency);

public sealed record AxisTick(decimal Y, string Label);

public sealed record DateTick(decimal X, string Label, string Anchor);

public sealed record VolumeBar(decimal X, decimal Y, decimal Width, decimal Height);

public sealed record ChartProbe(
    decimal X,
    decimal Y,
    string Date,
    string Open,
    string High,
    string Low,
    string Close,
    string Volume,
    string Change,
    bool Rise);

public sealed record PriceChart(
    string LinePoints,
    string AreaPoints,
    decimal PlotLeft,
    decimal PlotRight,
    decimal PlotTop,
    decimal PlotBottom,
    decimal LastX,
    decimal LastY,
    IReadOnlyList<AxisTick> Ticks,
    IReadOnlyList<AxisTick> VolumeTicks,
    IReadOnlyList<DateTick> Dates,
    IReadOnlyList<VolumeBar> Volume,
    IReadOnlyList<ChartProbe> Probes);

public sealed record MarketDetail(
    string Symbol,
    string Name,
    string Exchange,
    string QuoteType,
    string Currency,
    decimal? LastPrice,
    decimal? ChangePercent,
    decimal? MarketCap,
    decimal? TrailingPe,
    decimal? WeekHigh,
    decimal? WeekLow,
    long? Volume,
    decimal? DividendYield,
    bool ProfileLoaded,
    bool PricesLoaded,
    bool DividendsLoaded,
    bool SplitsLoaded,
    bool FinancialsLoaded,
    string Range,
    bool RangeNeedsEarlierData,
    DateOnly? OldestSession,
    DateOnly? NewestSession,
    int? Year,
    IReadOnlyList<int> Years,
    int Page,
    int PageCount,
    int SessionCount,
    PriceChart? Chart,
    IReadOnlyList<MarketBarItem> Bars,
    IReadOnlyList<DividendItem> Dividends,
    IReadOnlyList<SplitItem> Splits,
    IReadOnlyList<FinancialItem> Financials);

public interface IMarketCatalog
{
    Task<int> CountActiveAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PopularCompany>> GetPopularAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SymbolSuggestion>> SuggestAsync(string? query, CancellationToken cancellationToken);

    Task<IReadOnlyList<MarketSearchHit>> SearchAsync(string? query, CancellationToken cancellationToken);

    Task<MarketDetail?> GetDetailAsync(string symbol, string? range, int? year, int page, CancellationToken cancellationToken);
}
