using System.Net;
using System.Text.RegularExpressions;

namespace AlbiKatalog.Scraper;

public sealed record ParsedPage(string Title, List<string> BnlUrls, List<string> ImageUrls);

public static partial class ProductPageParser
{
    [GeneratedRegex(@"<h1[^>]*>(.*?)</h1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex H1();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"href=""(https://albidownload\.eu/[^""]+?\.bnl)""", RegexOptions.IgnoreCase)]
    private static partial Regex BnlHref();

    // Next.js payload: \"images\":[\"/ver/…jpg\",\"/ver/…jpg\"]  (quotes may be escaped)
    [GeneratedRegex(@"\\?""images\\?"":\[(.*?)\]", RegexOptions.Singleline)]
    private static partial Regex ImagesArray();

    [GeneratedRegex(@"\\?""(/[^""\\]+)\\?""")]
    private static partial Regex ImageItem();

    [GeneratedRegex(@"_(\d{3,5})\.bnl$", RegexOptions.IgnoreCase)]
    private static partial Regex NumberSuffix();

    // Some newer files put the number first, e.g. "4019_elementarz_przedszkolaka.bnl".
    [GeneratedRegex(@"^(\d{3,5})_.*\.bnl$", RegexOptions.IgnoreCase)]
    private static partial Regex NumberPrefix();

    /// <summary>Returns null when the page contains no .bnl file (it is not a book page).</summary>
    public static ParsedPage? Parse(string html, Uri pageUrl)
    {
        var bnl = BnlHref().Matches(html)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (bnl.Count == 0) return null;

        var h1 = H1().Match(html);
        var title = h1.Success
            ? WebUtility.HtmlDecode(Tag().Replace(h1.Groups[1].Value, "")).Trim()
            : pageUrl.AbsolutePath.Trim('/');

        var images = new List<string>();
        var arr = ImagesArray().Match(html);
        if (arr.Success)
        {
            images = ImageItem().Matches(arr.Groups[1].Value)
                .Select(m => new Uri(pageUrl, m.Groups[1].Value).AbsoluteUri)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        return new ParsedPage(title, bnl, images);
    }

    public static string FileNameFromUrl(string url) =>
        Uri.UnescapeDataString(new Uri(url).Segments[^1]);

    public static string? NumberFromFileName(string fileName)
    {
        var m = NumberSuffix().Match(fileName);
        if (!m.Success) m = NumberPrefix().Match(fileName);
        return m.Success ? m.Groups[1].Value : null;
    }

    public static string SlugFromUrl(string pageUrl) =>
        new Uri(pageUrl).AbsolutePath.Trim('/');
}
