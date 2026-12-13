using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Sets headers on every answer: own scripts only, no framing, no sniffing and no referrer.
/// </summary>
internal static class SecurityHeaders
{
    // inline styles: Base UI positions popups with style attributes
    private const string Csp = "default-src 'self'; img-src 'self' data: https://cdn.modrinth.com; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// Adds the security response headers to every response before passing the request on.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="next">The next delegate of the pipeline.</param>
    /// <returns>
    /// A task that completes when the rest of the pipeline has run.
    /// </returns>
    public static Task Add(HttpContext c, RequestDelegate next)
    {
        var h = c.Response.Headers;
        h.ContentSecurityPolicy = Csp;
        h.XContentTypeOptions = "nosniff";
        h["Referrer-Policy"] = "no-referrer";
        return next(c);
    }
}
