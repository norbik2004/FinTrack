using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Markets.Infrastructure.EF;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Modules.Markets.Infrastructure.Markets;

internal sealed class MarketCatalog : IMarketCatalog
{
    private readonly MarketsDbContext _db;

    public MarketCatalog(MarketsDbContext db)
    {
        _db = db;
    }

    public async Task<int> CountActiveAsync(CancellationToken cancellationToken)
    {
        return await _db.Listings.AsNoTracking().CountAsync(listing => listing.IsActive, cancellationToken);
    }

    public async Task<IReadOnlyList<MarketSearchHit>> SearchAsync(string? query, CancellationToken cancellationToken)
    {
        var term = Normalize(query);
        if (term.Length == 0)
        {
            return [];
        }

        return await _db.Listings
            .AsNoTracking()
            .Where(listing => listing.IsActive && listing.Symbol.Contains(term))
            .OrderBy(listing => listing.Symbol.StartsWith(term) ? 0 : 1)
            .ThenBy(listing => listing.Symbol)
            .Take(40)
            .Select(listing => new MarketSearchHit(
                listing.Symbol,
                listing.Name,
                listing.Exchange,
                listing.QuoteType,
                listing.LastPrice != null))
            .ToListAsync(cancellationToken);
    }

    private static string Normalize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return "";
        }

        var term = query.Trim().ToUpperInvariant().Replace("%", "").Replace("_", "");
        return term.Length <= 64 ? term : term[..64];
    }

    public async Task<IReadOnlyList<PopularCompany>> GetPopularAsync(CancellationToken cancellationToken)
    {
        var wanted = PopularSymbols.All;
        var found = await _db.Listings
            .AsNoTracking()
            .Where(listing => wanted.Contains(listing.Symbol))
            .ToListAsync(cancellationToken);
        var bySymbol = found.ToDictionary(listing => listing.Symbol);

        return wanted
            .Select(symbol =>
            {
                if (!bySymbol.TryGetValue(symbol, out var listing))
                {
                    return new PopularCompany(symbol, symbol, "", false, null);
                }

                return new PopularCompany(listing.Symbol, listing.Name, listing.Exchange, true, listing.LastPrice);
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<SymbolSuggestion>> SuggestAsync(string? query, CancellationToken cancellationToken)
    {
        var term = Normalize(query);
        if (term.Length == 0)
        {
            return [];
        }

        var namePattern = $"%{term}%";
        return await _db.Listings
            .AsNoTracking()
            .Where(listing => listing.IsActive && (listing.Symbol.StartsWith(term) || Microsoft.EntityFrameworkCore.EF.Functions.Like(listing.Name, namePattern)))
            .OrderBy(listing => listing.Symbol.StartsWith(term) ? 0 : 1)
            .ThenBy(listing => listing.Symbol)
            .Take(8)
            .Select(listing => new SymbolSuggestion(listing.Symbol, listing.Name, listing.Exchange))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, SymbolPriceQuote>> GetQuotesAsync(
        IEnumerable<string> symbols,
        CancellationToken cancellationToken)
    {
        var wanted = symbols
            .Where(symbol => !string.IsNullOrWhiteSpace(symbol))
            .Select(symbol => symbol.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (wanted.Length == 0)
        {
            return new Dictionary<string, SymbolPriceQuote>(StringComparer.OrdinalIgnoreCase);
        }

        var listings = await _db.Listings
            .AsNoTracking()
            .Where(listing => wanted.Contains(listing.Symbol))
            .Select(listing => new SymbolPriceQuote(
                listing.Symbol,
                listing.Name,
                listing.LastPrice,
                listing.PreviousClose,
                listing.Currency))
            .ToListAsync(cancellationToken);

        return listings.ToDictionary(quote => quote.Symbol, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<ShowcaseCard>> GetShowcaseAsync(CancellationToken cancellationToken)
    {
        var wanted = PopularSymbols.Showcase;
        var listings = await _db.Listings
            .AsNoTracking()
            .Where(listing => wanted.Contains(listing.Symbol))
            .ToListAsync(cancellationToken);
        var bySymbol = listings.ToDictionary(listing => listing.Symbol);
        var listingIds = listings.Select(listing => listing.Id).ToArray();
        var barsByListing = listingIds.Length == 0
            ? new Dictionary<Guid, List<MarketBarItem>>()
            : (await _db.DailyBars
                .AsNoTracking()
                .Where(bar => listingIds.Contains(bar.ListingId))
                .OrderBy(bar => bar.SessionDate)
                .Select(bar => new
                {
                    bar.ListingId,
                    Item = new MarketBarItem(
                        bar.SessionDate,
                        bar.Open,
                        bar.High,
                        bar.Low,
                        bar.Close,
                        bar.AdjustedClose,
                        bar.Volume),
                })
                .ToListAsync(cancellationToken))
                .GroupBy(row => row.ListingId)
                .ToDictionary(group => group.Key, group => group.Select(row => row.Item).ToList());

        return wanted
            .Select(symbol =>
            {
                if (!bySymbol.TryGetValue(symbol, out var listing))
                {
                    return new ShowcaseCard(symbol, symbol, "", false, null, null, null);
                }

                barsByListing.TryGetValue(listing.Id, out var allBars);
                allBars ??= [];
                DateOnly? newest = allBars.Count == 0 ? null : allBars[^1].SessionDate;
                var rangeStart = newest is null ? null : RangeStart("6m", newest.Value);
                var chartBars = rangeStart is DateOnly start
                    ? allBars.Where(bar => bar.SessionDate >= start).ToArray()
                    : allBars.ToArray();

                return new ShowcaseCard(
                    listing.Symbol,
                    listing.Name,
                    listing.Exchange,
                    true,
                    listing.LastPrice,
                    ChangePercent(listing.LastPrice, listing.PreviousClose),
                    PriceChartBuilder.Build(chartBars));
            })
            .ToArray();
    }

    public async Task<SessionClose?> GetCloseOnOrBeforeAsync(
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var listing = await _db.Listings
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Symbol == normalized, cancellationToken);
        if (listing is null)
        {
            return null;
        }

        var bar = await _db.DailyBars
            .AsNoTracking()
            .Where(item => item.ListingId == listing.Id && item.SessionDate <= date)
            .OrderByDescending(item => item.SessionDate)
            .Select(item => new { item.SessionDate, item.Close })
            .FirstOrDefaultAsync(cancellationToken);

        return bar is null ? null : new SessionClose(listing.Symbol, bar.SessionDate, bar.Close);
    }

    public async Task<MarketDetail?> GetDetailAsync(string symbol, string? range, int? year, int page, CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var listing = await _db.Listings.AsNoTracking().FirstOrDefaultAsync(item => item.Symbol == normalized, cancellationToken);
        if (listing is null)
        {
            return null;
        }

        var sessions = _db.DailyBars.AsNoTracking().Where(bar => bar.ListingId == listing.Id);
        DateOnly? oldest = await sessions.AnyAsync(cancellationToken)
            ? await sessions.MinAsync(bar => bar.SessionDate, cancellationToken)
            : null;
        DateOnly? newest = oldest is null
            ? null
            : await sessions.MaxAsync(bar => bar.SessionDate, cancellationToken);
        var selectedRange = NormalizeRange(range);
        var rangeStart = newest is null ? null : RangeStart(selectedRange, newest.Value);
        var chartQuery = sessions;
        if (rangeStart is DateOnly start)
        {
            chartQuery = chartQuery.Where(bar => bar.SessionDate >= start);
        }

        var chartBars = await chartQuery
            .OrderBy(bar => bar.SessionDate)
            .Select(bar => new MarketBarItem(
                bar.SessionDate,
                bar.Open,
                bar.High,
                bar.Low,
                bar.Close,
                bar.AdjustedClose,
                bar.Volume))
            .ToListAsync(cancellationToken);
        var years = oldest is null || newest is null
            ? Array.Empty<int>()
            : Enumerable.Range(oldest.Value.Year, newest.Value.Year - oldest.Value.Year + 1).Reverse().ToArray();
        var selectedYear = year is int requested && years.Contains(requested) ? requested : (int?)null;
        var tableQuery = sessions;
        if (selectedYear is int tableYear)
        {
            var yearStart = new DateOnly(tableYear, 1, 1);
            var yearEnd = new DateOnly(tableYear, 12, 31);
            tableQuery = tableQuery.Where(bar => bar.SessionDate >= yearStart && bar.SessionDate <= yearEnd);
        }

        const int pageSize = 20;
        var sessionCount = await tableQuery.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(sessionCount / (double)pageSize));
        var currentPage = page < 1 ? 1 : Math.Min(page, pageCount);
        var bars = await tableQuery
            .OrderByDescending(bar => bar.SessionDate)
            .Skip((currentPage - 1) * pageSize)
            .Take(pageSize)
            .Select(bar => new MarketBarItem(
                bar.SessionDate,
                bar.Open,
                bar.High,
                bar.Low,
                bar.Close,
                bar.AdjustedClose,
                bar.Volume))
            .ToListAsync(cancellationToken);
        var dividendRows = await _db.DividendPayments
            .AsNoTracking()
            .Where(payment => payment.ListingId == listing.Id)
            .OrderByDescending(payment => payment.ExDate)
            .Select(payment => new { payment.ExDate, payment.Amount })
            .ToListAsync(cancellationToken);
        var closeRows = await _db.DailyBars
            .AsNoTracking()
            .Where(bar => bar.ListingId == listing.Id)
            .OrderBy(bar => bar.SessionDate)
            .Select(bar => new { bar.SessionDate, bar.Close })
            .ToListAsync(cancellationToken);
        var closes = closeRows
            .Select(bar => (bar.SessionDate, bar.Close))
            .ToArray();
        var dividends = dividendRows
            .Select(payment =>
            {
                var sharePrice = FindCloseOnOrBefore(closes, payment.ExDate);
                decimal? yieldPercent = sharePrice is decimal price && price > 0
                    ? payment.Amount / price * 100m
                    : null;
                return new DividendItem(payment.ExDate, payment.Amount, sharePrice, yieldPercent);
            })
            .ToList();
        var splits = await _db.ShareSplits
            .AsNoTracking()
            .Where(split => split.ListingId == listing.Id)
            .OrderByDescending(split => split.SplitDate)
            .Select(split => new SplitItem(split.SplitDate, split.BeforeSplit, split.AfterSplit))
            .ToListAsync(cancellationToken);
        var financials = await _db.FinancialFacts
            .AsNoTracking()
            .Where(fact => fact.ListingId == listing.Id)
            .OrderBy(fact => fact.Line)
            .ThenByDescending(fact => fact.PeriodEnd)
            .Select(fact => new FinancialItem(fact.Line, fact.PeriodEnd, fact.Amount, fact.Currency))
            .ToListAsync(cancellationToken);

        return new MarketDetail(
            listing.Symbol,
            listing.Name,
            listing.Exchange,
            listing.QuoteType,
            listing.Currency,
            listing.LastPrice,
            ChangePercent(listing.LastPrice, listing.PreviousClose),
            listing.MarketCap,
            listing.TrailingPe,
            listing.WeekHigh,
            listing.WeekLow,
            listing.Volume,
            listing.DividendYield,
            listing.ProfileLoadedAtUtc is not null,
            listing.PricesLoadedAtUtc is not null,
            listing.DividendsLoadedAtUtc is not null,
            listing.SplitsLoadedAtUtc is not null,
            listing.FinancialsLoadedAtUtc is not null,
            selectedRange,
            rangeStart is DateOnly wanted && oldest is DateOnly stored && stored > wanted,
            oldest,
            newest,
            selectedYear,
            years,
            currentPage,
            pageCount,
            sessionCount,
            PriceChartBuilder.Build(chartBars),
            bars,
            dividends,
            splits,
            financials);
    }

    private static string NormalizeRange(string? range)
    {
        return range switch
        {
            "1m" or "3m" or "6m" or "1y" or "all" => range,
            _ => "6m",
        };
    }

    private static DateOnly? RangeStart(string range, DateOnly newest)
    {
        return range switch
        {
            "1m" => newest.AddMonths(-1),
            "3m" => newest.AddMonths(-3),
            "6m" => newest.AddMonths(-6),
            "1y" => newest.AddYears(-1),
            _ => null,
        };
    }

    private static decimal? ChangePercent(decimal? lastPrice, decimal? previousClose)
    {
        if (lastPrice is not decimal price || previousClose is not decimal previous || previous == 0)
        {
            return null;
        }

        return (price - previous) / previous * 100m;
    }

    private static decimal? FindCloseOnOrBefore(
        IReadOnlyList<(DateOnly SessionDate, decimal Close)> closes,
        DateOnly exDate)
    {
        if (closes.Count == 0)
        {
            return null;
        }

        var low = 0;
        var high = closes.Count - 1;
        decimal? found = null;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            var session = closes[mid].SessionDate;
            if (session == exDate)
            {
                return closes[mid].Close;
            }

            if (session < exDate)
            {
                found = closes[mid].Close;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return found;
    }
}
