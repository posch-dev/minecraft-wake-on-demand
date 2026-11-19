using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Online-mode login: encryption request/response packets and the session server hash.
/// </summary>
public static class LoginEncryption
{
    private const int EncryptionId = 0x01;

    // 1.7 (5) prefixes the arrays with a short, 1.8+ with a VarInt
    private const int LastShortArrayProtocol = 5;

    // 1.20.5 (766) added the should-authenticate flag
    private const int AuthFlagProtocol = 766;

    /// <summary>
    /// Encryption request, server id is empty like in vanilla.
    /// </summary>
    /// <param name="publicKey">The RSA public key in X.509 DER encoding.</param>
    /// <param name="token">The random bytes the client must send back encrypted.</param>
    /// <param name="protocol">The protocol version of the client.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] Request(byte[] publicKey, byte[] token, int protocol)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, EncryptionId);
        Wire.WriteString(w, string.Empty);
        WriteArray(w, publicKey, protocol);
        WriteArray(w, token, protocol);
        if (protocol >= AuthFlagProtocol)
        {
            w.GetSpan(1)[0] = 1;
            w.Advance(1);
        }

        return Wire.Frame(w.WrittenSpan);
    }

    /// <summary>
    /// Reads the client's answer to the encryption request. Protocols 759 and 760 may send a salt and signature instead of the token.
    /// </summary>
    /// <param name="frame">The whole packet including its length prefix.</param>
    /// <param name="protocol">The protocol version of the client.</param>
    /// <param name="secret">The RSA-encrypted shared secret.</param>
    /// <param name="token">The RSA-encrypted verify token, or null when the client signed instead.</param>
    /// <returns>
    /// True when the frame is a well-formed encryption response; otherwise, false.
    /// </returns>
    public static bool TryParseResponse(ReadOnlySpan<byte> frame, int protocol, out byte[] secret, out byte[]? token)
    {
        secret = [];
        token = null;
        if (Packets.TryReadId(frame, out var id, out var off) != ParseResult.Ok || id != EncryptionId)
        {
            return false;
        }

        var body = frame[off..];
        if (!TryReadArray(ref body, protocol, out secret!))
        {
            return false;
        }

        if (protocol is 759 or 760)
        {
            if (body.IsEmpty || body[0] > 1)
            {
                return false;
            }

            var hasToken = body[0] == 1;
            body = body[1..];
            if (!hasToken)
            {
                return body.Length >= 8 && TryReadArray(ref body, protocol, out _, 8);
            }
        }

        if (!TryReadArray(ref body, protocol, out var t))
        {
            return false;
        }

        token = t;
        return true;
    }

    /// <summary>
    /// Session server hash: SHA-1 of id + secret + key as a signed hex number, like vanilla.
    /// </summary>
    /// <param name="secret">The decrypted shared secret.</param>
    /// <param name="publicKey">The X.509 DER public key the request carried.</param>
    /// <returns>
    /// The hash as hex, prefixed with "-" when negative.
    /// </returns>
    public static string ServerHash(byte[] secret, byte[] publicKey)
    {
#pragma warning disable CA5350 // the session protocol dictates SHA-1
        var h = SHA1.HashData([.. secret, .. publicKey]);
#pragma warning restore CA5350
        var neg = (h[0] & 0x80) != 0;
        if (neg)
        {
            var carry = true;
            for (var i = h.Length - 1; i >= 0; i--)
            {
                h[i] = (byte)~h[i];
                if (carry)
                {
                    carry = ++h[i] == 0;
                }
            }
        }

        var hex = Convert.ToHexString(h).TrimStart('0').ToLowerInvariant();
        return (neg ? "-" : string.Empty) + (hex.Length == 0 ? "0" : hex);
    }

    private static void WriteArray(ArrayBufferWriter<byte> w, byte[] data, int protocol)
    {
        if (protocol <= LastShortArrayProtocol)
        {
            BinaryPrimitives.WriteInt16BigEndian(w.GetSpan(2), (short)data.Length);
            w.Advance(2);
        }
        else
        {
            VarInt.Write(w, data.Length);
        }

        w.Write(data);
    }

    // skip = extra bytes to step over before the array (759/760 salt)
    private static bool TryReadArray(ref ReadOnlySpan<byte> body, int protocol, out byte[]? data, int skip = 0)
    {
        data = null;
        if (body.Length < skip)
        {
            return false;
        }

        var rest = body[skip..];
        int len, n;
        if (protocol <= LastShortArrayProtocol)
        {
            if (rest.Length < 2)
            {
                return false;
            }

            len = BinaryPrimitives.ReadInt16BigEndian(rest);
            n = 2;
        }
        else if (VarInt.TryRead(rest, out len, out n) != ParseResult.Ok)
        {
            return false;
        }

        if (len < 0 || len > 512 || rest.Length < n + len)
        {
            return false;
        }

        data = rest.Slice(n, len).ToArray();
        body = rest[(n + len)..];
        return true;
    }
}
