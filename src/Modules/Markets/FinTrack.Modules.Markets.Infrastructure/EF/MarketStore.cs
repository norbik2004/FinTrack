using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

internal sealed class MarketStore : IMarketStore
{
    private readonly MarketsDbContext _db;

    public MarketStore(MarketsDbContext db)
    {
        _db = db;
    }

    public Task<Listing?> FindBySymbolAsync(string symbol, CancellationToken cancellationToken)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        return _db.Listings.FirstOrDefaultAsync(listing => listing.Symbol == normalized, cancellationToken);
    }

    public async Task AddAsync(Listing listing, CancellationToken cancellationToken)
    {
        await _db.Listings.AddAsync(listing, cancellationToken);
    }

    public async Task UpsertCatalogAsync(IReadOnlyList<SymbolCatalogEntry> entries, long catalogRunId, CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            return;
        }

        var symbols = entries.Select(entry => entry.Symbol).Distinct().ToArray();
        var existing = await _db.Listings
            .Where(listing => symbols.Contains(listing.Symbol))
            .ToListAsync(cancellationToken);
        var bySymbol = existing.ToDictionary(listing => listing.Symbol);

        foreach (var entry in entries)
        {
            if (bySymbol.TryGetValue(entry.Symbol, out var listing))
            {
                listing.RefreshCatalog(entry.Name, entry.Exchange, entry.QuoteType, catalogRunId);
                continue;
            }

            var created = Listing.CreateCatalog(entry.Symbol, entry.Name, entry.Exchange, entry.QuoteType, catalogRunId);
            _db.Listings.Add(created);
            bySymbol[entry.Symbol] = created;
        }

        await _db.SaveChangesAsync(cancellationToken);
        _db.ChangeTracker.Clear();
    }

    public Task DeactivateMissingAsync(long catalogRunId, CancellationToken cancellationToken)
    {
        var protectedSymbols = PopularSymbols.Showcase;
        return _db.Listings
            .Where(listing =>
                listing.IsActive
                && listing.CatalogRunId != catalogRunId
                && !protectedSymbols.Contains(listing.Symbol))
            .ExecuteUpdateAsync(setters => setters.SetProperty(listing => listing.IsActive, false), cancellationToken);
    }

    public async Task<DateOnly?> GetLatestSessionAsync(Guid listingId, CancellationToken cancellationToken)
    {
        var dates = _db.DailyBars.Where(bar => bar.ListingId == listingId);
        if (!await dates.AnyAsync(cancellationToken))
        {
            return null;
        }

        return await dates.MaxAsync(bar => bar.SessionDate, cancellationToken);
    }

    public async Task<DateOnly?> GetOldestSessionAsync(Guid listingId, CancellationToken cancellationToken)
    {
        var dates = _db.DailyBars.Where(bar => bar.ListingId == listingId);
        if (!await dates.AnyAsync(cancellationToken))
        {
            return null;
        }

        return await dates.MinAsync(bar => bar.SessionDate, cancellationToken);
    }

    public async Task<DateOnly?> GetOldestDividendExDateAsync(Guid listingId, CancellationToken cancellationToken)
    {
        var dates = _db.DividendPayments.Where(payment => payment.ListingId == listingId);
        if (!await dates.AnyAsync(cancellationToken))
        {
            return null;
        }

        return await dates.MinAsync(payment => payment.ExDate, cancellationToken);
    }

    public async Task<(DateOnly SessionDate, decimal Close)?> GetCloseOnOrBeforeAsync(
        Guid listingId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var bar = await _db.DailyBars
            .AsNoTracking()
            .Where(item => item.ListingId == listingId && item.SessionDate <= date)
            .OrderByDescending(item => item.SessionDate)
            .Select(item => new { item.SessionDate, item.Close })
            .FirstOrDefaultAsync(cancellationToken);

        return bar is null ? null : (bar.SessionDate, bar.Close);
    }

    public async Task UpsertBarsAsync(Guid listingId, IReadOnlyList<DailyBar> incoming, CancellationToken cancellationToken)
    {
        if (incoming.Count == 0)
        {
            return;
        }

        var from = incoming.Min(bar => bar.SessionDate);
        var to = incoming.Max(bar => bar.SessionDate);
        var existing = await _db.DailyBars
            .Where(bar => bar.ListingId == listingId && bar.SessionDate >= from && bar.SessionDate <= to)
            .ToListAsync(cancellationToken);
        var byDate = existing.ToDictionary(bar => bar.SessionDate);

        foreach (var bar in incoming)
        {
            if (byDate.TryGetValue(bar.SessionDate, out var current))
            {
                current.Apply(bar.Open, bar.High, bar.Low, bar.Close, bar.AdjustedClose, bar.Volume);
                continue;
            }

            _db.DailyBars.Add(bar);
            byDate[bar.SessionDate] = bar;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceDividendsAsync(Guid listingId, IReadOnlyList<DividendPayment> payments, CancellationToken cancellationToken)
    {
        await _db.DividendPayments.Where(payment => payment.ListingId == listingId).ExecuteDeleteAsync(cancellationToken);
        if (payments.Count > 0)
        {
            await _db.DividendPayments.AddRangeAsync(payments, cancellationToken);
        }
    }

    public async Task ReplaceSplitsAsync(Guid listingId, IReadOnlyList<ShareSplit> splits, CancellationToken cancellationToken)
    {
        await _db.ShareSplits.Where(split => split.ListingId == listingId).ExecuteDeleteAsync(cancellationToken);
        if (splits.Count > 0)
        {
            await _db.ShareSplits.AddRangeAsync(splits, cancellationToken);
        }
    }

    public async Task ReplaceFinancialsAsync(Guid listingId, IReadOnlyList<FinancialFact> facts, CancellationToken cancellationToken)
    {
        await _db.FinancialFacts.Where(fact => fact.ListingId == listingId).ExecuteDeleteAsync(cancellationToken);
        if (facts.Count > 0)
        {
            await _db.FinancialFacts.AddRangeAsync(facts, cancellationToken);
        }
    }
}
