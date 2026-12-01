namespace FinTrack.Modules.Markets.Application.Markets;

public sealed record MarketQuote(
    string Symbol,
    string Name,
    string Exchange,
    string Currency,
    decimal? LastPrice,
    decimal? PreviousClose,
    decimal? MarketCap,
    decimal? TrailingPe,
    decimal? WeekHigh,
    decimal? WeekLow,
    long? Volume,
    decimal? DividendYield);

public sealed record MarketCandle(
    DateOnly SessionDate,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal AdjustedClose,
    long Volume);

public sealed record DividendEvent(DateOnly ExDate, decimal Amount);

public sealed record SplitEvent(DateOnly SplitDate, decimal BeforeSplit, decimal AfterSplit);

public sealed record FinancialEvent(string Line, DateOnly PeriodEnd, decimal? Amount, string Currency);

public interface IMarketDataSource
{
    Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken);

    Task<IReadOnlyList<MarketCandle>> GetDailyCandlesAsync(
        string symbol,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DividendEvent>> GetDividendsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<IReadOnlyList<SplitEvent>> GetSplitsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<IReadOnlyList<FinancialEvent>> GetAnnualIncomeAsync(string symbol, CancellationToken cancellationToken);
}
