using LeadFinder.Application.Abstractions;
using LeadFinder.Domain.Models;
using Microsoft.Extensions.Logging;

namespace LeadFinder.Application.Services;

public sealed class SearchRunService(
    ISearchRunRepository repository,
    ISolicitorScraper scraper,
    ILogger<SearchRunService> logger) : ISearchRunService
{
    public Task<QueuedSearchRun> EnqueueAsync(IReadOnlyList<string> locations, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var normalizedLocations = NormalizeLocations(locations);
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        return repository.EnqueueRunAsync(normalizedLocations, normalizedKey, cancellationToken);
    }

    public async Task<bool> ProcessNextPendingRunAsync(CancellationToken cancellationToken)
    {
        var run = await repository.AcquireNextPendingRunAsync(cancellationToken);
        if (run is null)
        {
            return false;
        }

        foreach (var location in run.RequestedLocations)
        {
            await repository.MarkLocationRunningAsync(run.RunId, location, cancellationToken);
        }

        var semaphore = new SemaphoreSlim(4);
        var locationTasks = run.RequestedLocations.Select(async location =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                var solicitors = await scraper.ScrapeLocationAsync(location, cancellationToken);
                return new LocationScrapeOutcome(location, solicitors, null);
            }
            catch (Exception ex)
            {
                return new LocationScrapeOutcome(location, null, ex);
            }
            finally
            {
                semaphore.Release();
            }
        }).ToList();

        try
        {
            var outcomes = await Task.WhenAll(locationTasks);
            foreach (var outcome in outcomes)
            {
                if (outcome.Error is null)
                {
                    await repository.MarkLocationCompletedAsync(
                        run.RunId,
                        outcome.Location,
                        outcome.Solicitors ?? [],
                        cancellationToken);
                }
                else
                {
                    logger.LogWarning(
                        outcome.Error,
                        "Scraping failed for location {Location} and run {RunId}",
                        outcome.Location,
                        run.RunId);
                    await repository.MarkLocationFailedAsync(
                        run.RunId,
                        outcome.Location,
                        outcome.Error.Message,
                        cancellationToken);
                }
            }

            await repository.MarkRunCompletedIfDoneAsync(run.RunId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Run {RunId} failed while processing.", run.RunId);
            await repository.MarkRunFailedAsync(run.RunId, ex.Message, cancellationToken);
        }

        return true;
    }

    public async Task<IReadOnlyList<SearchRunProgress>> GetRecentRunsAsync(int take, CancellationToken cancellationToken)
    {
        var runs = await repository.GetRecentRunProgressAsync(take, cancellationToken);
        var enriched = new List<SearchRunProgress>(runs.Count);
        foreach (var run in runs)
        {
            enriched.Add(await EnrichProgressAsync(run, cancellationToken));
        }

        return enriched;
    }

    public async Task<SearchRunProgress?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await repository.GetRunProgressAsync(runId, cancellationToken);
        if (run is null)
        {
            return null;
        }

        return await EnrichProgressAsync(run, cancellationToken);
    }

    private async Task<SearchRunProgress> EnrichProgressAsync(SearchRunProgress progress, CancellationToken cancellationToken)
    {
        if (progress.Result is null)
        {
            return progress;
        }

        var previousRun = await repository.GetLatestCompletedRunBeforeAsync(progress.CreatedAtUtc, progress.RunId, cancellationToken);
        var enrichedResult = BuildResult(progress.Result, previousRun);

        return new SearchRunProgress
        {
            RunId = progress.RunId,
            CreatedAtUtc = progress.CreatedAtUtc,
            Status = progress.Status,
            StartedAtUtc = progress.StartedAtUtc,
            CompletedAtUtc = progress.CompletedAtUtc,
            Error = progress.Error,
            RequestedLocations = progress.RequestedLocations,
            LocationProgress = progress.LocationProgress,
            Result = enrichedResult
        };
    }

    private static SearchRunResult BuildResult(SearchRunResult source, StoredSearchRun? previousRun)
    {
        var allSolicitors = source.Locations.SelectMany(x => x.Solicitors).ToList();
        var byLocation = source.Locations.ToDictionary(x => x.Location, x => x.Solicitors.Count, StringComparer.OrdinalIgnoreCase);
        var withContacts = allSolicitors.Count(x => !string.IsNullOrWhiteSpace(x.Phone) || !string.IsNullOrWhiteSpace(x.Email));
        var coverage = allSolicitors.Count == 0 ? 0 : Math.Round(withContacts * 100m / allSolicitors.Count, 2);

        var topRated = allSolicitors
            .Where(x => x.Rating is not null)
            .OrderByDescending(x => x.Rating)
            .ThenByDescending(x => x.ReviewCount ?? 0)
            .Take(5)
            .ToList();

        var previousKeys = previousRun?.Solicitors
            .Select(GetIdentityKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? [];

        var newSolicitors = allSolicitors
            .Where(x => !previousKeys.Contains(GetIdentityKey(x)))
            .ToList();

        return new SearchRunResult
        {
            RunId = source.RunId,
            CreatedAtUtc = source.CreatedAtUtc,
            RequestedLocations = source.RequestedLocations,
            Locations = source.Locations,
            Insights = new SearchInsights
            {
                SolicitorsByLocation = byLocation,
                ContactCoveragePct = coverage,
                TopRatedSolicitors = topRated,
                NewSolicitorsSincePreviousRun = newSolicitors
            }
        };
    }

    private static IReadOnlyList<string> NormalizeLocations(IReadOnlyList<string> locations)
    {
        return locations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetIdentityKey(SolicitorRecord record)
    {
        return $"{record.Name}|{record.SearchLocation}|{record.Phone}|{record.Address}";
    }

    private sealed record LocationScrapeOutcome(
        string Location,
        IReadOnlyList<SolicitorRecord>? Solicitors,
        Exception? Error);
}
