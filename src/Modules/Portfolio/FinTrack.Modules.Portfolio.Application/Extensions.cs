using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

[assembly: InternalsVisibleTo("FinTrack.Modules.Portfolio.Infrastructure")]
[assembly: InternalsVisibleTo("FinTrack.Modules.Portfolio.Api")]

namespace FinTrack.Modules.Portfolio.Application;

internal static class Extensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        return services;
    }
}
