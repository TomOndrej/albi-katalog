using AlbiKatalog.Scraper;

namespace AlbiKatalog.Scraper.Tests;

public class ParserTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static ParsedPage? ParsePage(string slug) =>
        ProductPageParser.Parse(Fixture(slug + ".html"), new Uri("https://www.kouzelnecteni.cz/" + slug));

    private static ParsedPage? ParseSitePage(SiteConfig site, string slug) =>
        ProductPageParser.Parse(Fixture($"{site.Id}-{slug}.html"), new Uri($"{site.BaseUrl}/{slug}"));

    [Fact]
    public void VelkaKnihaHer_TitleFileAndImages()
    {
        var p = ParsePage("velka-kniha-her")!;
        Assert.Equal("Velká kniha her", p.Title);
        Assert.Equal(["https://albidownload.eu/file/edee/2026/09/velka-kniha-her_3810.bnl"], p.BnlUrls);
        Assert.Equal("https://www.kouzelnecteni.cz/ver/1730729981449/file/edee/2024/11/66176.jpg", p.ImageUrls[0]);
        Assert.True(p.ImageUrls.Count > 1);
    }

    [Fact]
    public void Betlem_NewBnl()
    {
        var p = ParsePage("betlem-interaktivni-3d-model")!;
        Assert.Equal("Betlém - Interaktivní 3D model", p.Title);
        Assert.Equal(["https://albidownload.eu/file/edee/2026/10/betlem_4107.bnl"], p.BnlUrls);
        Assert.EndsWith("/85017.jpg", p.ImageUrls[0]);
    }

    [Fact]
    public void PlPage_TitleFileAndImages()
    {
        var p = ParseSitePage(Sites.Pl, "ksiazka-wszechswiat")!;
        Assert.Equal("Wszechświat", p.Title);
        Assert.Equal(["https://albidownload.eu/file/edee/2025/11/wszechswiat-ksiazka_3034.bnl"], p.BnlUrls);
        Assert.StartsWith("https://www.czytajzalbikiem.pl/ver/", p.ImageUrls[0]);
        Assert.True(p.ImageUrls.Count > 1);
    }

    [Fact]
    public void PlPage_NumberPrefixedFileName()
    {
        var p = ParseSitePage(Sites.Pl, "ksiazka-elementarz-przedszkolaka")!;
        Assert.Equal("Elementarz przedszkolaka", p.Title);
        Assert.Equal("4019", ProductPageParser.NumberFromFileName(ProductPageParser.FileNameFromUrl(p.BnlUrls.Single())));
    }

    [Fact]
    public void EuTolkiPage_TitleFileAndImages()
    {
        var p = ParseSitePage(Sites.Eu, "tolki-animal-kingdoms")!;
        Assert.Equal("Tolki - Animal Kingdoms", p.Title);
        Assert.Equal(["https://albidownload.eu/file/edee/edeeshop/aeu/product/prilohy/17309/animal-kingdoms_3230.bnl"], p.BnlUrls);
        Assert.Equal("https://www.albi.eu/ver/1760184392270/file/edee/edeeshop/aeu/product/hlavni-motiv/17309/17309.jpg", p.ImageUrls[0]);
        Assert.Equal(4, p.ImageUrls.Count);
    }

    [Fact]
    public void NonBookPage_ReturnsNull_EvenWithBrokenUndefinedLink()
    {
        Assert.Null(ParsePage("o-albi"));
    }

    [Theory]
    [InlineData("velka-kniha-her_3810.bnl", "3810")]
    [InlineData("doprava.bnl", null)]
    [InlineData("na_farme_2.bnl", null)]
    [InlineData("Casopis9_3568.BNL", "3568")]
    [InlineData("4019_elementarz_przedszkolaka.bnl", "4019")]
    [InlineData("2_3456.bnl", "3456")]
    [InlineData("12_abc.bnl", null)]
    public void NumberFromFileName(string file, string? expected) =>
        Assert.Equal(expected, ProductPageParser.NumberFromFileName(file));

    [Fact]
    public void FileNameIsUrlDecoded() =>
        Assert.Equal("Bagr Mates_3557.bnl",
            ProductPageParser.FileNameFromUrl("https://albidownload.eu/file/x/Bagr%20Mates_3557.bnl"));

    [Fact]
    public void Sitemap_FiltersHostAndDuplicates()
    {
        var entries = SitemapReader.Parse(Fixture("sitemap.xml"), "www.kouzelnecteni.cz");
        Assert.Equal(3, entries.Count);
        Assert.DoesNotContain(entries, e => e.Url.Contains("otherdomain"));
        Assert.Equal(new DateTimeOffset(2026, 9, 26, 10, 0, 0, TimeSpan.Zero),
            entries.Single(e => e.Url.EndsWith("/velka-kniha-her")).LastMod);
        Assert.Null(entries.Single(e => e.Url.EndsWith("/no-lastmod")).LastMod);
    }

    [Fact]
    public void Sitemap_FiltersByPlHost()
    {
        var entries = SitemapReader.Parse(Fixture("sitemap-pl.xml"), Sites.Pl.Host);
        Assert.Equal(["https://www.czytajzalbikiem.pl/o-albiku", "https://www.czytajzalbikiem.pl/ksiazka-wszechswiat"],
            entries.Select(e => e.Url));
    }
}
