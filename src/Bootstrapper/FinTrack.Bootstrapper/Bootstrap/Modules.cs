using FinTrack.Modules.Markets.Api;

namespace FinTrack.Bootstrapper.Bootstrap;

internal static class Modules
{
    public static IServiceCollection AddModules(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.RegisterMarketsModule(configuration, environment);
        return services;
    }
}
