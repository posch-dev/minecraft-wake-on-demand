using System.Net;

namespace McWod.Web.Tests;

/// <summary>answers every request with 503 and counts them, so no test reaches the real Mojang; Gate holds the answers back.</summary>
internal sealed class OfflineMojang : HttpMessageHandler
{
    public int Requests { get; private set; }

    public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        await Gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
    }
}
