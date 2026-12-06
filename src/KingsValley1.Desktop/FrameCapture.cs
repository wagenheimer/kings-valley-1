using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// <c>KV1_CAPTURE_DIR=&lt;new directory&gt;</c> saves every presented frame as <c>frame000000.png</c>, optionally only
/// between <c>KV1_CAPTURE_FROM</c> and <c>KV1_CAPTURE_TO</c> (frame numbers). With a capture the game runs one tick
/// per drawn frame instead of keeping wall-clock time, so the sequence plays back at exactly 60 frames per second
/// however long each PNG takes to write. The game's own sound is rendered offline beside it (<c>audio.wav</c>).
/// </summary>
internal static class FrameCapture
{
    private static readonly string? Directory = Environment.GetEnvironmentVariable("KV1_CAPTURE_DIR");
    private static readonly int From = ReadInt("KV1_CAPTURE_FROM", 0);
    private static readonly int To = ReadInt("KV1_CAPTURE_TO", int.MaxValue);
    private static Texture2D? _texture;
    private static Color[]? _pixels;

    /// <summary>True when frames are being saved.</summary>
    public static bool Active => !string.IsNullOrWhiteSpace(Directory);

    /// <summary>True when the game should step once per drawn frame: a capture or a scripted demo.</summary>
    public static bool Deterministic => Active || DemoInput.Active;

    /// <summary>True when the frame being drawn now is saved (inside KV1_CAPTURE_FROM..KV1_CAPTURE_TO).</summary>
    public static bool SavesCurrentFrame => Active && Frame >= From && Frame <= To;

    /// <summary>The number of frames drawn so far.</summary>
    public static int Frame { get; private set; }

    /// <summary>Where offline audio and other capture side files go.</summary>
    public static string? OutputDirectory => Directory;

    /// <summary>
    /// While capturing, every frame is drawn into this target instead of the window, then copied to the window.
    /// Reading the window's back buffer is unreliable on OpenGL: a covered or minimized window keeps stale pixels.
    /// </summary>
    private static RenderTarget2D? _screen;

    /// <summary>Call at the start of Draw: while capturing, makes the offscreen screen the drawing target.</summary>
    public static void BeginFrame(GraphicsDevice device)
    {
        if (!Active) return;
        int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
        if (_screen == null || _screen.Width != width || _screen.Height != height)
        {
            _screen?.Dispose();
            _screen = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        device.SetRenderTarget(_screen);
    }

    /// <summary>Binds the screen: the offscreen target while capturing, otherwise the window's back buffer.</summary>
    public static void BindScreen(GraphicsDevice device) => device.SetRenderTarget(Active ? _screen : null);

    /// <summary>Saves the drawn frame and shows it in the window; call at the end of Draw.</summary>
    public static void Capture(GraphicsDevice device, SpriteBatch batch)
    {
        int frame = Frame++;
        if (!Active || _screen == null) return;
        device.SetRenderTarget(null);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        batch.Draw(_screen, Vector2.Zero, Color.White);
        batch.End();
        if (frame < From || frame > To) return;
        int width = _screen.Width, height = _screen.Height;
        if (_texture == null || _texture.Width != width || _texture.Height != height)
        {
            _texture?.Dispose();
            _texture = new Texture2D(device, width, height, false, SurfaceFormat.Color);
            _pixels = new Color[width * height];
        }
        _screen.GetData(_pixels!);
        for (int i = 0; i < _pixels!.Length; i++) _pixels[i].A = 255;
        _texture.SetData(_pixels);
        System.IO.Directory.CreateDirectory(Directory!);
        using var stream = File.Create(Path.Combine(Directory!, $"frame{frame:000000}.png"));
        _texture.SaveAsPng(stream, width, height);
    }

    /// <summary>Releases the offscreen screen and the readback texture; call when the graphics device goes away.</summary>
    public static void Release()
    {
        _screen?.Dispose(); _screen = null;
        _texture?.Dispose(); _texture = null;
        _pixels = null;
    }

    private static int ReadInt(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int value) ? value : fallback;
}
