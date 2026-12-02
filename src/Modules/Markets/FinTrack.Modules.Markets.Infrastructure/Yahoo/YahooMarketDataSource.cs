using System.Globalization;
using FinTrack.Modules.Markets.Application.Markets;
using YahooFinanceApi;

namespace FinTrack.Modules.Markets.Infrastructure.YahooFinance;

internal sealed class YahooMarketDataSource : IMarketDataSource
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _nextCallAt = DateTimeOffset.MinValue;

    public YahooMarketDataSource()
    {
        Yahoo.IgnoreEmptyRows = true;
    }

    public async Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);

        var quotes = await Yahoo.Symbols(symbol)
            .Fields(
                Field.Symbol,
                Field.ShortName,
                Field.LongName,
                Field.Currency,
                Field.Exchange,
                Field.FullExchangeName,
                Field.RegularMarketPrice,
                Field.RegularMarketPreviousClose,
                Field.MarketCap,
                Field.TrailingPE,
                Field.FiftyTwoWeekHigh,
                Field.FiftyTwoWeekLow,
                Field.RegularMarketVolume,
                Field.TrailingAnnualDividendYield)
            .QueryAsync(cancellationToken);

        if (quotes is null || !TryGetSecurity(quotes, symbol, out var security))
        {
            throw new InvalidOperationException($"Yahoo Finance nie zwróciło notowania dla {symbol}.");
        }

        var name = ReadString(security, Field.LongName) ?? ReadString(security, Field.ShortName) ?? symbol;
        var exchange = ReadString(security, Field.FullExchangeName) ?? ReadString(security, Field.Exchange) ?? "";
        var currency = ReadString(security, Field.Currency) ?? "";
        var returnedSymbol = ReadString(security, Field.Symbol) ?? symbol;

        return new MarketQuote(
            returnedSymbol,
            name,
            exchange,
            currency,
            ReadDecimal(security, Field.RegularMarketPrice),
            ReadDecimal(security, Field.RegularMarketPreviousClose),
            ReadDecimal(security, Field.MarketCap),
            ReadDecimal(security, Field.TrailingPE),
            ReadDecimal(security, Field.FiftyTwoWeekHigh),
            ReadDecimal(security, Field.FiftyTwoWeekLow),
            ReadLong(security, Field.RegularMarketVolume),
            ReadDecimal(security, Field.TrailingAnnualDividendYield));
    }

    public async Task<IReadOnlyList<MarketCandle>> GetDailyCandlesAsync(
        string symbol,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);

        var candles = await Yahoo.GetHistoricalAsync(
            symbol,
            from.ToDateTime(TimeOnly.MinValue),
            to.ToDateTime(TimeOnly.MinValue),
            Period.Daily,
            cancellationToken);

        return candles
            .Select(candle => new MarketCandle(
                DateOnly.FromDateTime(candle.DateTime),
                candle.Open,
                candle.High,
                candle.Low,
                candle.Close,
                candle.AdjustedClose,
                candle.Volume))
            .ToArray();
    }

    public async Task<IReadOnlyList<DividendEvent>> GetDividendsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        try
        {
            var rows = await Yahoo.GetDividendsAsync(
                symbol,
                from.ToDateTime(TimeOnly.MinValue),
                to.ToDateTime(TimeOnly.MinValue),
                cancellationToken);
            return rows
                .Select(row => new DividendEvent(DateOnly.FromDateTime(row.DateTime), row.Dividend))
                .ToArray();
        }
        catch (Exception exception) when (IsMissingYahooEvents(exception))
        {
            // Yahoo czasem nie zwraca węzła events — traktujemy to jako brak dywidend.
            return [];
        }
    }

    public async Task<IReadOnlyList<SplitEvent>> GetSplitsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        try
        {
            var rows = await Yahoo.GetSplitsAsync(
                symbol,
                from.ToDateTime(TimeOnly.MinValue),
                to.ToDateTime(TimeOnly.MinValue),
                cancellationToken);
            return rows
                .Select(row => new SplitEvent(DateOnly.FromDateTime(row.DateTime), row.BeforeSplit, row.AfterSplit))
                .ToArray();
        }
        catch (Exception exception) when (IsMissingYahooEvents(exception))
        {
            // ETF-y i spółki bez splitów często nie mają events w odpowiedzi chart API.
            return [];
        }
    }

    public async Task<IReadOnlyList<FinancialEvent>> GetAnnualIncomeAsync(string symbol, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        var table = await Yahoo.QueryFinancialTableAsync(symbol, YahooFinanceApi.Enums.FinancialTable.Income, YahooFinanceApi.Enums.FinancialFrequency.Yearly, cancellationToken);
        if (table is null)
        {
            return [];
        }

        return table
            .SelectMany(pair => pair.Value.Select(point => new FinancialEvent(
                pair.Key,
                DateOnly.FromDateTime(point.Date),
                double.IsFinite(point.Value) ? Convert.ToDecimal(point.Value) : null,
                point.Currency ?? "")))
            .ToArray();
    }

    private static bool TryGetSecurity(IReadOnlyDictionary<string, Security> quotes, string symbol, out Security security)
    {
        if (quotes.TryGetValue(symbol, out security!))
        {
            return true;
        }

        foreach (var pair in quotes)
        {
            if (string.Equals(pair.Key, symbol, StringComparison.OrdinalIgnoreCase))
            {
                security = pair.Value;
                return true;
            }
        }

        security = null!;
        return false;
    }

    private static string? ReadString(Security security, Field field)
    {
        if (!security.Fields.ContainsKey(field.ToString()))
        {
            return null;
        }

        object? raw = security.Fields[field.ToString()];
        var text = raw?.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static decimal? ReadDecimal(Security security, Field field)
    {
        if (!security.Fields.ContainsKey(field.ToString()))
        {
            return null;
        }

        object? raw = security.Fields[field.ToString()];
        return raw switch
        {
            null => null,
            decimal number => number,
            double number when !double.IsNaN(number) && !double.IsInfinity(number) => (decimal)number,
            float number => (decimal)number,
            long number => number,
            int number => number,
            string text when decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => decimal.TryParse(raw.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fallback) ? fallback : null,
        };
    }

    private static long? ReadLong(Security security, Field field)
    {
        var number = ReadDecimal(security, field);
        if (number is null)
        {
            return null;
        }

        return decimal.Truncate(number.Value) > long.MaxValue ? long.MaxValue : (long)number.Value;
    }

    private static bool IsMissingYahooEvents(Exception exception)
    {
        if (exception is OperationCanceledException)
        {
            return false;
        }

        // YahooFinanceApiNext używa dynamic/ExpandoObject i pada, gdy brak "events".
        var message = exception.Message ?? "";
        return message.Contains("events", StringComparison.OrdinalIgnoreCase)
               || message.Contains("ExpandoObject", StringComparison.OrdinalIgnoreCase)
               || exception.GetType().Name.Contains("RuntimeBinder", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task PaceAsync(CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var wait = _nextCallAt - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            _nextCallAt = DateTimeOffset.UtcNow.AddSeconds(1);
        }
        finally
        {
            Gate.Release();
        }
    }
}
