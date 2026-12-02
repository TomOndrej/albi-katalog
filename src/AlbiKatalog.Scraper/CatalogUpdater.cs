namespace AlbiKatalog.Scraper;

public sealed record UpdateOptions
{
    public bool Full { get; init; }
    public string? LocalCache { get; init; }
    public long? MaxHashBytes { get; init; }
    public string SitemapUrl { get; init; } = "https://www.kouzelnecteni.cz/sitemap.xml";
    public string Host { get; init; } = "www.kouzelnecteni.cz";
    /// <summary>Fraction of page fetches that may fail before the run is considered failed.</summary>
    public double MaxPageFailureRatio { get; init; } = 0.2;
}

public sealed class CatalogUpdater(PoliteHttp http, UpdateOptions options, TextWriter log)
{
    private long _hashedBytes;
    public int PagesFetched { get; private set; }
    public int FilesHashed { get; private set; }

    /// <summary>Builds the new catalog content (without timestamps; the caller fills them in).</summary>
    public async Task<Catalog> BuildAsync(Catalog? previous, CancellationToken ct)
    {
        var sitemap = SitemapReader.Parse(await http.GetStringAsync(options.SitemapUrl, ct), options.Host);
        log.WriteLine($"Sitemap: {sitemap.Count} URLs.");

        var prevBooks = previous?.Books.ToDictionary(b => b.PageUrl, StringComparer.Ordinal) ?? [];
        var prevFiles = (previous?.Books ?? [])
            .SelectMany(b => b.Files)
            .SelectMany(f => f.AltUrls.Prepend(f.Url).Select(u => (Url: u, File: f)))
            .GroupBy(x => x.Url, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().File, StringComparer.Ordinal);
        // Pages not in the catalog (not books) only need to be refetched when they changed since the last check.
        var nonBookSince = previous?.CheckedAt.AddDays(-2);

        var pages = new List<(SitemapEntry Entry, Book? Prev, bool Fetch)>();
        foreach (var e in sitemap)
        {
            prevBooks.TryGetValue(e.Url, out var pb);
            bool fetch = options.Full || previous is null || e.LastMod is null || (pb is not null
                ? pb.PageLastmod is null || e.LastMod > pb.PageLastmod
                : e.LastMod > nonBookSince);
            pages.Add((e, pb, fetch));
        }

        var toFetch = pages.Where(p => p.Fetch).ToList();
        log.WriteLine($"Fetching {toFetch.Count} pages ({(options.Full ? "full crawl" : "changed only")}).");

        var failures = 0;
        var fetched = await Task.WhenAll(toFetch.Select(async p =>
        {
            try
            {
                var html = await http.GetStringAsync(p.Entry.Url, ct);
                return (p.Entry, p.Prev, Parsed: ProductPageParser.Parse(html, new Uri(p.Entry.Url)), Ok: true);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
            {
                Interlocked.Increment(ref failures);
                log.WriteLine($"  ! {p.Entry.Url}: {ex.Message}");
                return (p.Entry, p.Prev, Parsed: (ParsedPage?)null, Ok: false);
            }
        }));
        PagesFetched = toFetch.Count - failures;

        if (toFetch.Count > 0 && failures > Math.Max(2, toFetch.Count * options.MaxPageFailureRatio))
            throw new InvalidOperationException($"Failed to fetch {failures} of {toFetch.Count} pages.");

        // Book skeletons: (page, title, images, file URLs)
        var skeletons = new List<(SitemapEntry Entry, string Title, List<string> Images, List<string> Urls)>();
        foreach (var p in pages.Where(p => !p.Fetch && p.Prev is not null))
            skeletons.Add((p.Entry, p.Prev!.Title, PrevImages(p.Prev), PrevUrls(p.Prev)));
        foreach (var f in fetched)
        {
            if (f.Parsed is not null)
                skeletons.Add((f.Entry, f.Parsed.Title, f.Parsed.ImageUrls, f.Parsed.BnlUrls));
            else if (!f.Ok && f.Prev is not null)
                skeletons.Add((f.Entry with { LastMod = f.Prev.PageLastmod }, f.Prev.Title, PrevImages(f.Prev), PrevUrls(f.Prev)));
        }

        // HEAD every unique file (PoliteHttp limits concurrency).
        var urls = skeletons.SelectMany(s => s.Urls).Distinct(StringComparer.Ordinal).ToList();
        log.WriteLine($"Checking {urls.Count} files (HEAD).");
        var heads = (await Task.WhenAll(urls.Select(async u =>
        {
            try { return (Url: u, Head: (HeadResult?)await http.HeadAsync(u, ct)); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
            {
                log.WriteLine($"  ! HEAD {u}: {ex.Message}");
                return (Url: u, Head: (HeadResult?)null);
            }
        }))).ToDictionary(x => x.Url, x => x.Head, StringComparer.Ordinal);

        // Hashes: reuse from the previous catalog, otherwise compute them (sequentially, one file at a time).
        var resolved = new Dictionary<string, BookFile>(StringComparer.Ordinal);
        foreach (var u in urls)
        {
            prevFiles.TryGetValue(u, out var pf);
            resolved[u] = await ResolveFileAsync(u, heads[u], pf, ct);
        }

        var books = skeletons
            .Select(s => BuildBook(s.Entry, s.Title, s.Images, s.Urls.Select(u => resolved[u])))
            .OrderBy(b => b.Id, StringComparer.Ordinal)
            .ToList();

        return new Catalog { Books = books };
    }

    private static List<string> PrevImages(Book b) =>
        b.CoverUrl is null ? [.. b.ImageUrls] : [b.CoverUrl, .. b.ImageUrls];

    private static List<string> PrevUrls(Book b) =>
        b.Files.SelectMany(f => f.AltUrls.Prepend(f.Url)).ToList();

    internal static Book BuildBook(SitemapEntry entry, string title, List<string> images, IEnumerable<BookFile> files)
    {
        // Same content (sha256) within one book = one entry; the other URLs go to AltUrls.
        var merged = files
            .GroupBy(f => f.Sha256 ?? "url:" + f.Url, StringComparer.Ordinal)
            .Select(g =>
            {
                var ordered = g.OrderBy(f => f.Url, StringComparer.Ordinal).ToList();
                return ordered[0] with
                {
                    AltUrls = ordered.Skip(1).Select(f => f.Url).Distinct(StringComparer.Ordinal).ToList(),
                };
            })
            .OrderBy(f => f.FileName, StringComparer.Ordinal)
            .ThenBy(f => f.Url, StringComparer.Ordinal)
            .ToList();

        return new Book
        {
            Id = ProductPageParser.SlugFromUrl(entry.Url),
            Title = title,
            Number = merged.Select(f => ProductPageParser.NumberFromFileName(f.FileName)).FirstOrDefault(n => n is not null),
            PageUrl = entry.Url,
            PageLastmod = entry.LastMod,
            CoverUrl = images.FirstOrDefault(),
            ImageUrls = images.Skip(1).ToList(),
            Files = merged,
        };
    }

    private async Task<BookFile> ResolveFileAsync(string url, HeadResult? head, BookFile? prev, CancellationToken ct)
    {
        var fileName = ProductPageParser.FileNameFromUrl(url);

        if (head is null) // HEAD failed – fall back to what we already know
            return prev is not null
                ? prev with { FileName = fileName, Url = url, AltUrls = [] }
                : new BookFile { FileName = fileName, Url = url };

        var file = new BookFile
        {
            FileName = fileName,
            Url = url,
            Size = head.Size,
        };

        // Same URL and the exact same size => same content (see BookFile for why dates are not used).
        // A missing hash (e.g. a field added to the catalog later) forces a recompute.
        if (prev is { Sha256: not null, HeadSha256: not null, PrefixSha256: not null } &&
            head.Size is not null && prev.Size == head.Size)
            return file with { Sha256 = prev.Sha256, HeadSha256 = prev.HeadSha256, PrefixSha256 = prev.PrefixSha256 };

        var hashes = await TryHashAsync(url, fileName, head.Size, ct);
        return hashes is null
            ? file
            : file with { Sha256 = hashes.Sha256, HeadSha256 = hashes.HeadSha256, PrefixSha256 = hashes.PrefixSha256 };
    }

    private async Task<FileHashes?> TryHashAsync(string url, string fileName, long? size, CancellationToken ct)
    {
        if (options.LocalCache is not null && size is not null)
        {
            var local = Path.Combine(options.LocalCache, fileName);
            if (File.Exists(local) && new FileInfo(local).Length == size)
            {
                await using var fs = new FileStream(local, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true);
                var h = await FileHasher.HashAsync(fs, ct);
                FilesHashed++;
                log.WriteLine($"  # {fileName} ({size / 1048576} MB) – local file");
                return h;
            }
        }

        if (options.MaxHashBytes is { } max && _hashedBytes + (size ?? 0) > max)
        {
            log.WriteLine($"  - {fileName}: skipped, hash download limit reached");
            return null;
        }

        try
        {
            var h = await http.StreamAsync(url, s => FileHasher.HashAsync(s, ct), ct);
            _hashedBytes += h.Length;
            if (size is not null && h.Length != size)
            {
                log.WriteLine($"  ! {fileName}: downloaded {h.Length} B but server reported {size} B – hash discarded");
                return null;
            }
            FilesHashed++;
            log.WriteLine($"  # {fileName} ({h.Length / 1048576} MB) – downloaded");
            return h;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            log.WriteLine($"  ! {fileName}: {ex.Message}");
            return null;
        }
    }
}
