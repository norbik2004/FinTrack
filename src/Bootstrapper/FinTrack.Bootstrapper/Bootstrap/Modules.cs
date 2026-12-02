using FinTrack.Modules.Markets.Api;
using FinTrack.Modules.Portfolio.Api;

namespace FinTrack.Bootstrapper.Bootstrap;

internal static class Modules
{
    public static IServiceCollection AddModules(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.RegisterMarketsModule(configuration, environment);
        services.RegisterPortfolioModule(environment);
        return services;
    }
}
