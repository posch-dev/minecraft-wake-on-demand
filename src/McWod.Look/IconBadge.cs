using McWod.Core.Config;
using McWod.Core.Look;

namespace McWod.Look;

/// <summary>
/// Draws the state badge into RGBA pixels.
/// </summary>
/// <remarks>
/// The symbols style shows a cloud with one Z while asleep and a red "!" while waking; the dots style shows a traffic light dot.
/// </remarks>
internal static class IconBadge
{
    private const int W = 22;
    private const int H = 20;
    private const int Margin = 2;
    private static readonly byte[] Outline = [24, 28, 38];
    private static readonly byte[] Black = [0, 0, 0];
    private static readonly byte[] Cloud = [255, 255, 255];
    private static readonly byte[] Blue = [0x3C, 0x78, 0xF0];
    private static readonly byte[] Red = [0xDC, 0x32, 0x32];
    private static readonly byte[] Yellow = [0xF0, 0xC8, 0x28];
    private static readonly byte[] Green = [0x32, 0xB4, 0x50];

    /// <summary>
    /// Paints the badge over the pixels.
    /// </summary>
    /// <param name="rgba">The RGBA pixel buffer of size x size x 4 bytes, modified in place.</param>
    /// <param name="size">The edge length of the square icon in pixels.</param>
    /// <param name="state">The server state that decides which badge figure is drawn.</param>
    /// <param name="look">The badge style, corner and green dot setting; nothing is drawn for style none or for online without the green dot.</param>
    public static void Draw(byte[] rgba, int size, IconState state, LookConfig look)
    {
        var dots = look.Badge == "dots";
        if (look.Badge == "none" || (state == IconState.Online && !(dots && look.BadgeOnlineDot)))
        {
            return;
        }

        // ink = Z, ! or dot (black rim around it), cloud = white figure behind the Z (own dark rim)
        var cloud = new byte[]?[H, W];
        var ink = new byte[]?[H, W];
        if (dots)
        {
            Shape(ink, (x, y) => Hit(x, y, 11, 10, 7), state switch { IconState.Asleep => Red, IconState.Waking => Yellow, _ => Green });
        }
        else if (state == IconState.Asleep)
        {
            Shape(cloud, (x, y) => InCloud(x, y), Cloud);
            Z(ink, 7, 7, 7);
        }
        else
        {
            Shape(ink, (x, y) => x is >= 9 and <= 12 && (y is >= 2 and <= 11 || y is >= 15 and <= 18), Red);
        }

        var i = Math.Max(0, Array.IndexOf(LookConfig.Corners, look.BadgeCorner));
        var left = (i & 1) == 0 ? Margin : size - Margin - W;
        var top = (i & 2) == 0 ? Margin : size - Margin - H;
        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                var c = ink[y, x] ?? (Near(ink, x, y) ? Black : cloud[y, x] ?? (Near(cloud, x, y) ? Outline : null));
                if (c is null)
                {
                    continue;
                }

                var at = (((top + y) * size) + left + x) * 4;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (c[0], c[1], c[2], 255);
            }
        }
    }

    // three bumps on a flat base
    private static bool InCloud(int x, int y) =>
        Hit(x, y, 6, 12, 5) || Hit(x, y, 11, 9, 6) || Hit(x, y, 16, 12, 5) || (x is >= 6 and <= 16 && y is >= 12 and <= 17);

    private static bool Hit(int x, int y, int cx, int cy, int r) => ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= r * r;

    private static void Shape(byte[]?[,] fig, Func<int, int, bool> inside, byte[] color)
    {
        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                fig[y, x] = inside(x, y) ? color : fig[y, x];
            }
        }
    }

    // n x n "Z", 1px stroke
    private static void Z(byte[]?[,] fig, int x0, int y0, int n)
    {
        for (var y = 0; y < n; y++)
        {
            for (var x = 0; x < n; x++)
            {
                fig[y0 + y, x0 + x] = y == 0 || y == n - 1 || x + y == n - 1 ? Blue : fig[y0 + y, x0 + x];
            }
        }
    }

    // any figure pixel in the 8 neighbours = outline
    private static bool Near(byte[]?[,] fig, int x, int y)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var (nx, ny) = (x + dx, y + dy);
                if (nx >= 0 && ny >= 0 && nx < W && ny < H && fig[ny, nx] is not null)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
