using System.Net;
using System.Net.Http.Headers;
using McWod.Core.Tests;

namespace McWod.Core.Tests.Look;

internal sealed class MojangFake(Func<string, (byte[] Body, HttpStatusCode Status)> answer) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];

    /// <summary>Gets a value indicating whether ignores ranges like a plain server.</summary>
    public bool WholeFilesOnly { get; init; }

    public Func<string, (byte[] Body, HttpStatusCode Status)> Answer => answer;

    public Task WaitForRequestsAsync(int count) => Wait.Until(() => Requests.Count >= count, 25, 200);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!.ToString());
        var (body, status) = answer(request.RequestUri.ToString());
        if (status != HttpStatusCode.OK || WholeFilesOnly || request.Headers.Range?.Ranges.Single() is not { From: { } from, To: { } to })
        {
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }

        var part = new ByteArrayContent(body[(int)from..((int)to + 1)]);
        part.Headers.ContentRange = new ContentRangeHeaderValue(from, to, body.Length);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = part });
    }
}
