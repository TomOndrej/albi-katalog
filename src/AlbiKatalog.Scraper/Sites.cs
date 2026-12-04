namespace AlbiKatalog.Scraper;

/// <summary>An Albi website that publishes .bnl files for the talking pen.</summary>
public sealed record SiteConfig(string Id, string BaseUrl)
{
    public string SitemapUrl => BaseUrl + "/sitemap.xml";
    public string Host => new Uri(BaseUrl).Host;
}

public static class Sites
{
    public static readonly SiteConfig Cz = new("cz", "https://www.kouzelnecteni.cz");
    public static readonly SiteConfig Pl = new("pl", "https://www.czytajzalbikiem.pl");
    /// <summary>International site with the English Tolki edition.</summary>
    public static readonly SiteConfig Eu = new("eu", "https://www.albi.eu");

    public static IReadOnlyList<SiteConfig> All { get; } = [Cz, Pl, Eu];

    public static SiteConfig? Find(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}
