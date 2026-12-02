namespace FinTrack.Modules.Markets.Application.Markets;

public interface IMarketSyncSettings
{
    int HistoryYears { get; }
}

public interface IMarketSyncStatus
{
    bool IsRunning { get; }

    int IntegratedCount { get; }

    DateTimeOffset? CompletedAtUtc { get; }

    string? Error { get; }

    void MarkRunning();

    void ReportProgress(int integratedCount);

    void MarkFinished(string? error);
}

public interface IMarketSynchronizer
{
    Task IntegrateSymbolsAsync(CancellationToken cancellationToken);

    Task EnsureShowcaseAsync(CancellationToken cancellationToken);

    Task LoadProfileAsync(string symbol, CancellationToken cancellationToken);

    Task LoadPricesAsync(string symbol, CancellationToken cancellationToken);

    Task<DateOnly?> LoadEarlierPricesAsync(string symbol, CancellationToken cancellationToken);

    Task LoadDividendsAsync(string symbol, CancellationToken cancellationToken);

    Task EnsureDividendPriceHistoryAsync(string symbol, CancellationToken cancellationToken);

    Task<SessionClose?> ResolveCloseOnDateAsync(string symbol, DateOnly date, CancellationToken cancellationToken);

    Task LoadSplitsAsync(string symbol, CancellationToken cancellationToken);

    Task LoadFinancialsAsync(string symbol, CancellationToken cancellationToken);
}
