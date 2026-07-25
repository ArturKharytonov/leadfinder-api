using LeadFinder.Application.Abstractions;
using LeadFinder.Persistence.Data;
using LeadFinder.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadFinder.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddDbContext<LeadFinderDbContext>(options =>
            options.UseInMemoryDatabase("leadfinder-db"));

        services.AddScoped<ISearchRunRepository, SearchRunRepository>();
        return services;
    }
}
