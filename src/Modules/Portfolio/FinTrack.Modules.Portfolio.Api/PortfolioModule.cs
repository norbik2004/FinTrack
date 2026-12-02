using FinTrack.Modules.Portfolio.Application;
using FinTrack.Modules.Portfolio.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinTrack.Modules.Portfolio.Api;

public static class PortfolioModule
{
    public static IServiceCollection RegisterPortfolioModule(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddApplication();
        services.AddInfrastructure(environment);
        return services;
    }
}
