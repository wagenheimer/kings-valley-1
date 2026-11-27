namespace KingsValley1.Extraction.Presentation;

public sealed record NativeViewport(int X, int Y, int Width, int Height, int Scale)
{
    public static NativeViewport Fit(int width, int height)
    {
        int scale = Math.Max(1, Math.Min(width / 256, height / 212));
        return new((width - 256 * scale) / 2, (height - 212 * scale) / 2 + 10 * scale, 256 * scale, 192 * scale, scale);
    }
}
