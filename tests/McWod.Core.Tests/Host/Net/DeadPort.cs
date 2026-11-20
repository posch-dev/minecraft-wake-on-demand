using System.Net;
using System.Net.Sockets;

namespace McWod.Core.Tests.Host.Net;

/// <summary>loopback port that refuses connects: bound but never listens, so nobody else can take it.
/// a stopped listener isn't dead for sure, a child process started by another test holds it open until its exec.</summary>
internal sealed class DeadPort : IDisposable
{
    private readonly Socket _bound = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

    /// <summary>Initializes a new instance of the <see cref="DeadPort"/> class. binds it.</summary>
    public DeadPort() => _bound.Bind(new IPEndPoint(IPAddress.Loopback, 0));

    /// <summary>Gets the port.</summary>
    public int Number => ((IPEndPoint)_bound.LocalEndPoint!).Port;

    /// <inheritdoc/>
    public void Dispose() => _bound.Dispose();
}
