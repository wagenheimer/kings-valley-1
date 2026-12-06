using System.Runtime.InteropServices;
using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Editor;
using KingsValley1.Extraction.Presentation;
using KingsValley1.Extraction.Gameplay;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Desktop;

internal sealed partial class RoomViewerGame : Game
{
    private string? _audioPath;
    private GameAudio? _audio;
    private readonly GraphicsDeviceManager _graphics;
    private RoomViewerSession? _session;
    private readonly FirstRunCache? _cache;
    private readonly string _cacheRoot;
    private readonly string? _evidence;
    private readonly bool _motionSmoke;
    private readonly bool _startLab;
    private readonly bool _stairSmoke;
    private readonly string? _itemSmoke;
    private bool _lab, _combatShot, _deathRestarted;
    // Native menu wait before SetDemo: 256 logic calls on the title screen.
    private const int AttractDemoDelay = 256;
    private static readonly Buttons[] AllButtons = Enum.GetValues<Buttons>();
    private bool _attractDemo, _attractPending;
    private int _stepHold;
    private int _gameOverAt = -1, _newRunAt = -1, _lastWipeCapture = -1;
    private PlayerLifeState? _lastLifeCapture;
    private readonly Dictionary<(HeldTool, int, int), Texture2D> _poses = [];
    private readonly Dictionary<(int Pattern, int Color), Texture2D> _mummyPoses = [];
    private readonly Dictionary<int, Texture2D> _knifePoses = [];
    private readonly Dictionary<(int Pattern, int Color), Texture2D> _mapPoses = [];
    private readonly List<object> _motionStates = [];
    private readonly List<object> _captures = [];
    private SpriteBatch _batch = null!;
    private RenderTarget2D? _sceneTarget, _uiTarget, _shotTarget;
    private PixelFont _font = null!;
    private Texture2D? _doorFront, _background, _actors;
    private KeyboardState _previous;
    private GamePadState _prevPad;
    private MouseState _prevMouse;
    private int _frame, _guide = -1;
    private string? _lastExitCapture;
    private int _exitFinishedAt = -1;

    private enum TitlePhase { None, KonamiLogo, TitleScreen, Starting }
    private readonly StartupMenuController? _startupMenu;
    private readonly SystemMenuController _systemMenu = new();
    private readonly SaveStateStore _saveStates;
    private EditionEntry[] _editions = [];
    private SaveStateSummary[] _saveSlots = [];
    private readonly Texture2D?[] _saveThumbnails = new Texture2D?[SaveStateStore.SlotCount];
    private byte[]? _pauseScreenshotBmp;
    private UserPreferences _preferences;
    private bool _inStartup;
    private TitlePhase _titlePhase;
    private int _titleFrames, _titleSelection;
    // Native game timer during the cartridge title (E003): it advances every frame on the menu, and the entry
    // stairs move on its phase. Starts from the intro stream's end value.
    private int _titleTimer;
    private byte[]? _pendingBytes, _autoExtractSource;
    private Task<(byte[] Bytes, CachedGame Prepared)>? _extractTask;
    private Task<string?>? _browseTask;
    private string? _extractStatus, _lastReportPath;
    private readonly bool _openReport;
    private readonly object _statusLock = new();
    private bool _startEditor, _testPlaying, _customPlaying;
    private string _customTitle = "";
    private bool Playing => _testPlaying || _customPlaying;
    private int _testPyramid;
    private LevelEditorScreen? _editorScreen;

