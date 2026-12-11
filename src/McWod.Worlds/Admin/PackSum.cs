using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Calculates the SHA-1 of a resource pack, which the game checks the download against.
/// </summary>
internal static class PackSum
{
    // the game itself takes no bigger pack
    private const long Max = 250L * 1024 * 1024;

    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Loads the resource pack once and returns its SHA-1.
    /// </summary>
    /// <param name="url">The http or https link of the resource pack.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the SHA-1 as 40 lower-case hex characters.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the link is not http or https, is not reachable, answers without 2xx, is too slow or the pack is bigger than 250 MB.</exception>
    [SuppressMessage("Security", "CA5350", Justification = "the game wants SHA-1")]
    public static async Task<string> OfAsync(string url, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Limit); // whole download, not just the headers
        try
        {
            var uri = new Uri(url);
            if (uri.Scheme is not ("http" or "https"))
            {
                throw new BackendException("the pack link has to be http or https");
            }

            using var res = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                throw new BackendException($"the pack link answers {(int)res.StatusCode}");
            }

            if (res.Content.Headers.ContentLength > Max)
            {
                throw new BackendException("the pack is bigger than 250 MB");
            }

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
            await using var body = await res.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            var buf = new byte[81920];
            long total = 0;
            int n;
            while ((n = await body.ReadAsync(buf, limit.Token).ConfigureAwait(false)) > 0)
            {
                total += n;
                if (total > Max)
                {
                    throw new BackendException("the pack is bigger than 250 MB");
                }

                hash.AppendData(buf, 0, n);
            }

            return Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        catch (Exception e) when ((e is HttpRequestException or UriFormatException or IOException or OperationCanceledException) && !ct.IsCancellationRequested)
        {
            throw new BackendException($"the pack could not be loaded: {e.Message}");
        }
    }
}
