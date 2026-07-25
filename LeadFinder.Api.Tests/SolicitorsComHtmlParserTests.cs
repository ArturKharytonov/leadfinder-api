using LeadFinder.Infrastructure.Scraping;

namespace LeadFinder.Api.Tests;

public class SolicitorsComHtmlParserTests
{
    [Fact]
    public void Parse_ExtractsExpectedFields_FromListingSnippet()
    {
        var html = """
                   <div class="result-item">
                       <div class="top-holder">
                           <span class="h2">Acme Legal LLP<span class="rev-results"><div class="star-full rating-lrg"></div><div class="star-full rating-lrg"></div><div class="star-full rating-lrg"></div><div class="star-full rating-lrg"></div><div class="star-half rating-lrg"></div> (38)</span></span>
                           <div class="phone-block mobile-hidden">
                               <span>Phone:</span>
                               <a rel="noindex" href="tel:02077039222">020 7703 9222</a>
                           </div>
                       </div>
                       <a href="/acme-legal-llp.html" class="link-map"><address>123 Market Street, Manchester</address></a>
                       <ul class="list-item">
                           <li><a target="_blank" href="http://acmelegal.co.uk" rel="nofollow">Website</a></li>
                       </ul>
                   </div>
                   """;

        var parsed = SolicitorsComHtmlParser.Parse(html, "Manchester");

        Assert.Single(parsed);
        var solicitor = parsed[0];
        Assert.Equal("Acme Legal LLP", solicitor.Name);
        Assert.Equal("Manchester", solicitor.SearchLocation);
        Assert.Equal("02077039222", solicitor.Phone);
        Assert.Null(solicitor.Email);
        Assert.Equal(4.5m, solicitor.Rating);
        Assert.Equal(38, solicitor.ReviewCount);
        Assert.Contains("acme-legal-llp.html", solicitor.ProfileUrl);
    }
}
