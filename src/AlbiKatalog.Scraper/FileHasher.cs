using System.Security.Cryptography;

namespace AlbiKatalog.Scraper;

public sealed record FileHashes(string Sha256, string HeadSha256, string PrefixSha256, long Length);

public static class FileHasher
{
    public const int HeadSize = 1024 * 1024;
    public const int PrefixSize = 64 * 1024;

    /// <summary>Computes, in a single pass, the SHA-256 of the whole stream, of its first 1 MiB and of its first 64 KiB.</summary>
    public static async Task<FileHashes> HashAsync(Stream stream, CancellationToken ct)
    {
        using var full = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var head = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var prefix = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            full.AppendData(buffer, 0, read);
            AppendUpTo(head, buffer, read, total, HeadSize);
            AppendUpTo(prefix, buffer, read, total, PrefixSize);
            total += read;
        }
        return new FileHashes(Hex(full.GetHashAndReset()), Hex(head.GetHashAndReset()),
            Hex(prefix.GetHashAndReset()), total);
    }

    // Feeds the part of the current buffer that still falls within the first `limit` bytes of the stream.
    private static void AppendUpTo(IncrementalHash hash, byte[] buffer, int read, long offset, int limit)
    {
        if (offset >= limit) return;
        hash.AppendData(buffer, 0, (int)Math.Min(read, limit - offset));
    }

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
}
