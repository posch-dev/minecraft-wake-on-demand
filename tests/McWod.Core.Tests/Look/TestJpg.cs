using StbImageWriteSharp;

namespace McWod.Core.Tests.Look;

internal static class TestJpg
{
    /// <summary>solid green jpg, <paramref name="edge"/> px square.</summary>
    public static byte[] Solid(int edge)
    {
        var rgb = new byte[edge * edge * 3];
        for (var i = 0; i < rgb.Length; i += 3)
        {
            (rgb[i], rgb[i + 1], rgb[i + 2]) = (10, 200, 10);
        }

        using var ms = new MemoryStream();
        new ImageWriter().WriteJpg(rgb, edge, edge, ColorComponents.RedGreenBlue, ms, 90);
        return ms.ToArray();
    }
}
