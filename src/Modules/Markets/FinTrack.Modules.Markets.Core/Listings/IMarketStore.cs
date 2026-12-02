namespace FinTrack.Modules.Markets.Core.Listings;

public interface IMarketStore
{
    Task<Listing?> FindBySymbolAsync(string symbol, CancellationToken cancellationToken);

    Task AddAsync(Listing listing, CancellationToken cancellationToken);

    Task UpsertCatalogAsync(IReadOnlyList<SymbolCatalogEntry> entries, long catalogRunId, CancellationToken cancellationToken);

    Task DeactivateMissingAsync(long catalogRunId, CancellationToken cancellationToken);

    Task<DateOnly?> GetLatestSessionAsync(Guid listingId, CancellationToken cancellationToken);

    Task<DateOnly?> GetOldestSessionAsync(Guid listingId, CancellationToken cancellationToken);

    Task<DateOnly?> GetOldestDividendExDateAsync(Guid listingId, CancellationToken cancellationToken);

    Task<(DateOnly SessionDate, decimal Close)?> GetCloseOnOrBeforeAsync(
        Guid listingId,
        DateOnly date,
        CancellationToken cancellationToken);

    Task UpsertBarsAsync(Guid listingId, IReadOnlyList<DailyBar> incoming, CancellationToken cancellationToken);

    Task ReplaceDividendsAsync(Guid listingId, IReadOnlyList<DividendPayment> payments, CancellationToken cancellationToken);

    Task ReplaceSplitsAsync(Guid listingId, IReadOnlyList<ShareSplit> splits, CancellationToken cancellationToken);

    Task ReplaceFinancialsAsync(Guid listingId, IReadOnlyList<FinancialFact> facts, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
