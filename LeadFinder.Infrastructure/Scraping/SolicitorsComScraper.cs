using System.Text.RegularExpressions;
using LeadFinder.Application.Abstractions;
using LeadFinder.Domain.Models;
using Microsoft.Extensions.Logging;

namespace LeadFinder.Infrastructure.Scraping;

public sealed class SolicitorsComScraper(HttpClient httpClient, ILogger<SolicitorsComScraper> logger) : ISolicitorScraper
{
    private static readonly Uri BaseUri = new("https://www.solicitors.com/");

    public async Task<IReadOnlyList<SolicitorRecord>> ScrapeLocationAsync(string location, CancellationToken cancellationToken)
    {
        var locationUri = BuildLocationUri(location);
        var locationHtml = await GetStringSafeAsync(locationUri, cancellationToken);
        if (!string.IsNullOrWhiteSpace(locationHtml))
        {
            var parsed = SolicitorsComHtmlParser.Parse(locationHtml, location);
            if (parsed.Count > 0)
            {
                return parsed;
            }
        }

        logger.LogWarning("No solicitors parsed for {Location}.", location);
        return [];
    }

    private static Uri BuildLocationUri(string location)
    {
        var normalized = location.Trim().ToLowerInvariant();
        var collapsed = Regex.Replace(normalized, @"\s+", "-");
        var slug = Regex.Replace(collapsed, @"[^a-z0-9-]", string.Empty).Trim('-');
        return new Uri(BaseUri, $"{slug}-solicitors.html");
    }

    private async Task<string?> GetStringSafeAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Request to {Url} failed: {Status}", uri, response.StatusCode);
                return null;
            }

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Request to {Url} threw exception.", uri);
            return null;
        }
    }
}
