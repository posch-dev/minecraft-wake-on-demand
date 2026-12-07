using McWod.Core.Config;
using McWod.Core.Look;
using StbImageSharp;
using StbImageWriteSharp;

namespace McWod.Look;

/// <summary>
/// A 64x64 RGBA server icon, the size Minecraft shows in the server list.
/// </summary>
public sealed class IconImage
{
    /// <summary>
    /// Edge length in pixels that Minecraft requires for server icons.
    /// </summary>
    public const int Size = 64;

    private IconImage(byte[] rgba) => Rgba = rgba;

    /// <summary>
    /// Gets the pixels as RGBA bytes, row by row, <see cref="Size"/> x <see cref="Size"/> x 4 long.
    /// </summary>
    public byte[] Rgba { get; }

    /// <summary>
    /// Decodes a png or jpg and scales other sizes with a box average.
    /// </summary>
    /// <param name="data">The bytes of the image file.</param>
    /// <returns>
    /// The decoded icon, or null when the data is not a readable image.
    /// </returns>
    public static IconImage? TryLoad(byte[] data)
    {
        try
        {
            return Scale(Read(data, exact: false));
        }
        catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException or ArgumentException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads and decodes an image file.
    /// </summary>
    /// <param name="path">The path of the image file.</param>
    /// <returns>
    /// The decoded icon, or null when the file is missing or not a readable image.
    /// </returns>
    public static IconImage? TryLoadFile(string path)
    {
        try
        {
            return TryLoad(File.ReadAllBytes(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Decodes a png or jpg that came over the wire, which must be exactly 64x64.
    /// </summary>
    /// <param name="data">The bytes of the image file.</param>
    /// <param name="error">The reason the image was rejected, or empty when it was accepted.</param>
    /// <returns>
    /// The decoded icon, or null when the image is unusable, with the reason in the error parameter.
    /// </returns>
    public static IconImage? TryLoadExact(byte[] data, out string error)
    {
        error = string.Empty;
        try
        {
            return Scale(Read(data, exact: true));
        }
        catch (InvalidDataException e)
        {
            error = $"The image {e.Message}.";
        }
        catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException or ArgumentException)
        {
            error = "That is not a readable png or jpg image.";
        }

        return null;
    }

    /// <summary>
    /// Creates a copy of the icon with the state badge on it.
    /// </summary>
    /// <param name="state">The server state that decides the badge shape and color.</param>
    /// <param name="look">The badge style, corner and green dot setting.</param>
    /// <returns>
    /// A new icon, with unchanged pixels when the settings show no badge.
    /// </returns>
    public IconImage WithBadge(IconState state, LookConfig look)
    {
        var copy = (byte[])Rgba.Clone();
        IconBadge.Draw(copy, Size, state, look);
        return new IconImage(copy);
    }

    /// <summary>
    /// Encodes the icon as a png.
    /// </summary>
    /// <returns>
    /// The PNG file content, ready to be written or sent.
    /// </returns>
    public byte[] ToPng()
    {
        using var ms = new MemoryStream();
        new ImageWriter().WritePng(Rgba, Size, Size, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Converts the icon to a data URI for the status reply.
    /// </summary>
    /// <returns>
    /// The data URI of the PNG, in the form data:image/png;base64,...
    /// </returns>
    public string ToDataUri() => "data:image/png;base64," + Convert.ToBase64String(ToPng());

    private static RawImage Read(byte[] data, bool exact)
    {
        // the header first: a tiny file can claim a size that fills the memory once decoded
        using var header = new MemoryStream(data);
        if (exact && ImageInfo.FromStream(header) is { } info && (info.Width != Size || info.Height != Size))
        {
            throw new InvalidDataException(WrongSize([(info.Width, info.Height)]));
        }

        var img = ImageResult.FromMemory(data, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        return new RawImage(img.Width, img.Height, img.Data);
    }

    private static string WrongSize(IEnumerable<(int W, int H)> sizes) =>
        $"is {string.Join(", ", sizes.Select(s => $"{s.W}x{s.H}"))}, the icon must be {Size}x{Size}";

    // box average over the source block of each target pixel, colour weighted by alpha; upscaling takes the one pixel
    private static IconImage Scale(RawImage img)
    {
        var rgba = new byte[Size * Size * 4];
        for (var y = 0; y < Size; y++)
        {
            var (y0, y1) = Span(y, img.Height);
            for (var x = 0; x < Size; x++)
            {
                var (x0, x1) = Span(x, img.Width);
                long r = 0, g = 0, b = 0, a = 0;
                for (var sy = y0; sy < y1; sy++)
                {
                    for (var sx = x0; sx < x1; sx++)
                    {
                        var i = ((sy * img.Width) + sx) * 4;
                        var al = img.Rgba[i + 3];
                        r += img.Rgba[i] * al;
                        g += img.Rgba[i + 1] * al;
                        b += img.Rgba[i + 2] * al;
                        a += al;
                    }
                }

                var n = (y1 - y0) * (x1 - x0);
                var o = ((y * Size) + x) * 4;
                if (a > 0)
                {
                    rgba[o] = (byte)((r + (a / 2)) / a);
                    rgba[o + 1] = (byte)((g + (a / 2)) / a);
                    rgba[o + 2] = (byte)((b + (a / 2)) / a);
                }

                rgba[o + 3] = (byte)((a + (n / 2)) / n);
            }
        }

        return new IconImage(rgba);
    }

    private static (int From, int To) Span(int i, int len)
    {
        var from = i * len / Size;
        return (from, Math.Max(from + 1, (i + 1) * len / Size));
    }
}
