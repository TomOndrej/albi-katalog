using AlbiKatalog.Scraper;

var opts = ParseArgs(args);
if (opts is null)
{
    Console.Error.WriteLine($"""
        Usage: AlbiKatalog.Scraper --site <id> --out catalogs/<id>.json [options]
          --site <id>             website to scrape: {string.Join(", ", Sites.All.Select(s => $"{s.Id} ({s.BaseUrl})"))}; default cz
          --previous <file>       previous catalog (default = --out)
          --full                  fetch all pages, not only changed ones
          --local-cache <dir>     hash local .bnl files when their size matches
          --max-hash-gb <n>       max GB downloaded for hashing in one run
          --max-concurrency <n>   concurrent requests (default 2)
          --delay-ms <n>          pause after each request (default 300)
          --keepalive-days <n>    rewrite checkedAt even without changes after n days (default 0 = every run)
          --min-ratio <0-1>       min ratio of books compared to the previous catalog (default 0.8)
        """);
    return 2;
}

var now = DateTimeOffset.UtcNow;
now = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
var previous = CatalogJson.TryLoad(opts.Previous);
var site = opts.Update.Site;
if (previous is { Source.Length: > 0 } && !string.Equals(previous.Source, site.BaseUrl, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"ERROR: previous catalog is from {previous.Source}, not {site.BaseUrl} – check --site and --out.");
    return 1;
}

using var http = new PoliteHttp(opts.MaxConcurrency, TimeSpan.FromMilliseconds(opts.DelayMs),
    "AlbiKatalog/1.0 (+https://github.com/TomOndrej/albi-katalog)");
var updater = new CatalogUpdater(http, opts.Update, Console.Out);

Catalog built;
try
{
    built = await updater.BuildAsync(previous, CancellationToken.None);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ERROR: {ex.Message}");
    return 1;
}

// Safeguards against a broken website.
if (built.Books.Count == 0)
{
    Console.Error.WriteLine("ERROR: no books found – catalog not written.");
    return 1;
}
if (previous is not null && built.Books.Count < previous.Books.Count * opts.MinRatio)
{
    Console.Error.WriteLine($"ERROR: {built.Books.Count} books found, previously {previous.Books.Count} – too large a drop, catalog not written.");
    return 1;
}

string reason;
Catalog? toWrite;
if (previous is null || CatalogJson.ContentFingerprint(built) != CatalogJson.ContentFingerprint(previous))
{
    toWrite = built with { GeneratedAt = now, CheckedAt = now };
    reason = "changed";
}
else if (now - previous.CheckedAt >= TimeSpan.FromDays(opts.KeepaliveDays))
{
    toWrite = previous with { CheckedAt = now };
    reason = "keepalive";
}
else
{
    toWrite = null;
    reason = "unchanged";
}

if (toWrite is not null)
    await File.WriteAllTextAsync(opts.Out, CatalogJson.Serialize(toWrite));

var files = built.Books.Sum(b => b.Files.Count);
var missingHash = built.Books.Sum(b => b.Files.Count(f => f.Sha256 is null));
Console.WriteLine($"Result ({site.Id}): {reason}; books {built.Books.Count}, files {files}, missing hash {missingHash}; " +
                  $"pages fetched {updater.PagesFetched}, files hashed {updater.FilesHashed}.");

if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } ghOut)
    await File.AppendAllTextAsync(ghOut, $"reason={reason}\nbooks={built.Books.Count}\n");

return 0;

static Options? ParseArgs(string[] a)
{
    string? outPath = null, previous = null, localCache = null;
    var site = Sites.Cz;
    bool full = false;
    double? maxGb = null, minRatio = 0.8;
    int conc = 2, delay = 300, keepalive = 0;
    try
    {
        for (var i = 0; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--site":
                    if (Sites.Find(a[++i]) is not { } s) return null;
                    site = s;
                    break;
                case "--out": outPath = a[++i]; break;
                case "--previous": previous = a[++i]; break;
                case "--full": full = true; break;
                case "--local-cache": localCache = a[++i]; break;
                case "--max-hash-gb": maxGb = double.Parse(a[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                case "--max-concurrency": conc = int.Parse(a[++i]); break;
                case "--delay-ms": delay = int.Parse(a[++i]); break;
                case "--keepalive-days": keepalive = int.Parse(a[++i]); break;
                case "--min-ratio": minRatio = double.Parse(a[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                default: return null;
            }
        }
    }
    catch (Exception ex) when (ex is IndexOutOfRangeException or FormatException) { return null; }

    if (outPath is null || conc < 1) return null;
    return new Options(outPath, previous ?? outPath, conc, delay, keepalive, minRatio ?? 0.8, new UpdateOptions
    {
        Site = site,
        Full = full,
        LocalCache = localCache,
        MaxHashBytes = maxGb is null ? null : (long)(maxGb.Value * 1024 * 1024 * 1024),
    });
}

sealed record Options(string Out, string Previous, int MaxConcurrency, int DelayMs, int KeepaliveDays, double MinRatio, UpdateOptions Update);
