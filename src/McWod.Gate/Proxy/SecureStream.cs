using System.Net.Sockets;
using System.Security.Cryptography;

namespace McWod.Gate.Proxy;

/// <summary>
/// Client socket whose writes are AES/CFB8 encrypted after the encryption response. Reads stay plain and are only drained.
/// </summary>
internal sealed class SecureStream : NetworkStream
{
    private readonly Aes _aes = Aes.Create();
    private readonly byte[] _reg;

    /// <summary>
    /// Initializes a new instance of the <see cref="SecureStream"/> class with the cipher started. Key and IV are both the shared secret.
    /// </summary>
    /// <param name="socket">Client socket, not disposed with this stream.</param>
    /// <param name="secret">Shared secret from the encryption response, 16 bytes.</param>
    internal SecureStream(Socket socket, byte[] secret)
        : base(socket, false)
    {
        _aes.Key = secret;
        _reg = (byte[])secret.Clone();
    }

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        // CFB8 by hand: the built-in transform only takes whole blocks, a kick is a few bytes
        var dst = buffer.ToArray();
        var ks = new byte[16];
        for (var i = 0; i < dst.Length; i++)
        {
            _aes.EncryptEcb(_reg, ks, PaddingMode.None);
            dst[i] ^= ks[0];
            Buffer.BlockCopy(_reg, 1, _reg, 0, 15);
            _reg[15] = dst[i];
        }

        return base.WriteAsync(dst, cancellationToken);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aes.Dispose();
        }

        base.Dispose(disposing);
    }
}
