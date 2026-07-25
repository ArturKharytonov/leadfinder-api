using System.ComponentModel.DataAnnotations;

namespace LeadFinder.Api.Contracts;

public sealed class SearchRunRequest
{
    [MinLength(1)]
    public List<string> Locations { get; init; } = new();
}
