using System.Net;

namespace McWod.Core.Tests.Worlds.Modrinth;

internal sealed class ModrinthApi(Func<string, string> body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
{
    public List<(string Url, string Agent)> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.RequestUri!.ToString(), request.Headers.UserAgent.ToString()));
        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body(request.RequestUri.ToString())) });
    }
}
