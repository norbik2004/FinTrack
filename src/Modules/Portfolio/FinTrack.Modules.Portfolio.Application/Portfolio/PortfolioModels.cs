using FinTrack.Modules.Portfolio.Core.Trades;

namespace FinTrack.Modules.Portfolio.Application.Portfolio;

public sealed record SymbolQuote(string Symbol, string Name, decimal? LastPrice, decimal? PreviousClose, string Currency);

public sealed record HoldingRow(
    string Symbol,
    string Name,
    decimal Quantity,
    decimal AverageCost,
    decimal CostBasis,
    decimal? LastPrice,
    decimal? MarketValue,
    decimal? UnrealizedPl,
    decimal? UnrealizedPlPercent,
    string Currency);

public sealed record TradeRow(
    Guid Id,
    string Symbol,
    TradeSide Side,
    decimal Quantity,
    decimal UnitPrice,
    decimal Fee,
    decimal Notional,
    DateTimeOffset TradedAt,
    string Note);

public sealed record PortfolioOverview(
    decimal CostBasis,
    decimal? MarketValue,
    decimal? UnrealizedPl,
    decimal? UnrealizedPlPercent,
    decimal InvestedCash,
    decimal ProceedsCash,
    int PositionCount,
    IReadOnlyList<HoldingRow> Holdings);

public sealed record TradesPage(
    string? SymbolFilter,
    int Page,
    int PageCount,
    int TotalCount,
    decimal BuyVolume,
    decimal SellVolume,
    IReadOnlyList<TradeRow> Trades,
    TradeCashflowChart? Chart);

public sealed record TradeChartAxisTick(decimal Y, string Label);

public sealed record TradeChartDateTick(decimal X, string Label, string Anchor);

public sealed record TradeChartMarker(decimal X, decimal Y, bool IsBuy);

public sealed record TradeChartProbe(
    decimal X,
    decimal Y,
    string Date,
    string Symbol,
    string Side,
    string Quantity,
    string UnitPrice,
    string Notional,
    string Balance,
    bool IsBuy,
    bool Rise);

public sealed record TradeCashflowChart(
    string LinePoints,
    string AreaPoints,
    decimal PlotLeft,
    decimal PlotRight,
    decimal PlotTop,
    decimal PlotBottom,
    decimal ZeroY,
    bool ShowZero,
    decimal LastX,
    decimal LastY,
    IReadOnlyList<TradeChartAxisTick> Ticks,
    IReadOnlyList<TradeChartDateTick> Dates,
    IReadOnlyList<TradeChartMarker> Markers,
    IReadOnlyList<TradeChartProbe> Probes);

public sealed record WatchlistRow(
    Guid Id,
    string Symbol,
    string Name,
    decimal? LastPrice,
    decimal? ChangePercent,
    string Currency);

public sealed record WatchlistPage(IReadOnlyList<WatchlistRow> Items);

public sealed record PortfolioSummaryItem(
    string Symbol,
    string Name,
    decimal? LastPrice,
    decimal? ChangePercent,
    decimal? MarketValue,
    decimal? UnrealizedPlPercent);

public sealed record PortfolioSummary(
    decimal CostBasis,
    decimal? MarketValue,
    decimal? UnrealizedPl,
    decimal? UnrealizedPlPercent,
    int PositionCount,
    int WatchlistCount,
    IReadOnlyList<PortfolioSummaryItem> TopHoldings,
    IReadOnlyList<PortfolioSummaryItem> WatchlistPreview);

public interface ISymbolQuoteProvider
{
    Task<IReadOnlyDictionary<string, SymbolQuote>> GetQuotesAsync(
        IEnumerable<string> symbols,
        CancellationToken cancellationToken);
}

public interface IPortfolioService
{
    Task<PortfolioOverview> GetOverviewAsync(CancellationToken cancellationToken);

    Task<TradesPage> GetTradesAsync(string? symbol, int page, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradeRow>> GetAllTradesAsync(string? symbol, CancellationToken cancellationToken);

    Task AddTradeAsync(
        string symbol,
        TradeSide side,
        decimal quantity,
        decimal unitPrice,
        decimal fee,
        DateTimeOffset tradedAt,
        string? note,
        CancellationToken cancellationToken);

    Task DeleteTradeAsync(Guid id, CancellationToken cancellationToken);

    Task<WatchlistPage> GetWatchlistAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SymbolSuggestionItem>> GetWatchlistSuggestionsAsync(CancellationToken cancellationToken);

    Task AddWatchlistAsync(string symbol, string? name, CancellationToken cancellationToken);

    Task RemoveWatchlistAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record SymbolSuggestionItem(string Symbol, string Name);

public interface IPortfolioSummaryReader
{
    Task<PortfolioSummary> GetSummaryAsync(CancellationToken cancellationToken);
}
