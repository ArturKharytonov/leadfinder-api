using LeadFinder.Application.Abstractions;
using LeadFinder.Application.Exceptions;
using LeadFinder.Domain.Models;
using LeadFinder.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadFinder.Persistence.Repositories;

public sealed class SearchRunRepository(LeadFinderDbContext dbContext) : ISearchRunRepository
{
    public async Task<QueuedSearchRun> EnqueueRunAsync(IReadOnlyList<string> locations, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var runId = Guid.NewGuid();
        var requestFingerprint = BuildFingerprint(locations);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await dbContext.SearchRuns
                .Include(x => x.LocationJobs)
                .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

            if (existing is not null)
            {
                if (!string.Equals(existing.RequestFingerprint, requestFingerprint, StringComparison.Ordinal))
                {
                    throw new IdempotencyConflictException(
                        "This Idempotency-Key was already used with a different request payload.");
                }

                return new QueuedSearchRun
                {
                    RunId = existing.Id,
                    CreatedAtUtc = existing.CreatedAtUtc,
                    RequestedLocations = existing.LocationJobs.Select(x => x.Location).ToList(),
                    Status = existing.Status,
                    WasReplayed = true,
                    IdempotencyKey = idempotencyKey
                };
            }
        }

        var entity = new SearchRunEntity
        {
            Id = runId,
            CreatedAtUtc = now,
            Status = SearchRunStatus.Pending,
            RequestedLocationsCsv = string.Join(",", locations),
            RequestFingerprint = requestFingerprint,
            IdempotencyKey = idempotencyKey,
            LocationJobs = locations.Select(location => new LocationJobEntity
            {
                Id = Guid.NewGuid(),
                RunId = runId,
                Location = location,
                Status = SearchRunStatus.Pending
            }).ToList()
        };

