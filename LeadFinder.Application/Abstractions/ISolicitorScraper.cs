using LeadFinder.Domain.Models;

namespace LeadFinder.Application.Abstractions;

public interface ISolicitorScraper
{
    Task<IReadOnlyList<SolicitorRecord>> ScrapeLocationAsync(string location, CancellationToken cancellationToken);
}
