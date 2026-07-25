using LeadFinder.Application.Abstractions;
using LeadFinder.Infrastructure.Caching;
using LeadFinder.Infrastructure.Scraping;
using Microsoft.Extensions.DependencyInjection;

namespace LeadFinder.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<ILocationReportCache, LocationReportMemoryCache>();

        services.AddHttpClient<SolicitorsComScraper>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(45);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LeadFinderBot/1.0 (+https://www.infotrack.co.uk)");
        });
        services.AddScoped<ISolicitorScraper, CachedSolicitorScraperDecorator>();

        return services;
    }
}
