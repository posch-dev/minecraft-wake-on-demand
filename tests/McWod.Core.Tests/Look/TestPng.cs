using StbImageWriteSharp;

namespace McWod.Core.Tests.Look;

internal static class TestPng
{
    /// <summary>png of <paramref name="edge"/> px square, each pixel from <paramref name="px"/>(x, y).</summary>
    public static byte[] Of(int edge, Func<int, int, (byte R, byte G, byte B, byte A)> px)
    {
        var rgba = new byte[edge * edge * 4];
        for (var y = 0; y < edge; y++)
        {
            for (var x = 0; x < edge; x++)
            {
                var (r, g, b, a) = px(x, y);
                (rgba[((y * edge) + x) * 4], rgba[(((y * edge) + x) * 4) + 1], rgba[(((y * edge) + x) * 4) + 2], rgba[(((y * edge) + x) * 4) + 3]) = (r, g, b, a);
            }
        }

        using var ms = new MemoryStream();
        new ImageWriter().WritePng(rgba, edge, edge, ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }

    /// <summary>solid green png, <paramref name="edge"/> px square.</summary>
    public static byte[] Solid(int edge, byte green = 200)
    {
        var rgba = new byte[edge * edge * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (10, green, 10, 255);
        }

        using var ms = new MemoryStream();
        new ImageWriter().WritePng(rgba, edge, edge, ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }
}
