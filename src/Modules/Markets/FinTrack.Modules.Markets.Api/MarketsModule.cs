using FinTrack.Modules.Markets.Application;
using FinTrack.Modules.Markets.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinTrack.Modules.Markets.Api;

public static class MarketsModule
{
    public static IServiceCollection RegisterMarketsModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddApplication();
        services.AddInfrastructure(configuration, environment);
        return services;
    }
}
