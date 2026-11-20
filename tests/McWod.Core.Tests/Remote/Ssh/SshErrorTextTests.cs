using McWod.Remote.Ssh;
using Renci.SshNet.Common;

namespace McWod.Core.Tests.Remote.Ssh;

public class SshErrorTextTests
{
    [Fact]
    public void WrongLoginAsksToCheckUserAndPassword() =>
        Assert.StartsWith("Wrong user name or password", SshErrorText.Explain(new SshFailedException("x", new SshAuthenticationException("no")), "192.168.1.50"), StringComparison.Ordinal);

    [Fact]
    public void UnreachableNamesTheHost() =>
        Assert.Contains("Cannot reach 192.168.1.50 on port 2222", SshErrorText.Explain(new SshFailedException("x", new SshConnectionException("down")), "192.168.1.50", 2222), StringComparison.Ordinal);

    [Fact]
    public void OtherErrorsKeepTheirMessage() =>
        Assert.Equal("install failed", SshErrorText.Explain(new SshFailedException("install failed"), "192.168.1.50"));
}
