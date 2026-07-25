namespace LeadFinder.Domain.Models;

public sealed class SolicitorRecord
{
    public required string Name { get; init; }
    public required string SearchLocation { get; init; }
    public string? ListedLocation { get; init; }
    public string? Address { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Website { get; init; }
    public decimal? Rating { get; init; }
    public int? ReviewCount { get; init; }
    public string? ProfileUrl { get; init; }
}
