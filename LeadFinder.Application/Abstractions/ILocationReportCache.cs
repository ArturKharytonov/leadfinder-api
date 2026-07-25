using LeadFinder.Domain.Models;

namespace LeadFinder.Application.Abstractions;

public interface ILocationReportCache
{
    ValueTask<IReadOnlyList<SolicitorRecord>?> GetAsync(string location, CancellationToken cancellationToken);
    ValueTask SetAsync(string location, IReadOnlyList<SolicitorRecord> solicitors, CancellationToken cancellationToken);
}
