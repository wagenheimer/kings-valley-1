namespace KingsValley1.Bootstrap;

/// <summary>
/// Turns a gamepad's d-pad and left stick into the game's direction bits (1 up, 2 down, 4 left, 8 right).
/// </summary>
/// <remarks>
/// A stick is rarely pushed at exactly 45 degrees. With a fixed 0.5 threshold per axis, a diagonal held mostly
/// upward lost its horizontal part, so Vick stopped short of the stair he was walking to. Here the stick is read
/// in sectors instead: the horizontal part counts up to about 72 degrees from the floor, the vertical part from
/// 30 degrees, so a diagonal keeps walking and takes the stair once it reaches it, as Right+Up does on the keyboard.
/// </remarks>
public static class PadDirection
{
    public const int Up = 1, Down = 2, Left = 4, Right = 8;

    /// <summary>Below this tilt the stick is at rest.</summary>
    public const float DeadZone = 0.35f;

    /// <summary>Share of the tilt an axis needs to count: generous for horizontal, stricter for vertical.</summary>
    public const float HorizontalShare = 0.3f, VerticalShare = 0.5f;

    /// <param name="stickX">Left stick X, right positive.</param>
    /// <param name="stickY">Left stick Y, up positive (MonoGame's convention).</param>
    public static int Read(float stickX, float stickY, bool padUp, bool padDown, bool padLeft, bool padRight)
    {
        bool up = padUp, down = padDown, left = padLeft, right = padRight;
        float magnitude = MathF.Sqrt(stickX * stickX + stickY * stickY);
        if (magnitude >= DeadZone)
        {
            if (MathF.Abs(stickX) >= magnitude * HorizontalShare) { left |= stickX < 0; right |= stickX > 0; }
            if (MathF.Abs(stickY) >= magnitude * VerticalShare) { up |= stickY > 0; down |= stickY < 0; }
        }
        // Opposite directions cancel the second, as the keyboard reading does (Up wins over Down, Left over Right).
        return (up ? Up : down ? Down : 0) | (left ? Left : right ? Right : 0);
    }
}
