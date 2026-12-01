using FinTrack.Modules.Markets.Application.Markets;
using Microsoft.Extensions.Options;

namespace FinTrack.Modules.Markets.Infrastructure;

internal sealed class MarketsSyncSettings : IMarketSyncSettings
{
    private readonly MarketsOptions _options;

    public MarketsSyncSettings(IOptions<MarketsOptions> options)
    {
        _options = options.Value;
    }

    public int HistoryYears => _options.HistoryYears > 0 ? _options.HistoryYears : 1;
}
