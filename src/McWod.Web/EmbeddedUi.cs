using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;

namespace McWod.Web;

/// <summary>
/// Serves web/dist out of the binary; routes of the single-page app get index.html.
/// </summary>
internal static class EmbeddedUi
{
    private const string Index = "web/index.html";
    private static readonly Assembly Self = typeof(EmbeddedUi).Assembly;
    private static readonly FileExtensionContentTypeProvider Types = new();

    /// <summary>
    /// Serves the file if there is one, answers 404 for missing files and unknown api paths, and otherwise serves index.html.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <returns>
    /// A task that completes when the response is written.
    /// </returns>
    public static async Task ServeAsync(HttpContext c)
    {
        var path = c.Request.Path.Value ?? "/";
        var name = "web" + path;
        var stream = path.EndsWith('/') ? null : Self.GetManifestResourceStream(name);
        if (stream is null && (path.StartsWith("/api/", StringComparison.Ordinal) || Path.HasExtension(path)))
        {
            c.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (stream is null)
        {
            name = Index;
            stream = Self.GetManifestResourceStream(Index)!;
        }

        await using (stream.ConfigureAwait(false))
        {
            c.Response.ContentType = Types.TryGetContentType(name, out var type) ? type : "application/octet-stream";
            c.Response.ContentLength = stream.Length;
            await stream.CopyToAsync(c.Response.Body, c.RequestAborted).ConfigureAwait(false);
        }
    }
}
