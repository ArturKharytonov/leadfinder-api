using LeadFinder.Application.Abstractions;
using LeadFinder.Domain.Models;
using LeadFinder.Infrastructure.Scraping;
using Microsoft.Extensions.Logging;

namespace LeadFinder.Infrastructure.Caching;

public sealed class CachedSolicitorScraperDecorator(
    SolicitorsComScraper innerScraper,
    ILocationReportCache cache,
    ILogger<CachedSolicitorScraperDecorator> logger) : ISolicitorScraper
{
    public async Task<IReadOnlyList<SolicitorRecord>> ScrapeLocationAsync(string location, CancellationToken cancellationToken)
    {
        var cached = await cache.GetAsync(location, cancellationToken);
        if (cached is not null)
        {
            logger.LogInformation("Location report cache hit for {Location}.", location);
            return cached;
        }

        var scraped = await innerScraper.ScrapeLocationAsync(location, cancellationToken);
        await cache.SetAsync(location, scraped, cancellationToken);
        return scraped;
    }
}
