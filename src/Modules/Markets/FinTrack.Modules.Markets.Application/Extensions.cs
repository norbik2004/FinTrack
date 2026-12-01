using System.Runtime.CompilerServices;
using FinTrack.Modules.Markets.Application.Markets;
using Microsoft.Extensions.DependencyInjection;

[assembly: InternalsVisibleTo("FinTrack.Modules.Markets.Infrastructure")]
[assembly: InternalsVisibleTo("FinTrack.Modules.Markets.Api")]

namespace FinTrack.Modules.Markets.Application;

internal static class Extensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IMarketSynchronizer, MarketSynchronizer>();
        return services;
    }
}
