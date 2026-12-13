using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Writes JSON and text answers and reads JSON request bodies for the web API.
/// </summary>
internal static class Respond
{
    /// <summary>
    /// Writes a JSON answer.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="value">The value to send.</param>
    /// <param name="type">The source-generated JSON type info of the value.</param>
    /// <returns>
    /// A task that completes when the response is written.
    /// </returns>
    internal static Task Json<T>(HttpContext c, T value, JsonTypeInfo<T> type)
    {
        c.Response.ContentType = "application/json";
        return JsonSerializer.SerializeAsync(c.Response.Body, value, type, c.RequestAborted);
    }

    /// <summary>
    /// Writes a plain-text answer.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="status">The HTTP status code.</param>
    /// <param name="text">The text shown to the user.</param>
    /// <returns>
    /// A task that completes when the response is written.
    /// </returns>
    internal static Task Text(HttpContext c, int status, string text)
    {
        c.Response.StatusCode = status;
        c.Response.ContentType = "text/plain; charset=utf-8";
        return c.Response.WriteAsync(text, c.RequestAborted);
    }

    /// <summary>
    /// Sends a PNG file as the response with the matching content type.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="file">The path of the PNG file on disk.</param>
    /// <param name="cacheControl">The Cache-Control header value.</param>
    /// <returns>
    /// A task that completes when the file is sent.
    /// </returns>
    internal static Task Png(HttpContext c, string file, string cacheControl)
    {
        c.Response.ContentType = "image/png";
        c.Response.Headers.CacheControl = cacheControl;
        return c.Response.SendFileAsync(file, c.RequestAborted);
    }

    /// <summary>
    /// Reads the JSON body. It returns null when the body is missing or broken and writes nothing.
    /// </summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="type">The source-generated JSON type info of the body.</param>
    /// <returns>
    /// The deserialized body, or null when the body is missing or broken.
    /// </returns>
    internal static async Task<T?> Read<T>(HttpContext c, JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            return await JsonSerializer.DeserializeAsync(c.Request.Body, type, c.RequestAborted).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the JSON body and answers 400 when it is missing or broken.
    /// </summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="type">The source-generated JSON type info of the body.</param>
    /// <param name="message">The text of the 400 response.</param>
    /// <returns>
    /// The body, or null when the request was already answered.
    /// </returns>
    internal static async Task<T?> Body<T>(HttpContext c, JsonTypeInfo<T> type, string message = "Bad request.")
        where T : class
    {
        var body = await Read(c, type).ConfigureAwait(false);
        if (body is null)
        {
            await Text(c, StatusCodes.Status400BadRequest, message).ConfigureAwait(false);
        }

        return body;
    }
}
