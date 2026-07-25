namespace LeadFinder.Domain.Models;

public enum SearchRunStatus
{
    Pending = 0,
    Running = 1,
    Completed = 2,
    Failed = 3
}

public sealed class SearchRunResult
{
    public required Guid RunId { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required IReadOnlyList<string> RequestedLocations { get; init; }
    public required IReadOnlyList<LocationSearchResult> Locations { get; init; }
    public required SearchInsights Insights { get; init; }
    public int TotalSolicitors => Locations.Sum(x => x.Solicitors.Count);
}

public sealed class LocationSearchResult
{
    public required string Location { get; init; }
    public required IReadOnlyList<SolicitorRecord> Solicitors { get; init; }
    public string? Error { get; init; }
}

public sealed class SearchInsights
{
    public required Dictionary<string, int> SolicitorsByLocation { get; init; }
    public required decimal ContactCoveragePct { get; init; }
    public required IReadOnlyList<SolicitorRecord> TopRatedSolicitors { get; init; }
    public required IReadOnlyList<SolicitorRecord> NewSolicitorsSincePreviousRun { get; init; }
}

public sealed class StoredSearchRun
{
    public required Guid RunId { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required IReadOnlyList<string> RequestedLocations { get; init; }
    public required IReadOnlyList<SolicitorRecord> Solicitors { get; init; }
}

public sealed class QueuedSearchRun
{
    public required Guid RunId { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required IReadOnlyList<string> RequestedLocations { get; init; }
    public required SearchRunStatus Status { get; init; }
    public bool WasReplayed { get; init; }
    public string? IdempotencyKey { get; init; }
}

public sealed class LocationRunProgress
{
    public required string Location { get; init; }
    public required SearchRunStatus Status { get; init; }
    public string? Error { get; init; }
}

public sealed class SearchRunProgress
{
    public required Guid RunId { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required SearchRunStatus Status { get; init; }
    public DateTimeOffset? StartedAtUtc { get; init; }
    public DateTimeOffset? CompletedAtUtc { get; init; }
    public string? Error { get; init; }
    public required IReadOnlyList<string> RequestedLocations { get; init; }
    public required IReadOnlyList<LocationRunProgress> LocationProgress { get; init; }
    public SearchRunResult? Result { get; init; }
}
