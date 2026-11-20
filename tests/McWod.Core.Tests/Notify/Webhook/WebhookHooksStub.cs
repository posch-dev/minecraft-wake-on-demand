using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Notify.Webhook;

internal sealed class WebhookHooksStub(List<string> sent) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        sent.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
    }
}
