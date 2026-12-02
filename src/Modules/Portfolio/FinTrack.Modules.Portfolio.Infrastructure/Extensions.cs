using System.Runtime.CompilerServices;
using FinTrack.Modules.Portfolio.Application.Portfolio;
using FinTrack.Modules.Portfolio.Infrastructure.EF;
using FinTrack.Modules.Portfolio.Infrastructure.Portfolio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[assembly: InternalsVisibleTo("FinTrack.Modules.Portfolio.Api")]

namespace FinTrack.Modules.Portfolio.Infrastructure;

internal static class Extensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "portfolio.db");

        services.AddDbContext<PortfolioDbContext>(options => options.UseSqlite($"Data Source={databasePath}"));
        services.AddScoped<ISymbolQuoteProvider, MarketQuoteProvider>();
        services.AddScoped<PortfolioService>();
        services.AddScoped<IPortfolioService>(provider => provider.GetRequiredService<PortfolioService>());
        services.AddScoped<IPortfolioSummaryReader>(provider => provider.GetRequiredService<PortfolioService>());
        services.AddHostedService<PortfolioDbHostedService>();

        return services;
    }
}