        dbContext.SearchRuns.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new QueuedSearchRun
        {
            RunId = runId,
            CreatedAtUtc = now,
            RequestedLocations = locations,
            Status = SearchRunStatus.Pending,
            WasReplayed = false,
            IdempotencyKey = idempotencyKey
        };
    }

    public async Task<QueuedSearchRun?> AcquireNextPendingRunAsync(CancellationToken cancellationToken)
    {
        var entity = await dbContext.SearchRuns
            .Include(x => x.LocationJobs)
            .OrderBy(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(x => x.Status == SearchRunStatus.Pending, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        entity.Status = SearchRunStatus.Running;
        entity.StartedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new QueuedSearchRun
        {
            RunId = entity.Id,
            CreatedAtUtc = entity.CreatedAtUtc,
            RequestedLocations = entity.LocationJobs.Select(x => x.Location).ToList(),
            Status = entity.Status,
            WasReplayed = false,
            IdempotencyKey = entity.IdempotencyKey
        };
    }

    public async Task MarkLocationRunningAsync(Guid runId, string location, CancellationToken cancellationToken)
    {
        var job = await FindLocationJob(runId, location, cancellationToken);
        if (job is null)
        {
            return;
        }

        job.Status = SearchRunStatus.Running;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkLocationCompletedAsync(Guid runId, string location, IReadOnlyList<SolicitorRecord> solicitors, CancellationToken cancellationToken)
    {
        var job = await FindLocationJob(runId, location, cancellationToken);
        if (job is null)
        {
            return;
        }

        var existing = dbContext.Solicitors.Where(x => x.RunId == runId && x.SearchLocation == location);
        dbContext.Solicitors.RemoveRange(existing);
        dbContext.Solicitors.AddRange(solicitors.Select(x => new SolicitorEntity
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            Name = x.Name,
            SearchLocation = x.SearchLocation,
            ListedLocation = x.ListedLocation,
            Address = x.Address,
            Phone = x.Phone,
            Email = x.Email,
            Website = x.Website,
            Rating = x.Rating,
            ReviewCount = x.ReviewCount,
            ProfileUrl = x.ProfileUrl
        }));

        job.Status = SearchRunStatus.Completed;
        job.ErrorMessage = null;
        job.CompletedAtUtc = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkLocationFailedAsync(Guid runId, string location, string error, CancellationToken cancellationToken)
    {
        var job = await FindLocationJob(runId, location, cancellationToken);
        if (job is null)
        {
            return;
        }

        job.Status = SearchRunStatus.Failed;
        job.ErrorMessage = error;
        job.CompletedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkRunFailedAsync(Guid runId, string error, CancellationToken cancellationToken)
    {
        var run = await dbContext.SearchRuns.FirstOrDefaultAsync(x => x.Id == runId, cancellationToken);
        if (run is null)
        {
            return;
        }

        run.Status = SearchRunStatus.Failed;
        run.ErrorMessage = error;
        run.CompletedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkRunCompletedIfDoneAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await dbContext.SearchRuns
            .Include(x => x.LocationJobs)
            .FirstOrDefaultAsync(x => x.Id == runId, cancellationToken);

        if (run is null)
        {
            return;
        }

        var allFinished = run.LocationJobs.All(x => x.Status is SearchRunStatus.Completed or SearchRunStatus.Failed);
        if (!allFinished)
        {
            return;
        }

        run.Status = run.LocationJobs.Any(x => x.Status == SearchRunStatus.Failed)
            ? SearchRunStatus.Failed
            : SearchRunStatus.Completed;
        run.CompletedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<SearchRunProgress?> GetRunProgressAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await dbContext.SearchRuns
            .Include(x => x.LocationJobs)
            .Include(x => x.Solicitors)
            .FirstOrDefaultAsync(x => x.Id == runId, cancellationToken);

        return run is null ? null : ToProgress(run);
    }

    public async Task<IReadOnlyList<SearchRunProgress>> GetRecentRunProgressAsync(int take, CancellationToken cancellationToken)
    {
        var runs = await dbContext.SearchRuns
            .Include(x => x.LocationJobs)
            .Include(x => x.Solicitors)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);

        return runs.Select(ToProgress).ToList();
    }

    public async Task<StoredSearchRun?> GetLatestCompletedRunBeforeAsync(DateTimeOffset beforeUtc, Guid? excludedRunId, CancellationToken cancellationToken)
    {
        var query = dbContext.SearchRuns
            .Include(x => x.Solicitors)
            .Where(x => x.Status == SearchRunStatus.Completed && x.CreatedAtUtc < beforeUtc);

        if (excludedRunId is not null)
        {
            query = query.Where(x => x.Id != excludedRunId.Value);
        }

        var run = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        return run is null ? null : ToStoredRun(run);
    }

    private static SearchRunProgress ToProgress(SearchRunEntity run)
    {
        var requestedLocations = run.RequestedLocationsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var grouped = run.Solicitors
            .GroupBy(x => x.SearchLocation, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => (IReadOnlyList<SolicitorRecord>)x.Select(ToDomain).ToList(), StringComparer.OrdinalIgnoreCase);

        var locationProgress = requestedLocations.Select(location =>
        {
            var job = run.LocationJobs.FirstOrDefault(x => x.Location.Equals(location, StringComparison.OrdinalIgnoreCase));
            return new LocationRunProgress
            {
                Location = location,
                Status = job?.Status ?? SearchRunStatus.Pending,
                Error = job?.ErrorMessage
            };
        }).ToList();

        var locationResults = requestedLocations.Select(location =>
        {
            var job = run.LocationJobs.FirstOrDefault(x => x.Location.Equals(location, StringComparison.OrdinalIgnoreCase));
            return new LocationSearchResult
            {
                Location = location,
                Solicitors = grouped.GetValueOrDefault(location, []),
                Error = job?.ErrorMessage
            };
        }).ToList();

        var result = locationResults.Any(x => x.Solicitors.Count > 0 || !string.IsNullOrWhiteSpace(x.Error))
            ? new SearchRunResult
            {
                RunId = run.Id,
                CreatedAtUtc = run.CreatedAtUtc,
                RequestedLocations = requestedLocations,
                Locations = locationResults,
                Insights = new SearchInsights
                {
                    SolicitorsByLocation = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                    ContactCoveragePct = 0m,
                    TopRatedSolicitors = [],
                    NewSolicitorsSincePreviousRun = []
                }
            }
            : null;

        return new SearchRunProgress
        {
            RunId = run.Id,
            CreatedAtUtc = run.CreatedAtUtc,
            Status = run.Status,
            StartedAtUtc = run.StartedAtUtc,
            CompletedAtUtc = run.CompletedAtUtc,
            Error = run.ErrorMessage,
            RequestedLocations = requestedLocations,
            LocationProgress = locationProgress,
            Result = result
        };
    }

    private static StoredSearchRun ToStoredRun(SearchRunEntity entity)
    {
        return new StoredSearchRun
        {
            RunId = entity.Id,
            CreatedAtUtc = entity.CreatedAtUtc,
            RequestedLocations = entity.RequestedLocationsCsv
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            Solicitors = entity.Solicitors.Select(ToDomain).ToList()
        };
    }

    private async Task<LocationJobEntity?> FindLocationJob(Guid runId, string location, CancellationToken cancellationToken)
    {
        return await dbContext.LocationJobs
            .FirstOrDefaultAsync(
                x => x.RunId == runId && x.Location == location,
                cancellationToken);
    }

    private static SolicitorRecord ToDomain(SolicitorEntity entity)
    {
        return new SolicitorRecord
        {
            Name = entity.Name,
            SearchLocation = entity.SearchLocation,
            ListedLocation = entity.ListedLocation,
            Address = entity.Address,
            Phone = entity.Phone,
            Email = entity.Email,
            Website = entity.Website,
            Rating = entity.Rating,
            ReviewCount = entity.ReviewCount,
            ProfileUrl = entity.ProfileUrl
        };
    }

    private static string BuildFingerprint(IReadOnlyList<string> locations)
    {
        return string.Join("|", locations.Select(x => x.Trim().ToLowerInvariant()));
    }
}