    public RoomViewerGame(
        RoomViewerSession? session,
        string? evidence,
        bool motionSmoke = false,
        bool startLab = false,
        bool stairSmoke = false,
        string? itemSmoke = null,
        string? audioPath = null,
        FirstRunCache? cache = null,
        string? cacheRoot = null,
        bool showStartupMenu = false,
        byte[]? autoExtractSource = null,
        bool openReport = true,
        bool startEditor = false,
        string? editorSmoke = null)
    {
        _editorSmoke = editorSmoke;
        _openReport = openReport;
        _startEditor = startEditor;
        _session = session;
        _audioPath = audioPath;
        _cache = cache;
        _cacheRoot = cacheRoot ?? FirstRunCache.DefaultRoot;
        _autoExtractSource = autoExtractSource;
        _saveStates = new SaveStateStore(_cacheRoot);
        _evidence = evidence;
        _motionSmoke = motionSmoke || stairSmoke || itemSmoke != null;
        _itemSmoke = itemSmoke;
        _startLab = startLab;
        _stairSmoke = stairSmoke;
        _preferences = UserPreferences.Load(_cacheRoot);
        _inStartup = showStartupMenu || session == null;
        if (_cache != null) _editions = EditionCatalog.Discover(_cache);
        if (_cache != null || _inStartup)
            _startupMenu = new StartupMenuController(session != null && !showStartupMenu, session?.EditionName ?? "", _editions);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = WindowSizing.DefaultWidth,
            PreferredBackBufferHeight = WindowSizing.DefaultHeight,
            SynchronizeWithVerticalRetrace = true,
            IsFullScreen = evidence == null && !FrameCapture.Deterministic && _preferences.Fullscreen
        };
        // Evidence and editor smoke runs keep the fixed 1024x848 window they were measured with.
        if (evidence == null && editorSmoke == null && !_graphics.IsFullScreen && !ApplyRequestedWindowSize()) FitWindowToScreen();
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60);
        if (FrameCapture.Deterministic)
        {
            // One tick per drawn frame: a capture plays back at exactly 60 fps however slowly it was saved.
            IsFixedTimeStep = false;
            _graphics.SynchronizeWithVerticalRetrace = false;
        }
    }

    /// <summary><c>KV1_START=pyramid</c> (1-based, entering through the door) or <c>pyramid,room,x,y</c> (standing there).</summary>
    private static (int Pyramid, (int Room, int X, int Y)? At)? StartAtRequest()
    {
        string? text = Environment.GetEnvironmentVariable("KV1_START");
        if (string.IsNullOrWhiteSpace(text)) return null;
        int[] parts = text.Split(',').Select(int.Parse).ToArray();
        return parts.Length == 4 ? (parts[0] - 1, (parts[1], parts[2], parts[3])) : (parts[0] - 1, null);
    }

    /// <summary><c>KV1_WINDOW=WIDTHxHEIGHT</c> fixes the window size, for captures and screenshots.</summary>
    private bool ApplyRequestedWindowSize()
    {
        string? requested = Environment.GetEnvironmentVariable("KV1_WINDOW");
        var parts = requested?.Split('x', 'X');
        if (parts is not { Length: 2 } || !int.TryParse(parts[0], out int width) || !int.TryParse(parts[1], out int height)) return false;
        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        Console.WriteLine($"[Video] KV1_WINDOW -> window {width}x{height}");
        return true;
    }

    /// <summary>
    /// The 4x window (1024x848) is taller than many notebook screens, so the game starts at most 80% of the
    /// screen. The display is read here, after the base constructor has started SDL; the device is created later
    /// with this back buffer size.
    /// </summary>
    private void FitWindowToScreen()
    {
        try
        {
            var display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            var (width, height) = WindowSizing.InitialSize(display.Width, display.Height);
            _graphics.PreferredBackBufferWidth = width;
            _graphics.PreferredBackBufferHeight = height;
            Console.WriteLine($"[Video] screen {display.Width}x{display.Height} -> starting window {width}x{height}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Video] cannot read the screen size; keeping the default window: {ex.Message}");
        }
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _font = new PixelFont(GraphicsDevice);
        _uiTarget = new RenderTarget2D(GraphicsDevice, 256, 192, false, SurfaceFormat.Color, DepthFormat.None);
        _shotTarget = new RenderTarget2D(GraphicsDevice, 256, 192, false, SurfaceFormat.Color, DepthFormat.None);
        if (_session != null)
            LoadSessionResources();
        else
        {
            Window.Title = "King's Valley I - Startup";
            if (_autoExtractSource != null)
            {
                byte[] source = _autoExtractSource;
                _autoExtractSource = null;
                StartExtraction(source);
            }
        }
    }

    private void LoadSessionResources()
    {
        var session = _session!;
        _audio?.Dispose();
        _audio = _audioPath != null
            ? new GameAudio(_audioPath, session.SourceSha1, _preferences.NormalizedAudioProfile, _preferences.MusicEnabled, _preferences.SoundEffectsEnabled)
            : null;
        DisposeSessionTextures();
        _background = new Texture2D(GraphicsDevice, 256, 192);
        _actors = new Texture2D(GraphicsDevice, 256, 192);
        _actors.SetData(Colors(session.ActorIndices(), transparent: true));
        _doorFront = new Texture2D(GraphicsDevice, 16, 32);
        _doorFront.SetData(Colors(session.DoorFrontIndices(), transparent: true));
        SetWindowIconFromPlayerSprite(session);
        if (session.MapAvailable)
            foreach (int pattern in session.MapPatterns)
                foreach (int color in session.MapColors)
                {
                    var texture = new Texture2D(GraphicsDevice, 16, 16);
                    texture.SetData(Colors(session.MapSpriteIndices(pattern, color), transparent: true));
                    _mapPoses[(pattern, color)] = texture;
                }
        foreach (HeldTool held in new[] { HeldTool.None, HeldTool.Knife, HeldTool.Pickaxe })
            for (int frame = 0; frame < 10; frame++)
                for (int facing = 1; facing <= 2; facing++)
                {
                    var pose = new Texture2D(GraphicsDevice, 16, 16);
                    pose.SetData(Colors(session.PlayerPoseIndices(frame, facing, held), transparent: true));
                    _poses[(held, frame, facing)] = pose;
                }
        foreach (var pose in session.MummyPoses)
        {
            var texture = new Texture2D(GraphicsDevice, 16, 16);
            texture.SetData(Colors(session.MummyPoseIndices(pose.Pattern, pose.Color), transparent: true));
            _mummyPoses[pose] = texture;
        }
        for (int pattern = 0xF0; pattern <= 0xFC; pattern += 4)
        {
            var texture = new Texture2D(GraphicsDevice, 16, 16);
            texture.SetData(Colors(session.KnifePoseIndices(pattern), transparent: true));
            _knifePoses[pattern] = texture;
        }
        if (_evidence == null && !_inStartup && StartAtRequest() is { } start)
        {
            // KV1_START: straight into a pyramid, for captures of a single scene.
            _titlePhase = TitlePhase.None;
            _lab = true;
            session.StartPlayerLab(start.Pyramid, enterThroughDoor: start.At == null, startAt: start.At);
            Console.WriteLine($"[Demo] KV1_START pyramid {start.Pyramid + 1} at {start.At?.ToString() ?? "the entry door"}");
        }
        else if (_motionSmoke || _startLab)
        {
            if (_evidence == null && !_inStartup && (session.HasKonamiLogo || session.HasTitleScreen || session.TitleIntro != null))
            {
                _lab = false;
                _titlePhase = session.HasKonamiLogo || session.TitleIntro != null ? TitlePhase.KonamiLogo : TitlePhase.TitleScreen;
                _titleFrames = 0;
                _titleSelection = 0;
            }
            else
            {
                _titlePhase = TitlePhase.None;
                _lab = true;
                if (_itemSmoke == "exit") session.StartPlayerLab();
                else if (_itemSmoke == "trap") session.StartTrapLab();
                else if (_itemSmoke == "fall") session.StartFallLab();
                else if (_itemSmoke == "death") session.StartDeathLab();
                else if (_itemSmoke != null) session.StartItemLab(_itemSmoke == "dig" ? "pickaxe" : _itemSmoke is "throw" or "combat" ? "knife" : _itemSmoke);
                else if (_stairSmoke) session.StartStairLab();
                else session.StartPlayerLab();
            }
        }
        DispatchAudio();
        RefreshEditions();
        RefreshSaveSlots();
        Refresh();
        if (_startEditor) { _startEditor = false; OpenEditor(); }
    }

    private EditionEntry? OtherEdition => _session == null || _editions.Length != 2 ? null : (_session.IsExpanded ? _editions[0] : _editions[1]);
    private string? SwitchEditionLabel => OtherEdition is { IsAvailable: true } other ? $"SWITCH TO {other.ShortTitle}" : null;

    private void RefreshEditions()
    {
        if (_cache == null) return;
        _editions = EditionCatalog.Discover(_cache);
        _startupMenu?.SetEditions(_editions);
    }

    private bool CanSaveState => _session != null && _lab && !_attractDemo && _titlePhase == TitlePhase.None && _session.Player != null && !_session.DoorTransitionActive && !_session.Scrolling && _session.LifeState == PlayerLifeState.Alive;

    private void RefreshSaveSlots()
    {
        for (int i = 0; i < _saveThumbnails.Length; i++) { _saveThumbnails[i]?.Dispose(); _saveThumbnails[i] = null; }
        if (_session == null) { _saveSlots = []; return; }
        _saveSlots = _saveStates.ListSlots(_session.SourceSha1);
        for (int i = 0; i < _saveSlots.Length; i++)
        {
            string path = _saveSlots[i].ScreenshotPath;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                _saveThumbnails[i] = LoadBmpTexture(path);
        }
    }

    private Texture2D? LoadBmpTexture(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 54 + 256 * 192 * 4) return null;
        var colors = new Color[256 * 192];
        int offset = 54;
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = new Color(bytes[offset + 2], bytes[offset + 1], bytes[offset], (byte)255);
            offset += 4;
        }
        var tex = new Texture2D(GraphicsDevice, 256, 192);
        tex.SetData(colors);
        return tex;
    }

    private byte[]? CapturePauseScreenshot()
    {
        if (_session == null || _shotTarget == null || _background == null) return null;
        GraphicsDevice.SetRenderTarget(_shotTarget);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawSessionScene(new NativeViewport(0, 0, 256, 192, 1));
        _batch.End();
        FrameCapture.BindScreen(GraphicsDevice);
        var pixels = new Color[256 * 192];
        _shotTarget.GetData(pixels);
        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);
        writer.Write((ushort)0x4D42); writer.Write(54 + 256 * 192 * 4); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(256); writer.Write(-192); writer.Write((ushort)1); writer.Write((ushort)32);
        writer.Write(0); writer.Write(256 * 192 * 4); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        foreach (var p in pixels) { writer.Write(p.B); writer.Write(p.G); writer.Write(p.R); writer.Write((byte)255); }
        return ms.ToArray();
    }

    private void DisposeSessionTextures()
    {
        _background?.Dispose(); _background = null;
        _actors?.Dispose(); _actors = null;
        _doorFront?.Dispose(); _doorFront = null;
        foreach (var t in _poses.Values) t.Dispose(); _poses.Clear();
        foreach (var t in _mummyPoses.Values) t.Dispose(); _mummyPoses.Clear();
        foreach (var t in _knifePoses.Values) t.Dispose(); _knifePoses.Clear();
        foreach (var t in _mapPoses.Values) t.Dispose(); _mapPoses.Clear();
    }

    private static Color[] Colors(byte[] indices, bool transparent = false) => indices.Select(index =>
    {
        var color = Tms9918.Palette[index];
        return transparent && index == 0 ? Color.Transparent : new Color(color.R, color.G, color.B);
    }).ToArray();

    private void Refresh()
    {
        if (_session == null) return;
        byte[] background = _titlePhase == TitlePhase.KonamiLogo && _session.TitleIntro is { } intro
                ? _session.StreamIndices(intro, Math.Clamp(_titleFrames - 1, -1, intro.Frames.Count - 1))
            : _titlePhase == TitlePhase.Starting && _attractPending && _session.TitleDemo is { } demoWipe
                ? _session.StreamIndices(demoWipe, Math.Clamp(_titleFrames - 1, -1, demoWipe.Frames.Count - 1))
            : _titlePhase == TitlePhase.Starting && _session.TitleStart is { } start
                ? _session.StreamIndices(start, Math.Clamp(_titleFrames - 1, -1, start.Frames.Count - 1))
            : _titlePhase == TitlePhase.KonamiLogo ? _session.KonamiLogoIndices()
            : _titlePhase is TitlePhase.TitleScreen or TitlePhase.Starting ? _session.TitleScreenIndices()
            : _guide >= 0 ? _session.GuideIndices(_guide)
            : _session.BackgroundIndices();
        _background!.SetData(Colors(background));
        if (_evidence != null) File.WriteAllBytes(Path.Combine(_evidence, $"background-{_frame:000}.indices.bin"), background);
        if (_titlePhase == TitlePhase.KonamiLogo) { Window.Title = "King's Valley I | KONAMI"; return; }
        if (_titlePhase is TitlePhase.TitleScreen or TitlePhase.Starting) { Window.Title = $"King's Valley I - {_session.EditionName}"; return; }
        if (_attractDemo) { Window.Title = "King's Valley I - DEMO | Any key: title"; return; }
        if (_session.Ending != null) { Window.Title = "King's Valley I - CONGRATULATIONS | R: new run"; return; }
        if (_session.GameComplete) { Window.Title = _session.IsExpanded ? "King's Valley I - GOAL | R: new run | Disk ending not implemented yet" : "King's Valley I - GOAL | R: new run"; return; }
        if (_session.MapSequence is { } map) { Window.Title = $"King's Valley I - PYRAMID MAP | {map.SourcePyramid:00} to {map.Door.DestinationPyramid:00} | R: new run"; return; }
        if (_lab) { Window.Title = $"King's Valley I - {_session.EditionName} | Pyramid {_session.Pyramid + 1:00} | Gems {_session.GemsCollected}/{_session.TotalGems} | Held: {_session.Held} | Arrows: move/stairs | Lives: {_session.Reserves} spare | {_session.LifeState} | Space: jump/use tool | R: new run | ESC: menu"; return; }
        Window.Title = $"King's Valley I - ROOM VIEWER | Pyramid {_session.Pyramid + 1:00} / Room {_session.Room + 1} | Left/Right: room | PgUp/PgDn: pyramid | P: player lab | ESC: menu";
    }

    private void DispatchAudio()
    {
        if (_session == null) return;
        foreach (int id in _session.DrainSounds()) _audio?.Play(id, !_session.DoorTransitionActive);
        _audio?.Update();
    }

    private void StartExtraction(byte[] sourceBytes)
    {
        if (_cache == null || _startupMenu == null || _extractTask != null) return;
        _pendingBytes = sourceBytes;
        lock (_statusLock) _extractStatus = "Preparing content...";
        _startupMenu.BeginExtraction("Preparing content...");
        _extractTask = Task.Run(() =>
        {
            var prepared = _cache.Prepare(sourceBytes, msg => { lock (_statusLock) _extractStatus = msg; });
            return (sourceBytes, prepared);
        });
    }

    private void PollExtraction()
    {
        if (_extractTask == null || _startupMenu == null) return;
        lock (_statusLock)
        {
            if (_extractStatus != null) _startupMenu.UpdateProgress(_extractStatus);
        }
        if (!_extractTask.IsCompleted) return;
        var task = _extractTask;
        _extractTask = null;
        _lastReportPath = _cache?.LastReportPath;
        _startupMenu.ReportAvailable = _lastReportPath != null;
        if (_lastReportPath != null) Console.WriteLine("Extraction report: " + _lastReportPath);
        if (task.IsFaulted)
        {
            string message = task.Exception?.GetBaseException().Message ?? "Extraction failed.";
            _startupMenu.FailExtraction(message);
            return;
        }
        var (bytes, prepared) = task.Result;
        // Show the report as soon as a fresh extraction finishes; failures offer it from the menu instead.
        if (_openReport) ReportLauncher.Open(_lastReportPath);
        _audioPath = Path.Combine(prepared.GenerationDirectory, "Audio", "native.msxaudio");
        _session = new RoomViewerSession(bytes, Path.Combine(prepared.GenerationDirectory, "Rooms"));
        _lab = _startLab;
        LoadSessionResources();
        _startupMenu.CompleteExtraction(_session.EditionName);
        if (_inStartup)
        {
            _inStartup = false;
            _systemMenu.Close();
            StartTitleSequence();
        }
    }

    /// <summary>After the logo and the title, the main menu chooses between playing, the editor and custom levels.</summary>
    private void ShowMainMenu()
    {
        _titlePhase = TitlePhase.None;
        _lab = false;
        _inStartup = true;
        _startupMenu!.CompleteExtraction(_session?.EditionName ?? "");
        Window.Title = "King's Valley I";
    }

    /// <summary>PLAY from the main menu: the start jingle and wipe, then the first pyramid.</summary>
    private void BeginStartingFromMenu()
    {
        if (_session == null) return;
        if (_session.HasTitleScreen)
        {
            _lab = false;
            _titlePhase = TitlePhase.Starting;
            _titleFrames = 0;
            _titleSelection = 0;
            _audio?.Play(20, resumeAfterMusic: true);
            Refresh();
            return;
        }
        _titlePhase = TitlePhase.None;
        _lab = true;
        _session.StartPlayerLab(0, enterThroughDoor: true);
        DispatchAudio();
        Refresh();
    }

    /// <summary>
    /// Plays one call of the cartridge's title demo. Any key, button or click returns to the title screen,
    /// like the original; when Vick dies the demo ends on the KONAMI logo, as native state 0 does.
    /// </summary>
    private void UpdateAttractDemo(KeyboardState keys, GamePadState pad, MouseState mouse)
    {
        bool anyKey = keys.GetPressedKeys().Any(k => !_previous.IsKeyDown(k));
        bool anyButton = pad.IsConnected && AllButtons.Any(b => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b));
        bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;
        if (anyKey || anyButton || clicked) { EndAttractDemo(toLogo: false); return; }
        _session!.StepPlayer(0);
        if (_session.DemoFinished) { EndAttractDemo(toLogo: true); return; }
        // The demo has no stage music: effects never hand back to it.
        foreach (int id in _session.DrainSounds()) _audio?.Play(id, resumeAfterMusic: false);
        _audio?.Update();
        Refresh();
    }

    private void EndAttractDemo(bool toLogo)
    {
        _attractDemo = false;
        _session!.EndPlayerLab();
        _lab = false;
        if (toLogo) { StartTitleSequence(); return; }
        _titlePhase = TitlePhase.TitleScreen;
        _titleFrames = 0;
        _titleSelection = 0;
        DispatchAudio();
        Refresh();
    }

    /// <summary>The menu after the intro: the native timer continues from the intro's last frame.</summary>
    private void EnterTitleScreen()
    {
        _titlePhase = TitlePhase.TitleScreen;
        _titleFrames = 0;
        _titleSelection = 0;
        _titleTimer = _session?.TitleIntro?.EndTimer ?? 0;
    }

    private void StartTitleSequence()
    {
        _attractPending = false;
        if (_session == null) return;
        if (_session.HasKonamiLogo || _session.HasTitleScreen || _session.TitleIntro != null)
        {
            _lab = false;
            _titlePhase = _session.HasKonamiLogo || _session.TitleIntro != null ? TitlePhase.KonamiLogo : TitlePhase.TitleScreen;
            _titleFrames = 0;
            _titleSelection = 0;
        }
        else if (_lab)
        {
            _titlePhase = TitlePhase.None;
            _session.StartPlayerLab(0, enterThroughDoor: true);
        }
        DispatchAudio();
        Refresh();
    }

    private void UpdateStartup(KeyboardState keys, GamePadState pad, MouseState mouse, NativeViewport viewport)
    {
        // A failing setup action (an unreadable folder or file, a broken earlier extraction) must not close the
        // game: log it and show it on the setup screen instead.
        try { UpdateStartupCore(keys, pad, mouse, viewport); }
        catch (Exception ex)
        {
            Console.WriteLine($"[Startup] action failed: {ex}");
            _browseTask = null;
            _startupMenu?.FailExtraction(ex.Message + " The details are in the log (" + LogFileName + ").");
        }
    }

    /// <summary>Name of the log file written by Program.cs, quoted in setup error messages.</summary>
    internal const string LogFileName = "kingsvalley1.log";

    /// <summary>Waits for the cartridge dialog, which runs beside the game, then extracts what was chosen.</summary>
    private void FinishBrowse()
    {
        if (_browseTask == null || !_browseTask.IsCompleted) return;
        var task = _browseTask;
        _browseTask = null;
        if (task.IsFaulted)
        {
            Exception error = task.Exception!.GetBaseException();
            Console.WriteLine($"[Startup] the cartridge dialog failed: {error}");
            _startupMenu?.FailExtraction(error.Message);
            return;
        }
        string? path = task.IsCompletedSuccessfully ? task.Result : null;
        if (string.IsNullOrWhiteSpace(path)) { Console.WriteLine("[Startup] cartridge selection cancelled"); return; }
        Console.WriteLine($"[Startup] cartridge chosen: {path}");
        try { StartExtraction(RomSelection.Read(path)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        { _startupMenu?.FailExtraction(ex.Message); }
    }

    private void UpdateStartupCore(KeyboardState keys, GamePadState pad, MouseState mouse, NativeViewport viewport)
    {
        if (_browseTask != null) { FinishBrowse(); return; }
        PollExtraction();
        var menu = _startupMenu!;
        bool Pressed(Keys k) => keys.IsKeyDown(k) && !_previous.IsKeyDown(k);
        bool PadPressed(Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
        bool pointerMoved = mouse.X != _prevMouse.X || mouse.Y != _prevMouse.Y;
        bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;

        if (menu.Phase != StartupPhase.Extracting)
        {
            if (Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp)) menu.Move(-1);
            if (Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown)) menu.Move(1);

            var bounds = MenuRenderer.StartupItemBounds(menu);
            if (viewport.Width > 0 && viewport.Height > 0)
            {
                int nx = (mouse.X - viewport.X) * 256 / viewport.Width;
                int ny = (mouse.Y - viewport.Y) * 192 / viewport.Height;
                for (int i = 0; i < bounds.Length; i++)
                {
                    if (bounds[i].Contains(nx, ny))
                    {
                        menu.Hover(i, pointerMoved);
                        if (clicked) { HandleStartupAction(menu.Activate()); return; }
                    }
                }
            }
            if (Pressed(Keys.Enter) || Pressed(Keys.Space) || PadPressed(Buttons.A) || PadPressed(Buttons.Start))
                HandleStartupAction(menu.Activate());
            else if (Pressed(Keys.Escape) || PadPressed(Buttons.B))
                HandleStartupAction(menu.Back());
        }
    }

    private void HandleStartupAction(MenuAction action)
    {
        if (action != MenuAction.None) Console.WriteLine($"[Startup] button: {action}");
        switch (action)
        {
            case MenuAction.Play when _session != null:
                _inStartup = false;
                _systemMenu.Close();
                BeginStartingFromMenu();
                break;
            case MenuAction.OpenLevelEditor when _session != null:
                _inStartup = false;
                _systemMenu.Close();
                OpenEditor();
                break;
            case MenuAction.PlayCustomLevels when _session != null:
                _inStartup = false;
                _systemMenu.Close();
                OpenEditor();
                _editorScreen!.OpenPlayBrowser();
                break;
            case MenuAction.ActivateEdition1 when _editions.Length >= 1:
                ActivateEdition(_editions[0]);
                break;
            case MenuAction.ActivateEdition2 when _editions.Length >= 2:
                ActivateEdition(_editions[1]);
                break;
            case MenuAction.SelectRom:
                // The dialog runs on its own thread while the game keeps drawing; FinishBrowse picks up the result.
                if (_browseTask != null) return;
                Console.WriteLine("[Startup] opening the cartridge dialog");
                _browseTask = CartridgePicker.SelectAsync();
                break;
            case MenuAction.RetryExtraction when _pendingBytes != null:
                StartExtraction(_pendingBytes);
                break;
            case MenuAction.OpenReport:
                ReportLauncher.Open(_lastReportPath);
                break;
            case MenuAction.Quit:
                Exit();
                break;
        }
    }

    private void ActivateEdition(EditionEntry entry)
    {
        if (_cache == null) return;
        if (entry.Availability == EditionAvailability.Ready)
        {
            byte[] bytes = EditionCatalog.LoadSourceBytes(_cache, entry);
            var prepared = _cache.Prepare(bytes);
            _audioPath = Path.Combine(prepared.GenerationDirectory, "Audio", "native.msxaudio");
            _session = new RoomViewerSession(bytes, Path.Combine(prepared.GenerationDirectory, "Rooms"));
            _lab = _startLab;
            _inStartup = false;
            _systemMenu.Close();
            LoadSessionResources();
            StartTitleSequence();
            return;
        }
        if (entry.Availability == EditionAvailability.FoundInFolder)
        {
            try { StartExtraction(EditionCatalog.LoadSourceBytes(_cache, entry)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { _startupMenu?.FailExtraction(ex.Message); }
            return;
        }
        HandleStartupAction(MenuAction.SelectRom);
    }

    private void UpdateSystemMenu(KeyboardState keys, GamePadState pad, MouseState mouse, NativeViewport viewport)
    {
        bool Pressed(Keys k) => keys.IsKeyDown(k) && !_previous.IsKeyDown(k);
        bool PadPressed(Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
        bool pointerMoved = mouse.X != _prevMouse.X || mouse.Y != _prevMouse.Y;
        bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;

        if (Pressed(Keys.Escape) || PadPressed(Buttons.Start) || PadPressed(Buttons.B)) { _systemMenu.Back(); return; }
        if (Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp)) _systemMenu.Move(-1, _preferences, _saveSlots, CanSaveState, SwitchEditionLabel);
        if (Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown)) _systemMenu.Move(1, _preferences, _saveSlots, CanSaveState, SwitchEditionLabel);
        if (Pressed(Keys.Left) || Pressed(Keys.A) || PadPressed(Buttons.DPadLeft)) ApplySystemAction(_systemMenu.AdjustHorizontal(-1, _preferences, SwitchEditionLabel), -1);
        if (Pressed(Keys.Right) || Pressed(Keys.D) || PadPressed(Buttons.DPadRight)) ApplySystemAction(_systemMenu.AdjustHorizontal(1, _preferences, SwitchEditionLabel), 1);

        var bounds = MenuRenderer.SystemItemBounds(_systemMenu, _preferences, _saveSlots, CanSaveState, SwitchEditionLabel);
        if (viewport.Width > 0 && viewport.Height > 0)
        {
            int nx = (mouse.X - viewport.X) * 256 / viewport.Width;
            int ny = (mouse.Y - viewport.Y) * 192 / viewport.Height;
            for (int i = 0; i < bounds.Length; i++)
            {
                if (bounds[i].Contains(nx, ny))
                {
                    _systemMenu.Hover(i, pointerMoved, _preferences, _saveSlots, CanSaveState, SwitchEditionLabel);
                    if (clicked) { ApplySystemAction(_systemMenu.Activate(_preferences, _saveSlots, CanSaveState, SwitchEditionLabel), 1); return; }
                }
            }
        }
        if (Pressed(Keys.Enter) || Pressed(Keys.Space) || PadPressed(Buttons.A))
            ApplySystemAction(_systemMenu.Activate(_preferences, _saveSlots, CanSaveState, SwitchEditionLabel), 1);
    }

    private void ApplySystemAction(MenuAction action, int delta)
    {
        switch (action)
        {
            case MenuAction.RestartGame when _session != null:
                _session.EndPlayerLab();
                _lab = true;
                StartTitleSequence();
                break;
            case MenuAction.SaveStateSlot when _session != null && CanSaveState:
                _saveStates.Save(_systemMenu.SelectedSaveSlot, _session.CaptureSaveState(), _pauseScreenshotBmp);
                RefreshSaveSlots();
                break;
            case MenuAction.LoadSaveStateSlot when _session != null:
                try { _session.RestoreSaveState(_saveStates.Load(_session.SourceSha1, _systemMenu.SelectedSaveSlot)); }
                catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException or IOException)
                {
                    Console.WriteLine($"[SaveState] slot {_systemMenu.SelectedSaveSlot} not loaded: {error.Message}");
                    break;
                }
                _titlePhase = TitlePhase.None;
                _lab = true;
                DispatchAudio();
                Refresh();
                break;
            case MenuAction.DeleteSaveStateSlot when _session != null:
                _saveStates.Delete(_session.SourceSha1, _systemMenu.SelectedSaveSlot);
                RefreshSaveSlots();
                break;
            case MenuAction.ToggleMusic:
                _preferences = _preferences with { MusicEnabled = !_preferences.MusicEnabled };
                _preferences.Save(_cacheRoot);
                _audio?.SetMusicEnabled(_preferences.MusicEnabled);
                if (_preferences.MusicEnabled && _lab && !_attractDemo && _session != null && !_session.DoorTransitionActive) _audio?.Play(11);
                break;
            case MenuAction.ToggleSoundEffects:
                _preferences = _preferences with { SoundEffectsEnabled = !_preferences.SoundEffectsEnabled };
                _preferences.Save(_cacheRoot);
                _audio?.SetSoundEffectsEnabled(_preferences.SoundEffectsEnabled);
                break;
            case MenuAction.CycleAudioProfile:
                _preferences = _preferences.CycleAudioProfile(delta);
                _preferences.Save(_cacheRoot);
                if (_audioPath != null && _session != null)
                {
                    _editorScreen?.Dispose();
            _audio?.Dispose();
                    _audio = new GameAudio(_audioPath, _session.SourceSha1, _preferences.NormalizedAudioProfile, _preferences.MusicEnabled, _preferences.SoundEffectsEnabled);
                    if (_preferences.MusicEnabled && _lab && !_attractDemo && !_session.DoorTransitionActive) _audio.Play(11);
                }
                break;
            case MenuAction.ToggleFullscreen:
                _preferences = _preferences with { Fullscreen = !_preferences.Fullscreen };
                _preferences.Save(_cacheRoot);
                _graphics.IsFullScreen = _preferences.Fullscreen;
                _graphics.ApplyChanges();
                break;
            case MenuAction.SwitchEdition when OtherEdition is { IsAvailable: true } other:
                _audio?.Play(0);
                if (other.Availability == EditionAvailability.Ready)
                    ActivateEdition(other);
                else
                {
                    _inStartup = true;
                    ActivateEdition(other);
                }
                break;
            case MenuAction.OpenLevelEditor when _session != null:
                _audio?.Play(0);
                _inStartup = false;
                OpenEditor();
                break;
            case MenuAction.OpenRomSetup:
                _audio?.Play(0);
                RefreshEditions();
                _inStartup = true;
                if (_startupMenu != null) _startupMenu.ResetToNeedsRom();
                Window.Title = "King's Valley I - ROM Setup";
                break;
            case MenuAction.Quit:
                Exit();
                break;
        }
    }

    protected override void Update(GameTime gameTime)
    {
        // A recording counts only the ticks the game runs: an unfocused window pauses the game, and its replay.
        if (DemoInput.Active || IsActive || _evidence != null || _editorSmoke != null) DemoInput.Tick();
        if (DemoInput.Finished) { Exit(); return; }
        DemoInput.Resolver = ResolveDemoTarget;
        var keys = DemoInput.Keyboard();
        var pad = DemoInput.Pad();
        var mouse = DemoInput.Mouse();
        var viewport = NativeViewport.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        bool Pressed(Keys key) => keys.IsKeyDown(key) && !_previous.IsKeyDown(key);
        bool dirty = false;
        if (_editorSmoke != null) StepEditorSmoke();
        if (!IsActive && _evidence == null && _editorSmoke == null && !FrameCapture.Deterministic) { _audio?.Update(); _previous = keys; _prevPad = pad; _prevMouse = mouse; base.Update(gameTime); return; }
        if (_editorScreen != null && !Playing && !_inStartup)
        {
            _editorScreen.Update(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            _audio?.Update();
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }
        if (Playing && (Pressed(Keys.Escape) || Pressed(Keys.F5) || (pad.IsButtonDown(Buttons.Back) && !_prevPad.IsButtonDown(Buttons.Back))))
        {
            EndTest(_customPlaying ? $"Left {_customTitle}." : "Back from test-play.");
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }

        if (_inStartup)
        {
            UpdateStartup(keys, pad, mouse, viewport);
            _audio?.Update();
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }

        if (_attractDemo && _session != null)
        {
            UpdateAttractDemo(keys, pad, mouse);
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }

        if (_systemMenu.IsOpen)
        {
            UpdateSystemMenu(keys, pad, mouse, viewport);
            _audio?.Update();
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }

        if (Pressed(Keys.Escape) || (pad.IsButtonDown(Buttons.Start) && !_prevPad.IsButtonDown(Buttons.Start)))
        {
            if (_guide >= 0) { _guide = -1; dirty = true; }
            else if (_evidence == null) { _pauseScreenshotBmp = CanSaveState ? CapturePauseScreenshot() : null; RefreshEditions(); RefreshSaveSlots(); _systemMenu.Open(); _previous = keys; _prevPad = pad; _prevMouse = mouse; base.Update(gameTime); return; }
            else Exit();
        }
        if (_titlePhase != TitlePhase.None && _session != null)
        {
            bool PadPressed(Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
            bool pointerMoved = mouse.X != _prevMouse.X || mouse.Y != _prevMouse.Y;
            bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;
            bool advance = Pressed(Keys.Space) || Pressed(Keys.Enter)
                || PadPressed(Buttons.A) || clicked;
            if (_titlePhase == TitlePhase.KonamiLogo && _session.TitleIntro is { } intro)
            {
                // The cartridge's own boot presentation, one native frame per update; a key skips to the title.
                _titleFrames++;
                dirty = true;
                if (advance || _titleFrames >= intro.Frames.Count) EnterTitleScreen();
            }
            else if (_titlePhase == TitlePhase.KonamiLogo)
            {
                _titleFrames++;
                if (advance || _titleFrames >= 120)
                {
                    if (_session.HasTitleScreen) { _titlePhase = TitlePhase.TitleScreen; _titleFrames = 0; _titleSelection = 0; }
                    else { _titlePhase = TitlePhase.Starting; _titleFrames = 0; _audio?.Play(20, resumeAfterMusic: true); }
                    dirty = true;
                }
            }
            else if (_titlePhase == TitlePhase.TitleScreen)
            {
                if (_session.IsExpanded)
                {
                    if (Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp) ||
                        Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown))
                    {
                        _titleSelection = 1 - _titleSelection;
                    }
                    if (pointerMoved && viewport.Width > 0 && viewport.Height > 0)
                    {
                        int nx = (mouse.X - viewport.X) * 256 / viewport.Width;
                        int ny = (mouse.Y - viewport.Y) * 192 / viewport.Height;
                        if (nx is >= 88 and <= 168 && ny is >= 132 and <= 145) { _titleSelection = 0; }
                        else if (nx is >= 88 and <= 168 && ny is >= 148 and <= 161) { _titleSelection = 1; }
                    }
                }
                _titleFrames++;
                _titleTimer = (_titleTimer + 1) & 255;
                if (!advance && _session.AttractDemo != null && _titleFrames >= AttractDemoDelay)
                {
                    // Like SetDemo, an idle title starts the recorded demo; the wipe reuses the start transition.
                    // The disk has no recorded title stream, so its demo (pyramid 41) follows the remake's wipe.
                    // Native SetDemo skips PLAY START: the cartridge stream starts at its wipe.
                    _attractPending = true;
                    _titlePhase = TitlePhase.Starting;
                    _titleFrames = _session.TitleDemo?.Marker ?? 0;
                    dirty = true;
                }
                else if (advance && _startupMenu != null)
                {
                    // The expanded disk's second title option is its editor: open ours.
                    if (_session.IsExpanded && _titleSelection == 1) OpenEditor();
                    else ShowMainMenu();
                    dirty = true;
                }
                else if (advance && !(_session.IsExpanded && _titleSelection == 1))
                {
                    _titlePhase = TitlePhase.Starting;
                    _titleFrames = 0;
                    _audio?.Play(20, resumeAfterMusic: true);
                }
            }
            else if (_titlePhase == TitlePhase.Starting && _session.TitleStart is { } startStream)
            {
                // PLAY START and the wipe as the cartridge draws them; the demo plays its own wipe of the title.
                _titleFrames++;
                dirty = true;
                int end = (_attractPending ? _session.TitleDemo ?? startStream : startStream).Frames.Count;
                if (_titleFrames >= end)
                {
                    _titlePhase = TitlePhase.None;
                    _lab = true;
                    if (_attractPending)
                    {
                        // Native SetDemo takes one call (timer + 1); the wipe keeps the timer.
                        _attractPending = false;
                        _attractDemo = true;
                        _session.StartAttractDemo(_session.AttractDemo!, entryTimer: (_titleTimer + 1) & 255);
                    }
                    else
                    {
                        int entryTimer = (_titleTimer + startStream.EndTimer - startStream.StartTimer) & 255;
                        _session.StartPlayerLab(0, enterThroughDoor: true, entryTimer: entryTimer);
                        foreach (int id in _session.DrainSounds())
                            if (id != 11 || _audio == null || !_audio.MusicPlaying) _audio?.Play(id, true);
                    }
                }
            }
            else if (_titlePhase == TitlePhase.Starting)
            {
                _titleFrames++;
                if (_titleFrames >= 128 && _attractPending)
                {
                    _attractPending = false;
                    _attractDemo = true;
                    _titlePhase = TitlePhase.None;
                    _lab = true;
                    _session.StartAttractDemo(_session.AttractDemo!);
                    dirty = true;
                }
                else if (_titleFrames >= 128)
                {
                    _titlePhase = TitlePhase.None;
                    _lab = true;
                    _session.StartPlayerLab(0, enterThroughDoor: true);
                    foreach (int id in _session.DrainSounds())
                        if (id != 11 || _audio == null || !_audio.MusicPlaying) _audio?.Play(id, true);
                    dirty = true;
                }
            }
            _audio?.Update();
            if (dirty) Refresh();
            _previous = keys; _prevPad = pad; _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }
        if (Pressed(Keys.F1)) { _guide = _guide >= 1 ? -1 : _guide + 1; dirty = true; }
        if (_guide < 0 && Pressed(Keys.P))
        {
            _lab = !_lab;
            if (_lab) _session!.StartPlayerLab(); else _session!.EndPlayerLab();
            dirty = true;
        }
        if (_guide < 0 && _lab && _session != null)
        {
            if (Pressed(Keys.R)) { _session.StartPlayerLab(); dirty = true; }
            if (_session.IsExpanded && Pressed(Keys.PageDown)) { _session.StartPlayerLab((_session.Pyramid + 1) % _session.PyramidCount); dirty = true; }
            if (_session.IsExpanded && Pressed(Keys.PageUp)) { _session.StartPlayerLab((_session.Pyramid + _session.PyramidCount - 1) % _session.PyramidCount); dirty = true; }
            int input = (keys.IsKeyDown(Keys.Up) ? 1 : keys.IsKeyDown(Keys.Down) ? 2 : 0) | (keys.IsKeyDown(Keys.Left) ? 4 : keys.IsKeyDown(Keys.Right) ? 8 : 0) | (keys.IsKeyDown(Keys.Space) ? 16 : 0);
            if (input == 0 && pad.IsConnected) input = PadGameInput(pad);
            if (keys.IsKeyDown(Keys.F2)) input |= RoomViewerSession.SuicideKey;
            if (_motionSmoke) input = _itemSmoke != null
                ? (_itemSmoke is "dig" or "throw" && _frame == 100 ? 24 : _frame >= 60 && _session.Player!.X > _session.ItemSmokeTargetX ? 4 : 0)
                : _stairSmoke
                ? (_frame is >= 60 and < 190 ? _session.StairSmokeInput : 0)
                : (_frame is >= 60 and < 150 ? 8 : _frame is >= 150 and < 180 ? 16 : 0);
            if (_itemSmoke == "exit")
            {
                input = 0;
                if (_frame >= 60 && _session.Pyramid == 0 && !_session.DoorTransitionActive)
                {
                    if (_session.GemsCollected < _session.TotalGems) _session.PrepareNextExitGem();
                    else if (_session.Exits.Any(d => d.Status == 0x20) && _session.PrepareExitLever()) input = 16;
                    else if (_session.Exits.Any(d => (d.Status >> 4) == 4)) _session.PrepareExitContact();
                }
            }
            if (_itemSmoke == "trap") input = 0;
            if (_itemSmoke == "combat" && _frame >= 200)
            {
                input = 0;
                if (!_combatShot && _session.PrepareCombatShot()) { _combatShot = true; input = 24; }
            }
            if (_itemSmoke == "death" && _frame >= 180)
            {
                input = 0;
                if (!_deathRestarted)
                {
                    if (_session.LifeState == PlayerLifeState.GameOver)
                    {
                        if (_gameOverAt < 0) _gameOverAt = _frame;
                        if (_frame >= _gameOverAt + 30) { _session.StartPlayerLab(); _deathRestarted = true; _newRunAt = _frame; dirty = true; }
                    }
                    else _session.PrepareFatalContact();
                }
            }
            // The original takes several frames per scroll call: hold the view, as it does.
            if (_stepHold > 0) _stepHold--;
            else
            {
                if (_session.StepPlayer(input)) dirty = true;
                _stepHold = _session.LastStepFrames - 1;
            }
            DemoTrace.Write(_session, input);
            if (_testPlaying && (_session.Pyramid != _testPyramid || _session.MapSequence != null || _session.GameComplete))
            { EndTest("Level cleared! Back in the editor."); _previous = keys; base.Update(gameTime); return; }
            if (_customPlaying && _session.GameComplete)
            { EndTest($"{_customTitle} complete! Score {_session.Score}."); _previous = keys; base.Update(gameTime); return; }
            if (_customPlaying && _session.LifeState == PlayerLifeState.GameOver)
            { EndTest($"Game over in {_customTitle}. Score {_session.Score}."); _previous = keys; base.Update(gameTime); return; }
            if (_testPlaying && _session.LifeState == PlayerLifeState.GameOver)
            { EndTest("Game over in test-play. Back in the editor."); _previous = keys; base.Update(gameTime); return; }
            if (_session.GameOverFinished && !_customPlaying && !_testPlaying && _itemSmoke == null)
            {
                // Native tickGameOver: a key held at the end of the wait returns to the menu, otherwise to the KONAMI logo.
                bool held = keys.GetPressedKeys().Length > 0 || (pad.IsConnected && AllButtons.Any(pad.IsButtonDown));
                _session.EndPlayerLab();
                _lab = false;
                if (held && _session.HasTitleScreen) EnterTitleScreen(); else StartTitleSequence();
                DispatchAudio();
                Refresh();
                _previous = keys; _prevPad = pad; _prevMouse = mouse; base.Update(gameTime); return;
            }
            if (_motionSmoke && _session.Player is { } player)
                _motionStates.Add(new { Step = _motionStates.Count, RenderFrame = _frame, Input = input, player.X, player.Y, player.Fraction, player.Status, player.Frame, player.StairDirection, _session.Held, _session.Score, _session.GemsCollected, DigRemaining = player.Digging?.Remaining, DigWait = player.Digging?.Wait, WorldTick = _session.WorldTick, MapPhase = _session.MapSequence?.Phase, MapCalls = _session.MapSequence?.Calls, MapOutline = _session.MapOutline, MapArrow = _session.MapArrow, Pyramid = _session.Pyramid + 1, Room = _session.Room, _session.DoorTransitionActive, Exits = _session.Exits.Select(d => new { d.Status, d.Frame, d.Door.Slot }).ToArray(), _session.LifeState, _session.Reserves, _session.WipeColumns, Mummies = _session.Mummies.Select(m => new { m.Status, m.X, m.Y, m.Frame, m.Timer, m.Visible, m.Type }).ToArray(), Knives = _session.Knives.Select(k => new { k.Status, k.X, k.Y, k.Facing, k.SpriteVisible }).ToArray() });
        }
        if (_guide < 0 && !_lab && _session != null)
        {
            if (Pressed(Keys.Left)) { _session.ChangeRoom(-1); dirty = true; }
            if (Pressed(Keys.Right)) { _session.ChangeRoom(1); dirty = true; }
            if (Pressed(Keys.PageUp)) { _session.ChangePyramid(-1); dirty = true; }
            if (Pressed(Keys.PageDown)) { _session.ChangePyramid(1); dirty = true; }
            if (Pressed(Keys.G)) { _session.HideNextItem(); dirty = true; }
            if (Pressed(Keys.R)) { _session.RestoreItems(); dirty = true; }
            if (Pressed(Keys.A)) _session.ShowActorEvidence = !_session.ShowActorEvidence;
        }
        if (_itemSmoke == "exit" && _session != null && _session.Pyramid > 0 && !_session.DoorTransitionActive && _exitFinishedAt < 0) _exitFinishedAt = _frame;
        if (_motionSmoke && (_itemSmoke == "exit" ? _exitFinishedAt >= 0 && _frame >= _exitFinishedAt + 15 : _itemSmoke == "death" ? _deathRestarted && _frame >= _newRunAt + 30 : _frame == (_itemSmoke == "trap" ? 1000 : _itemSmoke == "combat" ? 760 : 270)))
        {
            File.WriteAllText(Path.Combine(_evidence!, "runtime.json"), JsonSerializer.Serialize(new { Mode = "Managed player motion lab; incomplete gameplay", Captures = _captures, Trace = _motionStates }, new JsonSerializerOptions { WriteIndented = true }));
            Exit();
        }
        if (_evidence != null && !_motionSmoke && _session != null)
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
        DispatchAudio();
        if (dirty) Refresh();
        _previous = keys; _prevPad = pad; _prevMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        FrameCapture.BeginFrame(GraphicsDevice);
        DrawFrame(gameTime);
        DemoInput.DrawCursor(GraphicsDevice, _batch);
        GameAudio.RenderCaptureFrame(_audio);
        FrameCapture.Capture(GraphicsDevice, _batch);
    }

    /// <summary>A demo target in window pixels: the editor's named controls, or <c>game:x,y</c> in native pixels.</summary>
    private Point? ResolveDemoTarget(string target)
    {
        if (target.StartsWith("game:", StringComparison.Ordinal))
        {
            var parts = target[5..].Split(',');
            var viewport = NativeViewport.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            return new Point(viewport.X + int.Parse(parts[0]) * viewport.Width / 256, viewport.Y + int.Parse(parts[1]) * viewport.Height / 192);
        }
        return _editorScreen != null && !Playing && !_inStartup ? _editorScreen.ResolveDemoTarget(target) : null;
    }

    private void DrawFrame(GameTime gameTime)
    {
        int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        if (_sceneTarget == null || _sceneTarget.Width != width || _sceneTarget.Height != height)
        {
            _sceneTarget?.Dispose();
            _sceneTarget = new RenderTarget2D(GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        if (_editorScreen != null && !Playing && !_inStartup)
        {
            _editorScreen.Draw(_batch);
            CaptureEditorSmoke(editorView: true);
            _frame++;
            base.Draw(gameTime);
            return;
        }
        if (_inStartup && _startupMenu != null)
        {
            GraphicsDevice.SetRenderTarget(_uiTarget);
            GraphicsDevice.Clear(Color.Black);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            MenuRenderer.DrawStartup(_batch, _font, _startupMenu);
            _batch.End();
        }
        else if (_systemMenu.IsOpen && _session != null)
        {
            GraphicsDevice.SetRenderTarget(_uiTarget);
            GraphicsDevice.Clear(Color.Transparent);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            MenuRenderer.DrawSystemOverlay(_batch, _font, _systemMenu, _preferences, _session.EditionName, _saveSlots, CanSaveState, _saveThumbnails, SwitchEditionLabel);
            _batch.End();
        }
        else if (_titlePhase is TitlePhase.TitleScreen or TitlePhase.Starting && _session != null)
        {
            GraphicsDevice.SetRenderTarget(_uiTarget);
            GraphicsDevice.Clear(Color.Transparent);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            if (_session.IsExpanded && (_titlePhase == TitlePhase.TitleScreen || (_titleFrames < 96 && (_titleFrames / 4) % 2 == 0)))
            {
                int cursorY = _titleSelection == 0 ? 136 : 152;
                DrawPointingHand(_batch, _font.Pixel, 92, cursorY, Color.White);
            }
            if (_titlePhase == TitlePhase.Starting && _titleFrames >= 96 && _session.TitleStart == null)
            {
                int wipeCols = Math.Min(32, _titleFrames - 96);
                _batch.Draw(_font.Pixel, new Rectangle(0, 0, wipeCols * 8, 192), Color.Black);
            }
            _batch.End();
        }

        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(Color.Black);
        var viewport = NativeViewport.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var target = new Rectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        if (_inStartup)
        {
            _batch.Draw(_uiTarget, target, Color.White);
        }
        else if (_session != null)
        {
            DrawSessionScene(viewport);
            if (_systemMenu.IsOpen || _titlePhase is TitlePhase.TitleScreen or TitlePhase.Starting) _batch.Draw(_uiTarget, target, Color.White);
        }
        _batch.End();
        FrameCapture.BindScreen(GraphicsDevice);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _batch.Draw(_sceneTarget, new Rectangle(0, 0, width, height), Color.White);
        _batch.End();
        _frame++;
        if (_session != null)
        {
            string exitCapture = $"{_session.MapSequence?.Phase}/{_session.MapSequence?.ActorsVisible}/{_session.MapSequence?.DisplayDestination}/{_session.Pyramid}/{_session.DoorTransitionActive}/{_session.PlayerVisible}/{_session.FrontDoorPosition != null}/{string.Join(",", _session.Exits.Select(d => d.Status))}";
            if (_evidence != null && (_itemSmoke == "exit" ? exitCapture != _lastExitCapture : _itemSmoke == "death" ? (_frame is 30 or 90 || _session.LifeState != _lastLifeCapture || (_session.WipeColumns is 8 or 16 or 24 or 32 && _session.WipeColumns != _lastWipeCapture)) : _itemSmoke == "trap" ? _frame is 30 or 120 or 240 or 360 or 440 or 460 or 500 or 580 or 700 or 900 : _itemSmoke == "combat" ? _frame is 30 or 90 or 180 or 205 or 210 or 220 or 240 or 260 or 400 or 550 or 700 : _itemSmoke == "throw" ? _frame is 30 or 90 or 105 or 110 or 120 or 130 or 140 or 160 or 180 or 200 or 240 : _motionSmoke ? _frame is 30 or 90 or 165 or 240 : _frame is 30 or 90 or 150 or 210 or 270 or 330))
            {
                string name = $"frame-{_frame:000}.bmp";
                WriteGpuFrame(Path.Combine(_evidence, name));
                _lastExitCapture = exitCapture;
                _lastLifeCapture = _session.LifeState; _lastWipeCapture = _session.WipeColumns;
                _captures.Add(new { RoomActorsVisible = _session.RoomActorsVisible, PlayerVisible = _session.PlayerVisible, MapPhase = _session.MapSequence?.Phase, MapOutline = _session.MapOutline, MapArrow = _session.MapArrow, _session.LifeState, _session.Reserves, _session.WipeColumns, TrapWalls = _session.TrapWalls.Select(w => new { w.State, w.Y }).ToArray(), File = name, Frame = _frame, Pyramid = _session.Pyramid + 1, _session.Room, _session.HiddenCount, _session.ShowActorEvidence, GuidePage = _guide, PlayerX = _session.Player?.X, PlayerY = _session.Player?.Y, _session.Score, _session.Held, _session.GemsCollected, viewport.Scale });
            }
        }
        CaptureEditorSmoke(editorView: false);
        base.Draw(gameTime);
    }

    private void OpenEditor()
    {
        var session = _session!;
        session.EndPlayerLab();
        _lab = false;
        _titlePhase = TitlePhase.None;
        _guide = -1;
        DispatchAudio();
        if (_editorScreen == null)
        {
            _editorScreen = new LevelEditorScreen(GraphicsDevice, _font, session, EditorDataRoot, type =>
                _mummyPoses.TryGetValue(session.MummyEditorPose(type), out var texture) ? texture : null);
            _editorScreen.TestRequested += StartTest;
            _editorScreen.TestFromRequested += (level, room, x, y) => StartTest(level, (room, x, y));
            _editorScreen.PlayRequested += StartCustomPlay;
            _editorScreen.ExitRequested += CloseEditor;
            // Start on the level list, so opening an existing level is the first thing on screen.
            if (_editorSmoke == null && !_editorScreen.RestoredRecovery) _editorScreen.OpenEditBrowser();
        }
        _editorScreen.ResyncInput();
        Window.Title = $"King's Valley I - LEVEL EDITOR | {session.EditionName}";
    }

    private void CloseEditor()
    {
        _editorScreen?.Dispose();
        _editorScreen = null;
        if (_startupMenu == null) { Exit(); return; }
        _inStartup = true;
        Window.Title = "King's Valley I";
    }

    private void StartTest(CustomLevel level) => StartTest(level, null);

    /// <summary>Test-plays the level from its entry door, or with the player standing at <paramref name="startAt"/>.</summary>
    private void StartTest(CustomLevel level, (int Room, int X, int Y)? startAt)
    {
        var session = _session!;
        try
        {
            session.UseCustomStage(level.TemplatePyramid, LevelConverter.ToNative(level));
            _testPyramid = level.TemplatePyramid;
            session.StartPlayerLab(_testPyramid, enterThroughDoor: true, startAt: startAt);
            _lab = true;
            _testPlaying = true;
            DispatchAudio();
            Refresh();
            Window.Title = "King's Valley I - TEST-PLAY | ESC or F5: back to the editor";
        }
        catch (InvalidDataException error)
        {
            session.EndPlayerLab();
            session.RestoreOriginalStages();
            _editorScreen?.ShowMessage("Cannot test: " + error.Message);
        }
    }

    /// <summary>Plays a saved custom level as a game of its own: leaving it through a door ends the game.</summary>
    private void StartCustomPlay(CustomLevel level)
    {
        var session = _session!;
        string title = level.Name;
        try
        {
            session.UseCustomLevel(LevelConverter.ToNative(level), level.TemplatePyramid);
            session.StartPlayerLab(0, enterThroughDoor: true);
            _lab = true;
            _customPlaying = true;
            _customTitle = title;
            DispatchAudio();
            Refresh();
            Window.Title = $"King's Valley I - {title} | ESC: back to the levels";
        }
        catch (InvalidDataException error)
        {
            session.EndPlayerLab();
            session.RestoreOriginalStages();
            _editorScreen?.ShowMessage("Cannot play: " + error.Message);
        }
    }

    private void EndTest(string message)
    {
        var session = _session!;
        session.EndPlayerLab();
        session.RestoreOriginalStages();
        DispatchAudio();
        _lab = false;
        _testPlaying = false;
        _customPlaying = false;
        _editorScreen?.ShowMessage(message);
        _editorScreen?.ResyncInput();
        Window.Title = $"King's Valley I - LEVEL EDITOR | {session.EditionName}";
    }

    private static void DrawPointingHand(SpriteBatch batch, Texture2D pixel, int x, int y, Color color)
    {
        string[] rows =
        [
            "....XXX.....",
            "..XXXXXXX...",
            ".XXXXXXXXXXX",
            ".XXXXXXXXX..",
            "..XXXXXX....",
            "...XXXX....."
        ];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                if (rows[r][c] == 'X')
                    batch.Draw(pixel, new Rectangle(x + c, y + r + 1, 1, 1), color);
    }

    private void DrawSessionScene(NativeViewport viewport)
    {
        if (_session == null || _background == null) return;
        var target = new Rectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        if (_titlePhase == TitlePhase.KonamiLogo && _session.TitleIntro == null)
        {
            int step = Math.Min(14, _titleFrames / 4);
            int offsetY = (14 - step) * 8 * viewport.Scale;
            var msxBlue = Tms9918.Palette[4];
            _batch.Draw(_font.Pixel, target, new Color(msxBlue.R, msxBlue.G, msxBlue.B));
            _batch.Draw(_background, new Rectangle(target.X, target.Y + offsetY, target.Width, target.Height), Color.White);
            return;
        }
        _batch.Draw(_background, target, Color.White);
        if (_titlePhase != TitlePhase.None) return;
        if (_guide < 0 && !_lab && _session.ShowActorEvidence && _session.CanShowActors) _batch.Draw(_actors, target, Color.White);
        if (_guide < 0 && _lab && _session.ShowMummies)
            foreach (var mummy in _session.Mummies.Reverse().Where(m => m.Visible && m.X / 256 == _session.Room))
                _batch.Draw(_mummyPoses[(mummy.Pattern, mummy.Color)], new Rectangle(viewport.X + (mummy.X & 255) * viewport.Scale, viewport.Y + mummy.SpriteY * viewport.Scale, 16 * viewport.Scale, 16 * viewport.Scale), Color.White);
        if (_guide < 0 && _lab && _session.PlayerVisible && _session.Player is { } player)
        {
            int facing = (player.Facing & 1) != 0 ? 1 : 2;
            int y = player.Y + (player.Frame & 1) - 1;
            var position = new Rectangle(viewport.X + (player.X & 255) * viewport.Scale, viewport.Y + y * viewport.Scale, 16 * viewport.Scale, 16 * viewport.Scale);
            _batch.Draw(_poses[(_session.Held, player.Frame, facing)], position, Color.White);
        }
        if (_guide < 0 && _lab && _session.RoomActorsVisible)
            foreach (var knife in _session.Knives.Reverse().Where(k => k.SpriteVisible && k.SpriteX / 256 == _session.Room))
                _batch.Draw(_knifePoses[knife.SpritePattern], new Rectangle(viewport.X + (knife.SpriteX & 255) * viewport.Scale, viewport.Y + knife.SpriteY * viewport.Scale, 16 * viewport.Scale, 16 * viewport.Scale), Color.White);
        if (_guide < 0 && _lab && !_session.Scrolling && _session.FrontDoorPosition is { } door && door.Room == _session.Room)
            _batch.Draw(_doorFront, new Rectangle(viewport.X + (door.X + 16) * viewport.Scale, viewport.Y + (door.Y - 16) * viewport.Scale, 16 * viewport.Scale, 32 * viewport.Scale), Color.White);
        if (_guide < 0 && _lab && _session.MapSequence?.MapVisible == true)
        {
            void DrawMarker(MapMarker? marker)
            {
                if (marker is not { } m || m.Y + 1 >= 192) return;
                _batch.Draw(_mapPoses[(m.Pattern, m.Color)], new Rectangle(viewport.X + m.X * viewport.Scale, viewport.Y + (m.Y + 1) * viewport.Scale, 16 * viewport.Scale, 16 * viewport.Scale), Color.White);
            }
            DrawMarker(_session.MapPageMarker); DrawMarker(_session.MapArrow); DrawMarker(_session.MapOutline);
        }
    }

    private void WriteGpuFrame(string path)
    {
        int width = _sceneTarget!.Width, height = _sceneTarget.Height;
        var pixels = new Color[width * height]; _sceneTarget.GetData(pixels);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4D42); writer.Write(54 + width * height * 4); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(width); writer.Write(-height); writer.Write((ushort)1); writer.Write((ushort)32);
        writer.Write(0); writer.Write(width * height * 4); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        foreach (var pixel in pixels) { writer.Write(pixel.B); writer.Write(pixel.G); writer.Write(pixel.R); writer.Write(pixel.A); }
    }

    private void SetWindowIconFromPlayerSprite(RoomViewerSession session)
    {
        try
        {
            byte[] indices = session.PlayerPoseIndices(0, 1, HeldTool.None);
            const int scale = 2, size = 16 * scale;
            byte[] rgba = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    byte idx = indices[(y / scale) * 16 + (x / scale)];
                    int o = (y * size + x) * 4;
                    if (idx == 0) continue;
                    var c = Tms9918.Palette[idx];
                    rgba[o] = c.R; rgba[o + 1] = c.G; rgba[o + 2] = c.B; rgba[o + 3] = 255;
                }
            var handle = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try
            {
                nint surface = SDL_CreateRGBSurfaceFrom(handle.AddrOfPinnedObject(), size, size, 32, size * 4, 0x000000FFu, 0x0000FF00u, 0x00FF0000u, 0xFF000000u);
                if (surface != 0)
                {
                    SDL_SetWindowIcon(Window.Handle, surface);
                    SDL_FreeSurface(surface);
                }
            }
            finally { handle.Free(); }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }

    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint SDL_CreateRGBSurfaceFrom(nint pixels, int width, int height, int depth, int pitch, uint rmask, uint gmask, uint bmask, uint amask);

    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_SetWindowIcon(nint window, nint surface);

    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_FreeSurface(nint surface);

    /// <summary>Unsaved editor work survives closing the window: it is reopened the next time the editor starts.</summary>
    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        _editorScreen?.FlushRecovery();
        DemoInput.SaveRecording();
        GameAudio.SaveCaptureMix();
        base.OnExiting(sender, args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _audio?.Dispose();
            DisposeSessionTextures();
            _sceneTarget?.Dispose();
            _uiTarget?.Dispose();
            _shotTarget?.Dispose();
            FrameCapture.Release();
            for (int i = 0; i < _saveThumbnails.Length; i++) { _saveThumbnails[i]?.Dispose(); _saveThumbnails[i] = null; }
            if (_evidence == null) _session?.EndPlayerLab();
        }
        base.Dispose(disposing);
    }
}
