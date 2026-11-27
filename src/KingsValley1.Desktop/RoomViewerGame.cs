using System.Text.Json;
using KingsValley1.Extraction.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Desktop;

internal sealed class RoomViewerGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly RoomViewerSession _session;
    private readonly string? _evidence;
    private readonly List<object> _captures = [];
    private SpriteBatch _batch = null!;
    private Texture2D _background = null!, _actors = null!;
    private KeyboardState _previous;
    private int _frame, _guide = -1;

    public RoomViewerGame(RoomViewerSession session, string? evidence)
    {
        _session = session; _evidence = evidence;
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1024, PreferredBackBufferHeight = 848, SynchronizeWithVerticalRetrace = true };
        Window.AllowUserResizing = true; IsMouseVisible = true;
        IsFixedTimeStep = true; TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60);
    }
    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _background = new Texture2D(GraphicsDevice, 256, 192);
        _actors = new Texture2D(GraphicsDevice, 256, 192);
        _actors.SetData(Colors(_session.ActorIndices(), transparent: true));
        Refresh();
    }
    private static Color[] Colors(byte[] indices, bool transparent = false) => indices.Select(index =>
    {
        var color = Tms9918.Palette[index];
        return transparent && index == 0 ? Color.Transparent : new Color(color.R, color.G, color.B);
    }).ToArray();
    private void Refresh()
    {
        _background.SetData(Colors(_guide >= 0 ? _session.GuideIndices(_guide) : _session.BackgroundIndices()));
        Window.Title = $"King's Valley I - ROOM VIEWER | Pyramid {_session.Pyramid+1:00} / Room {_session.Room+1} | Left/Right: room | PgUp/PgDn: pyramid | G: remove item | R: restore | A: actor snapshot | F1: edition guide";
    }
    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        bool Pressed(Keys key) => keys.IsKeyDown(key) && !_previous.IsKeyDown(key);
        bool dirty = false;
        if (Pressed(Keys.Escape)) { if (_guide >= 0) { _guide = -1; dirty = true; } else Exit(); }
        if (Pressed(Keys.F1)) { _guide = _guide >= 1 ? -1 : _guide + 1; dirty = true; }
        if (_guide < 0)
        {
            if (Pressed(Keys.Left)) { _session.ChangeRoom(-1); dirty = true; }
            if (Pressed(Keys.Right)) { _session.ChangeRoom(1); dirty = true; }
            if (Pressed(Keys.PageUp)) { _session.ChangePyramid(-1); dirty = true; }
            if (Pressed(Keys.PageDown)) { _session.ChangePyramid(1); dirty = true; }
            if (Pressed(Keys.G)) { _session.HideNextItem(); dirty = true; }
            if (Pressed(Keys.R)) { _session.RestoreItems(); dirty = true; }
            if (Pressed(Keys.A)) _session.ShowActorEvidence = !_session.ShowActorEvidence;
        }
        if (_evidence != null)
        {
            if (_frame == 60) { _session.HideNextItem(); dirty = true; }
            if (_frame == 120) { _session.ChangePyramid(1); _session.ChangeRoom(1); dirty = true; }
            if (_frame == 180) { _session.ChangePyramid(-1); _session.ShowActorEvidence = true; dirty = true; }
            if (_frame == 240) { _guide = 0; dirty = true; }
            if (_frame == 300) { _guide = 1; dirty = true; }
            if (_frame == 360)
            {
                File.WriteAllText(Path.Combine(_evidence, "runtime.json"), JsonSerializer.Serialize(new { Mode = "Room viewer; no gameplay simulation", Captures = _captures }, new JsonSerializerOptions { WriteIndented = true }));
                Exit();
            }
        }
        if (dirty) Refresh();
        _previous = keys;
        base.Update(gameTime);
    }
    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        var viewport = NativeViewport.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var target = new Rectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _batch.Draw(_background, target, Color.White);
        if (_guide < 0 && _session.ShowActorEvidence && _session.CanShowActors) _batch.Draw(_actors, target, Color.White);
        _batch.End();
        _frame++;
        if (_evidence != null && _frame is 30 or 90 or 150 or 210 or 270 or 330)
        {
            string name = $"frame-{_frame:000}.bmp";
            WriteBackBuffer(Path.Combine(_evidence, name));
            _captures.Add(new { File = name, Frame = _frame, Pyramid = _session.Pyramid+1, _session.Room, _session.HiddenCount, _session.ShowActorEvidence, GuidePage = _guide, viewport.Scale });
        }
        base.Draw(gameTime);
    }
    private void WriteBackBuffer(string path)
    {
        int width = GraphicsDevice.PresentationParameters.BackBufferWidth, height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var pixels = new Color[width*height]; GraphicsDevice.GetBackBufferData(pixels);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4D42); writer.Write(54+width*height*4); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(width); writer.Write(-height); writer.Write((ushort)1); writer.Write((ushort)32);
        writer.Write(0); writer.Write(width*height*4); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        foreach (var pixel in pixels) { writer.Write(pixel.B); writer.Write(pixel.G); writer.Write(pixel.R); writer.Write((byte)255); }
    }
    protected override void UnloadContent() { _background.Dispose(); _actors.Dispose(); _batch.Dispose(); base.UnloadContent(); }
}
