using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using LeadFinder.Domain.Models;

namespace LeadFinder.Infrastructure.Scraping;

public static partial class SolicitorsComHtmlParser
{
    private static readonly Regex H2NameRegex = H2Name();
    private static readonly Regex LinkMapRegex = LinkMap();
    private static readonly Regex AddressTagRegex = AddressTag();
    private static readonly Regex ReviewCountRegex = ReviewCount();
    private static readonly Regex EmailRegex = Email();
    private static readonly Regex WebsiteRegex = Website();
    private static readonly Regex GenericTagRegex = GenericTag();
    private static readonly Regex PhoneRegex = Phone();
    private static readonly Regex ProfileAnchorRegex = ProfileAnchor();

    public static IReadOnlyList<SolicitorRecord> Parse(string html, string searchLocation)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        var records = new List<SolicitorRecord>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var blocks = ExtractResultItemBlocks(html);
        foreach (var block in blocks)
        {
            var record = ParseResultItemBlock(block, searchLocation);
            if (record is null)
            {
                continue;
            }

            var key = $"{record.Name}|{Normalize(record.Phone)}|{Normalize(record.Address)}|{record.SearchLocation}";
            if (seen.Add(key))
            {
                records.Add(record);
            }
        }

        // Fallback parsing for unexpected page templates.
        if (records.Count == 0)
        {
            ParseFallbackAnchors(html, searchLocation, records, seen);
        }

