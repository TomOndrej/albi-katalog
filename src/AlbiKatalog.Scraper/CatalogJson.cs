using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AlbiKatalog.Scraper;

public static class CatalogJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // Keep Czech/Polish characters readable instead of \uXXXX escapes.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Serialize(Catalog catalog) =>
        JsonSerializer.Serialize(catalog, Options).ReplaceLineEndings("\n") + "\n";

    public static Catalog Deserialize(string json) =>
        JsonSerializer.Deserialize<Catalog>(json, Options)
        ?? throw new InvalidDataException("Empty catalog.");

    public static Catalog? TryLoad(string? path) =>
        path is not null && File.Exists(path) ? Deserialize(File.ReadAllText(path)) : null;

    /// <summary>Catalog content without the run timestamps, used to detect whether anything changed.</summary>
    public static string ContentFingerprint(Catalog catalog) =>
        Serialize(catalog with { GeneratedAt = default, CheckedAt = default });
}
