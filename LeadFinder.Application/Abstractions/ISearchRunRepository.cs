using LeadFinder.Domain.Models;

namespace LeadFinder.Application.Abstractions;

public interface ISearchRunRepository
{
    Task<QueuedSearchRun> EnqueueRunAsync(IReadOnlyList<string> locations, string? idempotencyKey, CancellationToken cancellationToken);
    Task<QueuedSearchRun?> AcquireNextPendingRunAsync(CancellationToken cancellationToken);
    Task MarkLocationRunningAsync(Guid runId, string location, CancellationToken cancellationToken);
    Task MarkLocationCompletedAsync(Guid runId, string location, IReadOnlyList<SolicitorRecord> solicitors, CancellationToken cancellationToken);
    Task MarkLocationFailedAsync(Guid runId, string location, string error, CancellationToken cancellationToken);
    Task MarkRunFailedAsync(Guid runId, string error, CancellationToken cancellationToken);
    Task MarkRunCompletedIfDoneAsync(Guid runId, CancellationToken cancellationToken);
    Task<SearchRunProgress?> GetRunProgressAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SearchRunProgress>> GetRecentRunProgressAsync(int take, CancellationToken cancellationToken);
    Task<StoredSearchRun?> GetLatestCompletedRunBeforeAsync(DateTimeOffset beforeUtc, Guid? excludedRunId, CancellationToken cancellationToken);
}