        return records;
    }

    private static SolicitorRecord? ParseResultItemBlock(string block, string searchLocation)
    {
        var rawName = Normalize(StripTags(TryMatch(block, H2NameRegex)));
        var name = Normalize(Regex.Replace(rawName ?? string.Empty, @"\(\d+\)\s*$", string.Empty));
        if (!IsLikelySolicitorName(name))
        {
            return null;
        }

        var mapHref = TryMatch(block, LinkMapRegex, "href");
        var profileUrl = ToAbsoluteUrl(mapHref);
        var address = Normalize(StripTags(TryMatch(block, AddressTagRegex)));
        var listedLocation = TryInferLocation(address);

        var starFullCount = Regex.Matches(block, "star-full", RegexOptions.IgnoreCase).Count;
        var starHalfCount = Regex.Matches(block, "star-half", RegexOptions.IgnoreCase).Count;
        decimal? rating = starFullCount == 0 && starHalfCount == 0
            ? null
            : starFullCount + (starHalfCount > 0 ? 0.5m : 0m);

        var reviewCount = TryParseInt(TryMatch(block, ReviewCountRegex));
        var phoneFromTel = ExtractPhoneFromTel(block);
        var phone = Normalize(phoneFromTel ?? TryMatch(block, PhoneRegex));
        var website = Normalize(TryMatch(block, WebsiteRegex));
        var email = Normalize(TryMatch(block, EmailRegex));

        return new SolicitorRecord
        {
            Name = name!,
            SearchLocation = searchLocation,
            ListedLocation = listedLocation,
            Address = address,
            Phone = phone,
            Email = email,
            Website = website,
            Rating = rating,
            ReviewCount = reviewCount,
            ProfileUrl = profileUrl
        };
    }

    private static void ParseFallbackAnchors(
        string html,
        string searchLocation,
        ICollection<SolicitorRecord> records,
        ISet<string> seen)
    {
        var matches = ProfileAnchorRegex.Matches(html);
        foreach (Match match in matches)
        {
            var name = Normalize(StripTags(match.Groups["text"].Value));
            if (!IsLikelySolicitorName(name))
            {
                continue;
            }

            var snippet = ExtractSnippet(html, match.Index, 1500);
            var address = Normalize(StripTags(TryMatch(snippet, AddressTagRegex)));
            var phone = Normalize(TryMatch(snippet, PhoneRegex));
            var website = Normalize(TryMatch(snippet, WebsiteRegex));
            var email = Normalize(TryMatch(snippet, EmailRegex));
            var reviewCount = TryParseInt(TryMatch(snippet, ReviewCountRegex));
            var key = $"{name}|{phone}|{address}|{searchLocation}";
            if (!seen.Add(key))
            {
                continue;
            }

            records.Add(new SolicitorRecord
            {
                Name = name!,
                SearchLocation = searchLocation,
                ListedLocation = TryInferLocation(address),
                Address = address,
                Phone = phone,
                Email = email,
                Website = website,
                Rating = null,
                ReviewCount = reviewCount,
                ProfileUrl = ToAbsoluteUrl(match.Groups["href"].Value)
            });
        }
    }

    private static IReadOnlyList<string> ExtractResultItemBlocks(string html)
    {
        var blocks = new List<string>();
        const string marker = "class=\"result-item\"";
        var searchFrom = 0;

        while (true)
        {
            var markerIndex = html.IndexOf(marker, searchFrom, StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                break;
            }

            var divStart = html.LastIndexOf("<div", markerIndex, StringComparison.OrdinalIgnoreCase);
            if (divStart < 0)
            {
                break;
            }

            var index = divStart;
            var depth = 0;
            while (index < html.Length)
            {
                var openIndex = html.IndexOf("<div", index, StringComparison.OrdinalIgnoreCase);
                var closeIndex = html.IndexOf("</div>", index, StringComparison.OrdinalIgnoreCase);

                if (openIndex >= 0 && (openIndex < closeIndex || closeIndex < 0))
                {
                    depth++;
                    index = openIndex + 4;
                    continue;
                }

                if (closeIndex >= 0)
                {
                    depth--;
                    index = closeIndex + 6;
                    if (depth == 0)
                    {
                        blocks.Add(html.Substring(divStart, index - divStart));
                        searchFrom = index;
                        break;
                    }
                    continue;
                }

                break;
            }

            if (index >= html.Length)
            {
                break;
            }
        }

        return blocks;
    }

    private static string? ExtractPhoneFromTel(string block)
    {
        var telMatch = Regex.Match(block, @"href\s*=\s*[""']tel:(?<value>[^""']+)[""']", RegexOptions.IgnoreCase);
        return telMatch.Success ? telMatch.Groups["value"].Value : null;
    }

    private static string ExtractSnippet(string html, int index, int radius)
    {
        var start = Math.Max(0, index - radius);
        var length = Math.Min(html.Length - start, radius * 2);
        return html.Substring(start, length);
    }

    private static string? TryInferLocation(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var locations = new[]
        {
            "London", "Manchester", "Birmingham", "Leeds", "Sheffield", "Bradford", "Liverpool", "Bristol", "Nottingham"
        };

        return locations.FirstOrDefault(location =>
            address.Contains(location, StringComparison.OrdinalIgnoreCase));
    }

    private static string? TryMatch(string source, Regex regex, string groupName = "value")
    {
        var match = regex.Match(source);
        if (!match.Success)
        {
            return null;
        }

        return match.Groups[groupName].Success ? match.Groups[groupName].Value : match.Value;
    }

    private static string? ToAbsoluteUrl(string? href)
    {
        if (string.IsNullOrWhiteSpace(href) || href == "#")
        {
            return null;
        }

        return Uri.TryCreate(href, UriKind.Absolute, out var absolute) 
            ? absolute.ToString() 
            : $"https://www.solicitors.com{href}";
    }

    private static string StripTags(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var withoutTags = GenericTagRegex.Replace(input, " ");
        return WebUtility.HtmlDecode(withoutTags);
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) 
            ? null 
            : Regex.Replace(value, @"\s+", " ").Trim();
    }

    private static bool IsLikelySolicitorName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length < 3 || name.Length > 120)
        {
            return false;
        }

        var lower = name.ToLowerInvariant();
        if (lower.Contains("search") ||
            lower.Contains("home") ||
            lower.Contains("contact") ||
            lower.Contains("login") ||
            lower.Contains("register") ||
            lower.Contains("quote") ||
            lower.Contains("advice"))
        {
            return false;
        }

        return Regex.IsMatch(name, @"[A-Za-z]{2,}");
    }

    private static int? TryParseInt(string? value)
    {
        var digits = Regex.Match(value ?? string.Empty, @"\d+").Value;
        if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            return result;
        }

        return null;
    }

    [GeneratedRegex(@"<span[^>]*class\s*=\s*[""'][^""']*\bh2\b[^""']*[""'][^>]*>(?<value>.*?)</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex H2Name();

    [GeneratedRegex(@"<a(?=[^>]*\bclass\s*=\s*[""'][^""']*\blink-map\b[^""']*[""'])(?=[^>]*\bhref\s*=\s*[""'](?<href>[^""']+)[""'])[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LinkMap();

    [GeneratedRegex(@"<address[^>]*>(?<value>.*?)</address>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex AddressTag();

    [GeneratedRegex(@"\((?<value>\d+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex ReviewCount();

    [GeneratedRegex(@"(?<value>[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,})", RegexOptions.IgnoreCase)]
    private static partial Regex Email();

    [GeneratedRegex(@"<a[^>]*href\s*=\s*[""'](?<value>https?://[^""']+)[""'][^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Website();

    [GeneratedRegex(@"(?<value>(?:\+44|0)\s?\d[\d\s]{7,13}\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Phone();

    [GeneratedRegex(@"<a[^>]*href\s*=\s*[""'](?<href>/[^""'#>]*\.html)[^""']*[""'][^>]*>(?<text>.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ProfileAnchor();

    [GeneratedRegex("<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex GenericTag();
}
