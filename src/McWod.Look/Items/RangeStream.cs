using System.Net;
using System.Net.Http.Headers;
using McWod.Minecraft.Server;

namespace McWod.Look.Items;

/// <summary>
/// Represents a file on a web server as a seekable stream that loads only the parts that are read.
/// </summary>
/// <param name="http">The HTTP client used for the range requests.</param>
/// <param name="url">The URL of the file; the server must support range requests.</param>
/// <param name="length">The total file size in bytes, taken from the server metadata.</param>
internal sealed class RangeStream(HttpClient http, string url, long length) : Stream
{
    private byte[] _part = [];
    private long _start;

    /// <summary>
    /// Gets or sets the number of bytes one request loads; large values suit sequential reads and small values suit random access.
    /// </summary>
    public int Ahead { get; set; } = 512 * 1024;

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => true;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => length;

    /// <inheritdoc/>
    public override long Position { get; set; }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (Position >= length || buffer.IsEmpty)
        {
            return 0;
        }

        if (Position < _start || Position >= _start + _part.Length)
        {
            _part = await LoadAsync(Position, Math.Min(length, Position + Ahead) - 1, cancellationToken).ConfigureAwait(false);
            _start = Position;
        }

        var rest = _part.AsMemory((int)(Position - _start));
        var n = Math.Min(rest.Length, buffer.Length);
        rest[..n].CopyTo(buffer);
        Position += n;
        return n;
    }

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) =>
        ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult(); // ZipArchive reads the directory only like this

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => Position = offset + origin switch
    {
        SeekOrigin.Begin => 0,
        SeekOrigin.Current => Position,
        _ => length,
    };

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // anything but the asked part would be the whole file or garbage
    private async Task<byte[]> LoadAsync(long from, long to, CancellationToken ct)
    {
        using var res = await MojangRelease.GetAsync(http, url, ct, new RangeHeaderValue(from, to)).ConfigureAwait(false);
        if (res.StatusCode != HttpStatusCode.PartialContent || res.Content.Headers.ContentRange?.From != from || res.Content.Headers.ContentLength != to - from + 1)
        {
            throw new InvalidDataException("the server does not send parts of the jar");
        }

        return await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }
}
