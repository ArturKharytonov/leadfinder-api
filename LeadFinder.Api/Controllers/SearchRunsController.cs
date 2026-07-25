using LeadFinder.Api.Contracts;
using LeadFinder.Application.Exceptions;
using LeadFinder.Application.Services;
using LeadFinder.Domain.Constants;
using LeadFinder.Domain.Models;
using Microsoft.AspNetCore.Mvc;

namespace LeadFinder.Api.Controllers;

[ApiController]
[Route("api/search-runs")]
public sealed class SearchRunsController(ISearchRunService searchRunService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SearchRunRequest? request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var locations = request?.Locations.Count > 0 ? request.Locations : DefaultLocations.All;
        QueuedSearchRun queued;
        try
        {
            queued = await searchRunService.EnqueueAsync(locations, idempotencyKey, cancellationToken);
        }
        catch (IdempotencyConflictException ex)
        {
            return Conflict(new { message = ex.Message });
        }

        return AcceptedAtAction(
            nameof(GetById),
            new { runId = queued.RunId },
            new
            {
                runId = queued.RunId,
                status = queued.Status.ToString(),
                createdAtUtc = queued.CreatedAtUtc,
                idempotencyKey = queued.IdempotencyKey,
                replayed = queued.WasReplayed
            });
    }

    [HttpGet]
    public async Task<IActionResult> GetRecent([FromQuery] int take = 10, CancellationToken cancellationToken = default)
    {
        var clampedTake = Math.Clamp(take, 1, 50);
        var runs = await searchRunService.GetRecentRunsAsync(clampedTake, cancellationToken);
        return Ok(runs);
    }

    [HttpGet("{runId:guid}")]
    public async Task<IActionResult> GetById(Guid runId, CancellationToken cancellationToken)
    {
        var result = await searchRunService.GetRunAsync(runId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
