namespace McWod.Core.Tests.Worlds.Modrinth;

/// <summary>never answers, only counts.</summary>
internal sealed class HangingApi : HttpMessageHandler
{
    public int Asked { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked++;
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return new HttpResponseMessage();
    }
}
