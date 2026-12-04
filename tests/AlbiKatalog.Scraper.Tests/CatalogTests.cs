using System.Security.Cryptography;
using AlbiKatalog.Scraper;

namespace AlbiKatalog.Scraper.Tests;

public class CatalogTests
{
    private static readonly SitemapEntry Entry =
        new("https://www.kouzelnecteni.cz/some-book", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

    private static BookFile F(string url, string? sha) => new()
    {
        FileName = ProductPageParser.FileNameFromUrl(url),
        Url = url,
        Size = 10,
        Sha256 = sha,
    };

    [Fact]
    public void BuildBook_MergesSameContentIntoAltUrls()
    {
        var book = CatalogUpdater.BuildBook(Entry, "Book", ["https://x/c.jpg", "https://x/1.jpg"],
        [
            F("https://albidownload.eu/b/book_1234.bnl", "aa"),
            F("https://albidownload.eu/a/book_1234.bnl", "aa"),
            F("https://albidownload.eu/c/other.bnl", "bb"),
        ]);

        Assert.Equal("some-book", book.Id);
        Assert.Equal("1234", book.Number);
        Assert.Equal("https://x/c.jpg", book.CoverUrl);
        Assert.Equal(["https://x/1.jpg"], book.ImageUrls);
        Assert.Equal(2, book.Files.Count);
        var merged = book.Files.Single(f => f.Sha256 == "aa");
        Assert.Equal("https://albidownload.eu/a/book_1234.bnl", merged.Url);
        Assert.Equal(["https://albidownload.eu/b/book_1234.bnl"], merged.AltUrls);
    }

    [Fact]
    public void BuildBook_DoesNotMergeFilesWithoutHash()
    {
        var book = CatalogUpdater.BuildBook(Entry, "Book", [],
            [F("https://albidownload.eu/a/x.bnl", null), F("https://albidownload.eu/b/x.bnl", null)]);
        Assert.Equal(2, book.Files.Count);
        Assert.Null(book.CoverUrl);
    }

    [Fact]
    public void Json_RoundTrip_IsStableAndKeepsCzech()
    {
        var c = new Catalog
        {
            GeneratedAt = new DateTimeOffset(2026, 12, 2, 4, 0, 0, TimeSpan.Zero),
            CheckedAt = new DateTimeOffset(2026, 12, 2, 4, 0, 0, TimeSpan.Zero),
            Books = [CatalogUpdater.BuildBook(Entry, "Velká kniha her", [], [F("https://albidownload.eu/a/x.bnl", "aa")])],
        };
        var json = CatalogJson.Serialize(c);
        Assert.Contains("Velká kniha her", json);
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Equal(json, CatalogJson.Serialize(CatalogJson.Deserialize(json)));
    }

    [Fact]
    public void Fingerprint_IgnoresTimestamps()
    {
        var a = new Catalog { GeneratedAt = DateTimeOffset.UnixEpoch, CheckedAt = DateTimeOffset.UnixEpoch };
        var b = a with { GeneratedAt = DateTimeOffset.UtcNow, CheckedAt = DateTimeOffset.UtcNow };
        Assert.Equal(CatalogJson.ContentFingerprint(a), CatalogJson.ContentFingerprint(b));
    }

    [Fact]
    public void Fingerprint_DiffersBySource()
    {
        var a = new Catalog { Source = Sites.Cz.BaseUrl };
        Assert.NotEqual(CatalogJson.ContentFingerprint(a), CatalogJson.ContentFingerprint(a with { Source = Sites.Pl.BaseUrl }));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(FileHasher.PrefixSize)]
    [InlineData(FileHasher.PrefixSize + 1)]
    [InlineData(FileHasher.HeadSize)]
    [InlineData(FileHasher.HeadSize * 3 + 17)]
    public async Task Hasher_FullHeadAndPrefix(int length)
    {
        var data = new byte[length];
        new Random(42).NextBytes(data);
        var h = await FileHasher.HashAsync(new MemoryStream(data), CancellationToken.None);

        static string Sha(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
        Assert.Equal(length, h.Length);
        Assert.Equal(Sha(data), h.Sha256);
        Assert.Equal(Sha(data.AsSpan(0, Math.Min(length, FileHasher.HeadSize))), h.HeadSha256);
        Assert.Equal(Sha(data.AsSpan(0, Math.Min(length, FileHasher.PrefixSize))), h.PrefixSha256);
    }
}
