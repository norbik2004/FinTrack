using System.Runtime.CompilerServices;
using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Markets.Core.Listings;
using FinTrack.Modules.Markets.Infrastructure.EF;
using FinTrack.Modules.Markets.Infrastructure.Markets;
using FinTrack.Modules.Markets.Infrastructure.YahooFinance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[assembly: InternalsVisibleTo("FinTrack.Modules.Markets.Api")]

namespace FinTrack.Modules.Markets.Infrastructure;

internal static class Extensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "markets.db");

        services.Configure<MarketsOptions>(configuration.GetSection(MarketsOptions.SectionName));
        services.AddDbContext<MarketsDbContext>(options => options.UseSqlite($"Data Source={databasePath}"));
        services.AddSingleton<IMarketSyncStatus, MarketSyncStatus>();
        services.AddSingleton<IMarketSyncSettings, MarketsSyncSettings>();
        services.AddSingleton<IMarketDataSource, YahooMarketDataSource>();
        services.AddSingleton<ISymbolCatalogSource, YahooSymbolCatalogSource>();
        services.AddScoped<IMarketStore, MarketStore>();
        services.AddScoped<IMarketCatalog, MarketCatalog>();
        services.AddHostedService<MarketsSyncHostedService>();

        return services;
    }
}
