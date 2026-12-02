using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Markets.Infrastructure.EF;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinTrack.Modules.Markets.Infrastructure.Markets;

internal sealed class MarketsSyncHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMarketSyncStatus _status;
    private readonly ILogger<MarketsSyncHostedService> _logger;

    public MarketsSyncHostedService(
        IServiceScopeFactory scopeFactory,
        IMarketSyncStatus status,
        ILogger<MarketsSyncHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _status = status;
        _logger = logger;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MarketsDbContext>();
            await db.Database.MigrateAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            _logger.LogError(exception, "Nie udało się przygotować bazy symboli");
            _status.MarkFinished(exception.Message);
            return;
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var synchronizer = scope.ServiceProvider.GetRequiredService<IMarketSynchronizer>();
            await synchronizer.EnsureShowcaseAsync(stoppingToken);
            await synchronizer.IntegrateSymbolsAsync(stoppingToken);
        }
        catch (Exception exception)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            _logger.LogError(exception, "Integracja symboli nie wystartowała");
            _status.MarkFinished(exception.Message);
        }
    }
}
