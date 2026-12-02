using AlbiKatalog.Scraper;

var opts = ParseArgs(args);
if (opts is null)
{
    Console.Error.WriteLine("""
        Použití: AlbiKatalog.Scraper --out catalog.json [volby]
          --previous <soubor>     předchozí katalog (výchozí = --out)
          --full                  načíst všechny stránky, ne jen změněné
          --local-cache <složka>  součty počítat z lokálních .bnl, pokud sedí velikost
          --max-hash-gb <n>       max. GB stažených kvůli součtům v jednom běhu
          --max-concurrency <n>   souběžné požadavky (výchozí 2)
          --delay-ms <n>          pauza po každém požadavku (výchozí 300)
          --keepalive-days <n>    zapsat checkedAt i beze změny po n dnech (výchozí 25)
          --min-ratio <0-1>       min. podíl knížek oproti minule (výchozí 0.8)
        """);
    return 2;
}

var now = DateTimeOffset.UtcNow;
now = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
var previous = CatalogJson.TryLoad(opts.Previous);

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
    Console.Error.WriteLine($"CHYBA: {ex.Message}");
    return 1;
}

// Safeguards against a broken website.
if (built.Books.Count == 0)
{
    Console.Error.WriteLine("CHYBA: nenalezena žádná knížka – katalog nezapisuji.");
    return 1;
}
if (previous is not null && built.Books.Count < previous.Books.Count * opts.MinRatio)
{
    Console.Error.WriteLine($"CHYBA: knížek je {built.Books.Count}, minule {previous.Books.Count} – propad, katalog nezapisuji.");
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
Console.WriteLine($"Výsledek: {reason}; knížek {built.Books.Count}, souborů {files}, bez součtu {missingHash}; " +
                  $"načteno stránek {updater.PagesFetched}, spočítáno součtů {updater.FilesHashed}.");

if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } ghOut)
    await File.AppendAllTextAsync(ghOut, $"reason={reason}\nbooks={built.Books.Count}\n");

return 0;

static Options? ParseArgs(string[] a)
{
    string? outPath = null, previous = null, localCache = null;
    bool full = false;
    double? maxGb = null, minRatio = 0.8;
    int conc = 2, delay = 300, keepalive = 25;
    try
    {
        for (var i = 0; i < a.Length; i++)
        {
            switch (a[i])
            {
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
        Full = full,
        LocalCache = localCache,
        MaxHashBytes = maxGb is null ? null : (long)(maxGb.Value * 1024 * 1024 * 1024),
    });
}

sealed record Options(string Out, string Previous, int MaxConcurrency, int DelayMs, int KeepaliveDays, double MinRatio, UpdateOptions Update);
