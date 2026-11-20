using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Notify.Webhook;

internal sealed class WebhookNotifierStub(List<(HttpRequestMessage Req, string Body)> sent, Func<HttpResponseMessage> reply, Func<HttpRequestMessage, bool>? fail = null) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        sent.Add((request, await request.Content!.ReadAsStringAsync(cancellationToken)));
        return fail?.Invoke(request) == true ? throw new HttpRequestException("down " + request.RequestUri) : reply();
    }
}
