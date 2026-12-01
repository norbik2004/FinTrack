using FinTrack.Modules.Markets.Application.Markets;

namespace FinTrack.Modules.Markets.Infrastructure;

internal sealed class MarketSyncStatus : IMarketSyncStatus
{
    private int _integratedCount;

    public bool IsRunning { get; private set; }

    public int IntegratedCount => _integratedCount;

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public string? Error { get; private set; }

    public void MarkRunning()
    {
        IsRunning = true;
        Error = null;
        _integratedCount = 0;
    }

    public void ReportProgress(int integratedCount)
    {
        _integratedCount = integratedCount;
    }

    public void MarkFinished(string? error)
    {
        IsRunning = false;
        CompletedAtUtc = DateTimeOffset.UtcNow;
        Error = error;
    }
}
