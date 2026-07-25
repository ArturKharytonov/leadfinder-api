using LeadFinder.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LeadFinder.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ISearchRunService, SearchRunService>();
        return services;
    }
}
