namespace KingsValley1.Bootstrap;

/// <summary>
/// Turns a held stick direction into menu steps, like the D-pad: one step when it tilts, then steady repeats while it
/// stays tilted. Fed once per update with <see cref="PadDirection.Read"/>; every menu then asks <see cref="Up"/>,
/// <see cref="Down"/> and so on.
/// </summary>
public sealed class StickRepeat
{
    /// <summary>Updates before the first repeat, then between repeats.</summary>
    public const int FirstRepeat = 22, NextRepeat = 6;

    private int _held, _frames;

    /// <summary>The directions (<see cref="PadDirection"/> bits) that step on this update.</summary>
    public int Pressed { get; private set; }

    public bool Up => (Pressed & PadDirection.Up) != 0;
    public bool Down => (Pressed & PadDirection.Down) != 0;
    public bool Left => (Pressed & PadDirection.Left) != 0;
    public bool Right => (Pressed & PadDirection.Right) != 0;

    /// <summary>Below this tilt a menu ignores the stick: firmer than in play, so a resting thumb never moves it.</summary>
    public const float MenuDeadZone = 0.5f;

    /// <summary>
    /// The one direction a menu reads from the stick: its stronger axis only, so pushing up a little off-center
    /// never also changes a left/right setting.
    /// </summary>
    /// <param name="stickY">Up positive (MonoGame's convention).</param>
    public static int MenuDirection(float stickX, float stickY)
    {
        if (stickX * stickX + stickY * stickY < MenuDeadZone * MenuDeadZone) return 0;
        if (MathF.Abs(stickY) >= MathF.Abs(stickX)) return stickY > 0 ? PadDirection.Up : PadDirection.Down;
        return stickX > 0 ? PadDirection.Right : PadDirection.Left;
    }

    /// <summary>Advances one update with the stick pointing <paramref name="direction"/> (0 at rest).</summary>
    public void Step(int direction)
    {
        if (direction != _held)
        {
            // A new tilt steps at once, but only in the directions just added: drifting into a diagonal
            // does not step the old direction a second time.
            Pressed = direction & ~_held;
            _held = direction;
            _frames = 0;
            return;
        }
        _frames++;
        bool repeat = direction != 0 && _frames >= FirstRepeat && (_frames - FirstRepeat) % NextRepeat == 0;
        Pressed = repeat ? direction : 0;
    }
}
