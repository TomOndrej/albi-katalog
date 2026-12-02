using System.Security.Cryptography;

namespace AlbiKatalog.Scraper;

public sealed record FileHashes(string Sha256, string HeadSha256, long Length);

public static class FileHasher
{
    public const int HeadSize = 1024 * 1024;

    /// <summary>Computes, in a single pass, the SHA-256 of the whole stream and of its first 1 MiB.</summary>
    public static async Task<FileHashes> HashAsync(Stream stream, CancellationToken ct)
    {
        using var full = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var head = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            full.AppendData(buffer, 0, read);
            if (total < HeadSize)
            {
                var take = (int)Math.Min(read, HeadSize - total);
                head.AppendData(buffer, 0, take);
            }
            total += read;
        }
        return new FileHashes(Hex(full.GetHashAndReset()), Hex(head.GetHashAndReset()), total);
    }

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
}
