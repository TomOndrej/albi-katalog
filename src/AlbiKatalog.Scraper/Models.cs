namespace AlbiKatalog.Scraper;

public sealed record Catalog
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset GeneratedAt { get; init; }
    public DateTimeOffset CheckedAt { get; init; }
    /// <summary>Base URL of the website the catalog was built from.</summary>
    public string Source { get; init; } = "";
    public List<Book> Books { get; init; } = [];
}

public sealed record Book
{
    /// <summary>Slug of the book page, e.g. "velka-kniha-her".</summary>
    public required string Id { get; init; }
    public required string Title { get; init; }
    /// <summary>Book number taken from the _NNNN suffix (or NNNN_ prefix) of the file name, otherwise null.</summary>
    public string? Number { get; init; }
    public required string PageUrl { get; init; }
    public DateTimeOffset? PageLastmod { get; init; }
    public string? CoverUrl { get; init; }
    public List<string> ImageUrls { get; init; } = [];
    public List<BookFile> Files { get; init; } = [];
}

public sealed record BookFile
{
    public required string FileName { get; init; }
    public required string Url { get; init; }
    /// <summary>Other URLs with identical content within the same book.</summary>
    public List<string> AltUrls { get; init; } = [];
    // No LastModified/ETag: albidownload.eu sends no ETag and its Last-Modified reflects the request/cache time,
    // not the file change, so it would churn the catalog on every run. Size is the change signal.
    public long? Size { get; init; }
    /// <summary>SHA-256 of the whole file (lowercase hex).</summary>
    public string? Sha256 { get; init; }
    /// <summary>SHA-256 of the first 1 MiB of the file (the whole file if smaller).</summary>
    public string? HeadSha256 { get; init; }
    /// <summary>
    /// SHA-256 of the first 64 KiB of the file (the whole file if smaller). Reading 64 KiB from the pen is ~16x faster
    /// than 1 MiB and, together with the size, still identifies every file in the catalog.
    /// </summary>
    public string? PrefixSha256 { get; init; }
}
