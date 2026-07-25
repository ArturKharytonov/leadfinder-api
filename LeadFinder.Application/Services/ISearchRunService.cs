using LeadFinder.Domain.Models;

namespace LeadFinder.Application.Services;

public interface ISearchRunService
{
    Task<QueuedSearchRun> EnqueueAsync(IReadOnlyList<string> locations, string? idempotencyKey, CancellationToken cancellationToken);
    Task<bool> ProcessNextPendingRunAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SearchRunProgress>> GetRecentRunsAsync(int take, CancellationToken cancellationToken);
    Task<SearchRunProgress?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
}
