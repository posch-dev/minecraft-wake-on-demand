namespace McWod.Look;

/// <summary>
/// Represents decoded pixels of an image of any size.
/// </summary>
/// <param name="Width">The image width in pixels.</param>
/// <param name="Height">The image height in pixels.</param>
/// <param name="Rgba">RGBA row by row.</param>
internal sealed record RawImage(int Width, int Height, byte[] Rgba);
