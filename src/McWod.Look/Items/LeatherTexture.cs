using StbImageSharp;
using StbImageWriteSharp;

namespace McWod.Look.Items;

/// <summary>
/// Provides the dyeing of leather armor, which is grey in the jar and gets dyed by the game when it draws it.
/// </summary>
internal static class LeatherTexture
{
    // undyed leather, #A06540
    private static readonly byte[] Dye = [0xA0, 0x65, 0x40];

    /// <summary>
    /// Dyes the grey part and puts the undyed overlay on top.
    /// </summary>
    /// <param name="grey">The grayscale PNG from the jar.</param>
    /// <param name="overlay">The overlay PNG from the jar, which has the same size as the grayscale one.</param>
    /// <returns>
    /// The tinted PNG as bytes.
    /// </returns>
    /// <exception cref="InvalidDataException">Thrown when the two images differ in size.</exception>
    public static byte[] Draw(byte[] grey, byte[] overlay)
    {
        var (img, top) = (Decode(grey), Decode(overlay));
        if ((img.Width, img.Height) != (top.Width, top.Height))
        {
            throw new InvalidDataException("leather overlay has another size");
        }

        for (var i = 0; i < img.Data.Length; i += 4)
        {
            for (var c = 0; c < 3; c++)
            {
                img.Data[i + c] = (byte)(img.Data[i + c] * Dye[c] / 255);
            }

            // pixel art: fully there or not at all
            if (top.Data[i + 3] > 0)
            {
                top.Data.AsSpan(i, 4).CopyTo(img.Data.AsSpan(i));
            }
        }

        using var png = new MemoryStream();
        new ImageWriter().WritePng(img.Data, img.Width, img.Height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, png);
        return png.ToArray();
    }

    private static ImageResult Decode(byte[] png) => ImageResult.FromMemory(png, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
}
