using LeadFinder.Application.Abstractions;
using LeadFinder.Domain.Models;
using Microsoft.Extensions.Caching.Memory;

namespace LeadFinder.Infrastructure.Caching;

public sealed class LocationReportMemoryCache(IMemoryCache cache) : ILocationReportCache
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);
    private const string Prefix = "location-report:";

    public ValueTask<IReadOnlyList<SolicitorRecord>?> GetAsync(string location, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cache.TryGetValue(GetKey(location), out IReadOnlyList<SolicitorRecord>? value);
        return ValueTask.FromResult(value);
    }

    public ValueTask SetAsync(string location, IReadOnlyList<SolicitorRecord> solicitors, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cache.Set(GetKey(location), solicitors, CacheTtl);
        return ValueTask.CompletedTask;
    }

    private static string GetKey(string location)
    {
        return $"{Prefix}{location.Trim().ToLowerInvariant()}";
    }
}
