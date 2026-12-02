using System.Net;

namespace AlbiKatalog.Scraper;

/// <summary>HTTP client that is gentle on the Albi servers: limited concurrency, a pause after each request and retries.</summary>
public sealed class PoliteHttp : IDisposable
{
    private readonly HttpClient _client;
    private readonly SemaphoreSlim _gate;
    private readonly TimeSpan _delay;

    public PoliteHttp(int maxConcurrency, TimeSpan delay, string userAgent)
    {
        _client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = Timeout.InfiniteTimeSpan, // timeouts are handled per request
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        _gate = new SemaphoreSlim(maxConcurrency);
        _delay = delay;
    }

    public Task<string> GetStringAsync(string url, CancellationToken ct) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), TimeSpan.FromSeconds(60),
            async r => await r.Content.ReadAsStringAsync(ct), ct);

    public Task<HeadResult> HeadAsync(string url, CancellationToken ct) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Head, url), TimeSpan.FromSeconds(30),
            r => Task.FromResult(new HeadResult(r.Content.Headers.ContentLength)), ct);

    /// <summary>Streams the response body to the consumer (nothing is written to disk).</summary>
    public Task<T> StreamAsync<T>(string url, Func<Stream, Task<T>> consume, CancellationToken ct) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), TimeSpan.FromMinutes(30),
            async r =>
            {
                await using var s = await r.Content.ReadAsStreamAsync(ct);
                return await consume(s);
            }, ct, HttpCompletionOption.ResponseHeadersRead);

    private async Task<T> SendAsync<T>(Func<HttpRequestMessage> make, TimeSpan timeout,
        Func<HttpResponseMessage, Task<T>> read, CancellationToken ct,
        HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead)
    {
        await _gate.WaitAsync(ct);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);
                try
                {
                    using var req = make();
                    using var resp = await _client.SendAsync(req, completion, cts.Token);
                    if (IsTransient(resp.StatusCode) && attempt < 3)
                        throw new HttpRequestException($"HTTP {(int)resp.StatusCode}", null, resp.StatusCode);
                    resp.EnsureSuccessStatusCode();
                    return await read(resp);
                }
                catch (Exception ex) when (attempt < 3 && !ct.IsCancellationRequested &&
                                           (ex is HttpRequestException { StatusCode: null } or TaskCanceledException or IOException ||
                                            ex is HttpRequestException { StatusCode: { } code } && IsTransient(code)))
                {
                    await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct);
                }
            }
        }
        finally
        {
            await Task.Delay(_delay, CancellationToken.None);
            _gate.Release();
        }
    }

    // 408 Request Timeout, 429 Too Many Requests and 5xx are worth retrying.
    private static bool IsTransient(HttpStatusCode code) =>
        code is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)code >= 500;

    public void Dispose()
    {
        _client.Dispose();
        _gate.Dispose();
    }
}

public sealed record HeadResult(long? Size);
