namespace KingsValley1.Bootstrap;

/// <summary>Chooses the size of the window the game opens with.</summary>
public static class WindowSizing
{
    /// <summary>Width of the presentation frame: the native 256-pixel MSX display.</summary>
    public const int DesignWidth = 256;

    /// <summary>Height of the presentation frame: 192 native rows plus ten black rows above and below.</summary>
    public const int DesignHeight = 212;

    /// <summary>Default window: four times the presentation frame.</summary>
    public const int DefaultWidth = DesignWidth * 4;

    /// <summary>Default window: four times the presentation frame.</summary>
    public const int DefaultHeight = DesignHeight * 4;

    /// <summary>The largest share of the screen the starting window may take on each axis.</summary>
    public const float MaxScreenFraction = 0.8f;

    /// <summary>
    /// The default window, shrunk when needed so it fits in <see cref="MaxScreenFraction"/> of a
    /// <paramref name="screenWidth"/> x <paramref name="screenHeight"/> screen. A notebook screen is often
    /// smaller than the 4x window.
    /// </summary>
    /// <remarks>
    /// The window keeps the frame's aspect ratio. It prefers a whole multiple of the 256x212 frame, so the pixel
    /// art stays even; on a screen too small even for 1x it scales below 1x. An unknown screen size (zero or
    /// negative) keeps the default.
    /// </remarks>
    public static (int Width, int Height) InitialSize(int screenWidth, int screenHeight)
    {
        if (screenWidth <= 0 || screenHeight <= 0)
            return (DefaultWidth, DefaultHeight);

        float maxWidth = screenWidth * MaxScreenFraction;
        float maxHeight = screenHeight * MaxScreenFraction;
        if (DefaultWidth <= maxWidth && DefaultHeight <= maxHeight)
            return (DefaultWidth, DefaultHeight);

        float fit = Math.Min(maxWidth / DesignWidth, maxHeight / DesignHeight);
        float scale = fit >= 1f ? MathF.Floor(fit) : fit;
        return (Math.Max(1, (int)(DesignWidth * scale)), Math.Max(1, (int)(DesignHeight * scale)));
    }
}
