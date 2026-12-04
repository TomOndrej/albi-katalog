using AlbiKatalog.Scraper;

namespace AlbiKatalog.Scraper.Tests;

public class SitesTests
{
    [Theory]
    [InlineData("cz", "https://www.kouzelnecteni.cz/sitemap.xml", "www.kouzelnecteni.cz")]
    [InlineData("PL", "https://www.czytajzalbikiem.pl/sitemap.xml", "www.czytajzalbikiem.pl")]
    [InlineData("eu", "https://www.albi.eu/sitemap.xml", "www.albi.eu")]
    public void Find_KnownSite(string id, string sitemap, string host)
    {
        var site = Sites.Find(id)!;
        Assert.Equal(sitemap, site.SitemapUrl);
        Assert.Equal(host, site.Host);
    }

    [Theory]
    [InlineData("sk")]
    [InlineData("")]
    public void Find_UnknownSite_ReturnsNull(string id) => Assert.Null(Sites.Find(id));

    [Fact]
    public void Ids_AreUnique() =>
        Assert.Equal(Sites.All.Count, Sites.All.Select(s => s.Id).Distinct().Count());
}
