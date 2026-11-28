using System.Text.Json;
using KingsValley1.Extraction.Presentation;
using KingsValley1.Extraction.Gameplay;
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
    private readonly bool _motionSmoke;
    private readonly bool _startLab;
    private readonly bool _stairSmoke;
    private readonly string? _itemSmoke;
    private bool _lab, _combatShot, _deathRestarted;
    private int _gameOverAt=-1,_newRunAt=-1,_lastWipeCapture=-1;
    private PlayerLifeState? _lastLifeCapture;
    private readonly Dictionary<(HeldTool, int, int), Texture2D> _poses = [];
    private readonly Dictionary<(int Pattern,int Color),Texture2D> _mummyPoses=[];
    private readonly Dictionary<int, Texture2D> _knifePoses = [];
    private readonly List<object> _motionStates = [];
    private readonly List<object> _captures = [];
    private SpriteBatch _batch = null!;
    private RenderTarget2D? _sceneTarget;
    private Texture2D _background = null!, _actors = null!;
    private KeyboardState _previous;
    private int _frame, _guide = -1;

    public RoomViewerGame(RoomViewerSession session, string? evidence, bool motionSmoke = false, bool startLab = false, bool stairSmoke = false, string? itemSmoke = null)
    {
        _session = session; _evidence = evidence; _motionSmoke = motionSmoke || stairSmoke || itemSmoke != null; _itemSmoke = itemSmoke; _startLab = startLab; _stairSmoke = stairSmoke;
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
        foreach (HeldTool held in new[] { HeldTool.None, HeldTool.Knife, HeldTool.Pickaxe })
          for (int frame = 0; frame < 10; frame++)
            for (int facing = 1; facing <= 2; facing++)
            {
                var pose = new Texture2D(GraphicsDevice, 16, 16);
                pose.SetData(Colors(_session.PlayerPoseIndices(frame, facing, held), transparent: true));
                _poses.Add((held, frame, facing), pose);
            }
        foreach(var pose in _session.MummyPoses)
        {
            var texture=new Texture2D(GraphicsDevice,16,16); texture.SetData(Colors(_session.MummyPoseIndices(pose.Pattern,pose.Color),transparent:true)); _mummyPoses.Add(pose,texture);
        }
        for (int pattern = 0xF0; pattern <= 0xFC; pattern += 4)
        {
            var texture = new Texture2D(GraphicsDevice, 16, 16);
            texture.SetData(Colors(_session.KnifePoseIndices(pattern), transparent: true)); _knifePoses.Add(pattern, texture);
        }
        if (_motionSmoke || _startLab) { _lab = true; if (_itemSmoke=="death") _session.StartDeathLab(); else if (_itemSmoke != null) _session.StartItemLab(_itemSmoke == "dig" ? "pickaxe" : _itemSmoke is "throw" or "combat" ? "knife" : _itemSmoke); else if (_stairSmoke) _session.StartStairLab(); else _session.StartPlayerLab(); }
        Refresh();
    }
    private static Color[] Colors(byte[] indices, bool transparent = false) => indices.Select(index =>
    {
        var color = Tms9918.Palette[index];
        return transparent && index == 0 ? Color.Transparent : new Color(color.R, color.G, color.B);
    }).ToArray();
    private void Refresh()
    {
        byte[] background = _guide >= 0 ? _session.GuideIndices(_guide) : _session.BackgroundIndices();
        _background.SetData(Colors(background));
        if (_evidence != null) File.WriteAllBytes(Path.Combine(_evidence, $"background-{_frame:000}.indices.bin"), background);
        if (_lab) { Window.Title = $"King's Valley I - PLAYER LAB | Pyramid {_session.Pyramid+1:00} | Gems {_session.GemsCollected}/{_session.TotalGems} | Held: {_session.Held} | Arrows: move/stairs | Lives: {_session.Reserves} spare | {_session.LifeState} | Space: jump/use tool | R: new run | P: viewer | Door entry/progression pending"; return; }
        Window.Title = $"King's Valley I - ROOM VIEWER | Pyramid {_session.Pyramid+1:00} / Room {_session.Room+1} | Left/Right: room | PgUp/PgDn: pyramid | G: remove item | R: restore | A: actor snapshot | P: player lab | F1: edition guide";
    }
    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        bool Pressed(Keys key) => keys.IsKeyDown(key) && !_previous.IsKeyDown(key);
        bool dirty = false;
        if (!IsActive && _evidence == null) { _previous = keys; base.Update(gameTime); return; }
        if (Pressed(Keys.Escape)) { if (_guide >= 0) { _guide = -1; dirty = true; } else Exit(); }
        if (Pressed(Keys.F1)) { _guide = _guide >= 1 ? -1 : _guide + 1; dirty = true; }
        if (_guide < 0 && Pressed(Keys.P))
        {
            _lab = !_lab;
            if (_lab) _session.StartPlayerLab(); else _session.EndPlayerLab();
            dirty = true;
        }
        if (_guide < 0 && _lab)
        {
            if (Pressed(Keys.R)) { _session.StartPlayerLab(); dirty = true; }
            int input = (keys.IsKeyDown(Keys.Up) ? 1 : keys.IsKeyDown(Keys.Down) ? 2 : 0) | (keys.IsKeyDown(Keys.Left) ? 4 : keys.IsKeyDown(Keys.Right) ? 8 : 0) | (keys.IsKeyDown(Keys.Space) ? 16 : 0);
            if (_motionSmoke) input = _itemSmoke != null
                ? (_itemSmoke is "dig" or "throw" && _frame == 100 ? 24 : _frame >= 60 && _session.Player!.X > _session.ItemSmokeTargetX ? 4 : 0)
                : _stairSmoke
                ? (_frame is >= 60 and < 190 ? _session.StairSmokeInput : 0)
                : (_frame is >= 60 and < 150 ? 8 : _frame is >= 150 and < 180 ? 16 : 0);
            if(_itemSmoke=="combat" && _frame>=200)
            {
                input=0;
                if(!_combatShot && _session.PrepareCombatShot()) { _combatShot=true; input=24; }
            }
            if(_itemSmoke=="death" && _frame>=180)
            {
                input=0;
                if(!_deathRestarted)
                {
                    if(_session.LifeState==PlayerLifeState.GameOver)
                    {
                        if(_gameOverAt<0) _gameOverAt=_frame;
                        if(_frame>=_gameOverAt+30) { _session.StartPlayerLab(); _deathRestarted=true; _newRunAt=_frame; dirty=true; }
                    }
                    else _session.PrepareFatalContact();
                }
            }
            if (_session.StepPlayer(input)) dirty = true;
            if (_motionSmoke && _session.Player is { } player)
                _motionStates.Add(new { Step = _motionStates.Count, RenderFrame = _frame, Input = input, player.X, player.Y, player.Fraction, player.Status, player.Frame, player.StairDirection, _session.Held, _session.Score, _session.GemsCollected, DigRemaining = player.Digging?.Remaining, DigWait = player.Digging?.Wait, WorldTick = _session.WorldTick, _session.LifeState, _session.Reserves, _session.WipeColumns, Mummies = _session.Mummies.Select(m=>new { m.Status,m.X,m.Y,m.Frame,m.Timer,m.Visible,m.Type }).ToArray(), Knives = _session.Knives.Select(k => new { k.Status, k.X, k.Y, k.Facing, k.SpriteVisible }).ToArray() });
        }
        if (_guide < 0 && !_lab)
        {
            if (Pressed(Keys.Left)) { _session.ChangeRoom(-1); dirty = true; }
            if (Pressed(Keys.Right)) { _session.ChangeRoom(1); dirty = true; }
            if (Pressed(Keys.PageUp)) { _session.ChangePyramid(-1); dirty = true; }
            if (Pressed(Keys.PageDown)) { _session.ChangePyramid(1); dirty = true; }
            if (Pressed(Keys.G)) { _session.HideNextItem(); dirty = true; }
            if (Pressed(Keys.R)) { _session.RestoreItems(); dirty = true; }
            if (Pressed(Keys.A)) _session.ShowActorEvidence = !_session.ShowActorEvidence;
        }
        if (_motionSmoke && (_itemSmoke=="death" ? _deathRestarted && _frame>=_newRunAt+30 : _frame == (_itemSmoke=="combat"?760:270)))
        {
            File.WriteAllText(Path.Combine(_evidence!, "runtime.json"), JsonSerializer.Serialize(new { Mode = "Managed player motion lab; incomplete gameplay", Captures = _captures, Trace = _motionStates }, new JsonSerializerOptions { WriteIndented = true }));
            Exit();
        }
        if (_evidence != null && !_motionSmoke)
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
        int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        if (_sceneTarget == null || _sceneTarget.Width != width || _sceneTarget.Height != height)
        {
            _sceneTarget?.Dispose();
            _sceneTarget = new RenderTarget2D(GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(Color.Black);
        var viewport = NativeViewport.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var target = new Rectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _batch.Draw(_background, target, Color.White);
        if (_guide < 0 && !_lab && _session.ShowActorEvidence && _session.CanShowActors) _batch.Draw(_actors, target, Color.White);
        if (_guide < 0 && _lab)
            foreach(var mummy in _session.Mummies.Reverse().Where(m=>m.Visible && m.X/256==_session.Room))
                _batch.Draw(_mummyPoses[(mummy.Pattern,mummy.Color)],new Rectangle(viewport.X+(mummy.X&255)*viewport.Scale,viewport.Y+mummy.SpriteY*viewport.Scale,16*viewport.Scale,16*viewport.Scale),Color.White);
        if (_guide < 0 && _lab && _session.Player is { } player)
        {
            int facing = (player.Facing & 1) != 0 ? 1 : 2;
            int y = player.Y + (player.Frame & 1) - 1;
            var position = new Rectangle(viewport.X + player.X*viewport.Scale, viewport.Y+y*viewport.Scale, 16*viewport.Scale, 16*viewport.Scale);
            _batch.Draw(_poses[(_session.Held, player.Frame, facing)], position, Color.White);
        }
        if (_guide < 0 && _lab)
            foreach (var knife in _session.Knives.Reverse().Where(k => k.SpriteVisible && k.SpriteX/256 == _session.Room))
                _batch.Draw(_knifePoses[knife.SpritePattern], new Rectangle(viewport.X + (knife.SpriteX&255)*viewport.Scale, viewport.Y + knife.SpriteY*viewport.Scale, 16*viewport.Scale, 16*viewport.Scale), Color.White);
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _batch.Draw(_sceneTarget, new Rectangle(0, 0, width, height), Color.White);
        _batch.End();
        _frame++;
        if (_evidence != null && (_itemSmoke=="death" ? (_frame is 30 or 90 || _session.LifeState!=_lastLifeCapture || (_session.WipeColumns is 8 or 16 or 24 or 32 && _session.WipeColumns!=_lastWipeCapture)) : _itemSmoke == "combat" ? _frame is 30 or 90 or 180 or 205 or 210 or 220 or 240 or 260 or 400 or 550 or 700 : _itemSmoke == "throw" ? _frame is 30 or 90 or 105 or 110 or 120 or 130 or 140 or 160 or 180 or 200 or 240 : _motionSmoke ? _frame is 30 or 90 or 165 or 240 : _frame is 30 or 90 or 150 or 210 or 270 or 330))
        {
            string name = $"frame-{_frame:000}.bmp";
            WriteGpuFrame(Path.Combine(_evidence, name));
            _lastLifeCapture=_session.LifeState; _lastWipeCapture=_session.WipeColumns;
            _captures.Add(new { _session.LifeState, _session.Reserves, _session.WipeColumns, File = name, Frame = _frame, Pyramid = _session.Pyramid+1, _session.Room, _session.HiddenCount, _session.ShowActorEvidence, GuidePage = _guide, PlayerX = _session.Player?.X, PlayerY = _session.Player?.Y, _session.Score, _session.Held, _session.GemsCollected, viewport.Scale });
        }
        base.Draw(gameTime);
    }
    private void WriteGpuFrame(string path)
    {
        int width = _sceneTarget!.Width, height = _sceneTarget.Height;
        var pixels = new Color[width*height]; _sceneTarget.GetData(pixels);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4D42); writer.Write(54+width*height*4); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(width); writer.Write(-height); writer.Write((ushort)1); writer.Write((ushort)32);
        writer.Write(0); writer.Write(width*height*4); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        foreach (var pixel in pixels) { writer.Write(pixel.B); writer.Write(pixel.G); writer.Write(pixel.R); writer.Write((byte)255); }
    }
    protected override void UnloadContent() { _sceneTarget?.Dispose(); foreach(var pose in _mummyPoses.Values) pose.Dispose(); foreach (var pose in _knifePoses.Values) pose.Dispose(); foreach (var pose in _poses.Values) pose.Dispose(); _background.Dispose(); _actors.Dispose(); _batch.Dispose(); base.UnloadContent(); }
}
