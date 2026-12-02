using System.Globalization;
using System.Xml.Linq;

namespace AlbiKatalog.Scraper;

public sealed record SitemapEntry(string Url, DateTimeOffset? LastMod);

public static class SitemapReader
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    public static List<SitemapEntry> Parse(string xml, string host)
    {
        var doc = XDocument.Parse(xml);
        var result = new List<SitemapEntry>();
        foreach (var url in doc.Descendants(Ns + "url"))
        {
            var loc = url.Element(Ns + "loc")?.Value.Trim();
            if (string.IsNullOrEmpty(loc) || !Uri.TryCreate(loc, UriKind.Absolute, out var uri)) continue;
            if (!string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase)) continue;

            DateTimeOffset? lastMod = null;
            var lm = url.Element(Ns + "lastmod")?.Value.Trim();
            if (lm is not null && DateTimeOffset.TryParse(lm, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
                lastMod = parsed;

            result.Add(new SitemapEntry(loc, lastMod));
        }
        return result.DistinctBy(e => e.Url).ToList();
    }
}
