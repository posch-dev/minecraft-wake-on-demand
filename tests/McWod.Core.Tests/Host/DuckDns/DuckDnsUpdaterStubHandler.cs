using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Host.DuckDns;

internal sealed class DuckDnsUpdaterStubHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
{
    public List<string> Urls { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Urls.Add(request.RequestUri!.ToString());
        return Task.FromResult(reply(request));
    }
}
