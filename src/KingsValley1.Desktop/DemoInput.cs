using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// Scripted input for trailers and documentation: <c>KV1_DEMO=&lt;script.json&gt;</c> replaces the keyboard, mouse
/// and gamepad with a timeline, so a run can be captured frame by frame and repeated exactly. While a script runs
/// the game advances one tick per drawn frame, keeps running without focus, and draws a cursor into the frame.
/// </summary>
/// <remarks>
/// Steps, run in order (one JSON object each):
/// <c>{"mark":"name"}</c> records the current frame in <c>KV1_DEMO_MARKERS</c>;
/// <c>{"wait":frames}</c>;
/// <c>{"hold":["Right","Space"],"frames":n}</c> holds keys (gameplay);
/// <c>{"key":"F7"}</c> or <c>{"keys":["LeftControl","Z"]}</c> presses and releases;
/// <c>{"move":"target","frames":n}</c> glides the cursor;
/// <c>{"click":"target"}</c> moves there (optional <c>frames</c>) and clicks, <c>"optional":true</c> skips a target that is not shown;
/// <c>{"drag":"from","to":"target","frames":n}</c> holds the left button along the way, <c>"rdrag"</c> the right one;
/// <c>{"wheel":-120}</c>; <c>{"hideCursor":true}</c> / <c>{"showCursor":true}</c>; <c>{"end":true}</c> closes the game.
/// Targets: <c>px:x,y</c> window pixels, <c>game:x,y</c> native 256x192 pixels, and the editor's
/// <c>button:LABEL</c>, <c>tile:HEX</c>, <c>row:N</c> and <c>cell:x,y</c> (resolved by <see cref="Resolver"/>).
/// <c>KV1_RECORD_INPUT=&lt;file.json&gt;</c> records the real keyboard as <c>hold</c>/<c>wait</c> steps, so a played run can be replayed.
/// </remarks>
internal static class DemoInput
{
    private sealed record Step(JsonElement Json)
    {
        public string? Text(string name) => Json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        public int Int(string name, int fallback) => Json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fallback;
        public bool Has(string name) => Json.TryGetProperty(name, out _);
    }

    private const int ClickPhases = 5, MaxInstantSteps = 64, TargetWaitFrames = 180;
    private static readonly string? ScriptPath = Environment.GetEnvironmentVariable("KV1_DEMO");
    private static readonly string? MarkersPath = Environment.GetEnvironmentVariable("KV1_DEMO_MARKERS");
    private static readonly string? RecordPath = Environment.GetEnvironmentVariable("KV1_RECORD_INPUT");
    private static List<Step>? _steps;
    private static int _index, _stepFrame, _phase, _frame;
    private static Vector2 _cursor = new(640, 360), _from;
    private static Vector2? _to;
    private static bool _left, _right, _cursorVisible = true, _optional, _skipped, _announced;
    private static int _wheel;
    private static Keys[] _keys = [];
    private static readonly List<object> Markers = [];
    private static readonly List<(string Keys, int Frames)> Recorded = [];
    private static Texture2D? _cursorTexture;

    /// <summary>Game ticks so far (recorded or scripted), the time base of a trace.</summary>
    public static int Ticks => _frame;

    /// <summary>True when a demo script is configured.</summary>
    public static bool Active => !string.IsNullOrWhiteSpace(ScriptPath);

    /// <summary>True when the real keyboard is being recorded.</summary>
    public static bool Recording => !string.IsNullOrWhiteSpace(RecordPath);

    /// <summary>True once the last step has run and the game should close.</summary>
    public static bool Finished { get; private set; }

    /// <summary>Resolves a named target to window pixels; set by the game for the screen that is showing.</summary>
    public static Func<string, Point?>? Resolver { get; set; }

    public static KeyboardState Keyboard() => Active ? new KeyboardState(_keys) : Microsoft.Xna.Framework.Input.Keyboard.GetState();

    public static MouseState Mouse() => Active
        ? new MouseState((int)MathF.Round(_cursor.X), (int)MathF.Round(_cursor.Y), _wheel,
            _left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            _right ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released)
        : Microsoft.Xna.Framework.Input.Mouse.GetState();

    /// <summary>A script plays without a gamepad, so a connected one cannot disturb the run.</summary>
    public static GamePadState Pad() => Active ? default : GamePad.GetState(PlayerIndex.One);

    /// <summary>Advances the script, or the recording, by one frame; called once at the start of each game update.</summary>
    public static void Tick()
    {
        _frame++;
        if (Recording && !Active) Record(Microsoft.Xna.Framework.Input.Keyboard.GetState());
        if (!Active || Finished) return;
        _steps ??= Load(ScriptPath!);
        _keys = [];
        for (int guard = 0; guard < MaxInstantSteps && _index < _steps.Count; guard++)
        {
            if (!_announced)
            {
                _announced = true;
                Console.WriteLine($"[Demo] frame {_frame} step {_index}: {_steps[_index].Json.GetRawText()}");
            }
            var step = _steps[_index];
            if (!Run(step)) return;
            _announced = false;
            _index++; _stepFrame = 0; _to = null; _phase = 0; _optional = _skipped = false;
            // A step that used this frame ends it, so "wait": N and "hold" for N frames last exactly N frames.
            if (!IsInstant(step)) break;
        }
        if (_index >= _steps.Count) Finish();
    }

    private static bool IsInstant(Step step) =>
        step.Text("mark") != null || step.Has("hideCursor") || step.Has("showCursor") || step.Has("end");

    private static List<Step> Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var steps = new List<Step>();
        foreach (var element in document.RootElement.EnumerateArray()) steps.Add(new Step(element.Clone()));
        Console.WriteLine($"[Demo] {steps.Count} steps from {path}");
        return steps;
    }

    /// <summary>Runs one frame of a step; true when the step is complete.</summary>
    private static bool Run(Step step)
    {
        if (step.Text("mark") is { } mark)
        {
            Markers.Add(new { mark, frame = FrameCapture.Frame });
            if (MarkersPath != null) File.WriteAllText(MarkersPath, JsonSerializer.Serialize(Markers, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        if (step.Has("wait")) return ++_stepFrame >= step.Int("wait", 1);
        if (step.Has("hideCursor")) { _cursorVisible = false; return true; }
        if (step.Has("showCursor")) { _cursorVisible = true; return true; }
        if (step.Has("end")) { Finish(); return true; }
        if (step.Json.TryGetProperty("hold", out var hold))
        {
            _keys = KeyNames(hold);
            return ++_stepFrame >= step.Int("frames", 1);
        }
        if (step.Text("key") is { } key) return Press([ParseKey(key)]);
        if (step.Json.TryGetProperty("keys", out var keys)) return Press(KeyNames(keys));
        if (step.Has("wheel")) { if (_stepFrame++ == 0) _wheel += step.Int("wheel", -120); return _stepFrame > 1; }
        if (step.Text("move") is { } move) return Glide(move, step.Int("frames", 30));
        if (step.Text("click") is { } click)
        {
            _optional = step.Has("optional");
            if (_phase == 0)
            {
                if (!Glide(click, step.Int("frames", 24))) return false;
                if (_skipped) return true;
                _phase = 1; return false;
            }
            _left = _phase is 1 or 2;
            if (++_phase < ClickPhases) return false;
            _phase = 0; return true;
        }
        if (step.Text("drag") is { } dragFrom) return Drag(dragFrom, step.Text("to") ?? dragFrom, step.Int("frames", 45), right: false);
        if (step.Text("rdrag") is { } rdragFrom) return Drag(rdragFrom, step.Text("to") ?? rdragFrom, step.Int("frames", 45), right: true);
        throw new InvalidDataException($"Unknown demo step: {step.Json}");
    }

    /// <summary>Holds the keys for two frames and releases them for one, so edge-triggered shortcuts see one press.</summary>
    private static bool Press(Keys[] keys)
    {
        _stepFrame++;
        if (_stepFrame <= 2) _keys = keys;
        return _stepFrame >= 3;
    }

    private static Keys[] KeyNames(JsonElement array) => array.EnumerateArray().Select(k => ParseKey(k.GetString() ?? "")).ToArray();

    private static Keys ParseKey(string name) => Enum.TryParse<Keys>(name, ignoreCase: true, out var key)
        ? key : throw new InvalidDataException($"Unknown key in demo script: {name}");

    /// <summary>Moves the cursor towards a target with ease-in-out; waits a few seconds for a target that is not shown yet.</summary>
    private static bool Glide(string target, int frames)
    {
        if (_to == null)
        {
            var point = Resolve(target);
            if (point == null)
            {
                if (++_stepFrame < TargetWaitFrames) return false;
                if (_optional) { _skipped = true; Console.WriteLine($"[Demo] optional target not shown, skipped: {target}"); return true; }
                throw new InvalidDataException($"Demo target not found: {target}");
            }
            _from = _cursor; _to = point.Value.ToVector2(); _stepFrame = 0;
        }
        _stepFrame++;
        float t = frames <= 0 ? 1 : Math.Min(1f, _stepFrame / (float)frames);
        float eased = t * t * (3 - 2 * t);
        _cursor = Vector2.Lerp(_from, _to.Value, eased);
        return t >= 1;
    }

    private static bool Drag(string from, string to, int frames, bool right)
    {
        if (_phase == 0) { if (!Glide(from, 18)) return false; _phase = 1; _to = null; _stepFrame = 0; return false; }
        if (_phase == 1) { SetButton(right, true); _phase = 2; return false; }
        if (_phase == 2) { if (!Glide(to, frames)) return false; _phase = 3; return false; }
        SetButton(right, false);
        return true;
    }

    private static void SetButton(bool right, bool down) { if (right) _right = down; else _left = down; }

    private static Point? Resolve(string target)
    {
        if (target.StartsWith("px:", StringComparison.Ordinal))
        {
            var parts = target[3..].Split(',');
            return new Point(int.Parse(parts[0]), int.Parse(parts[1]));
        }
        return Resolver?.Invoke(target);
    }

    private static void Finish()
    {
        if (Finished) return;
        Finished = true;
        Console.WriteLine($"[Demo] finished at frame {_frame}");
    }

    /// <summary>Draws the cursor into the back buffer, after the frame, so captures show it.</summary>
    public static void DrawCursor(GraphicsDevice device, SpriteBatch batch)
    {
        if (!Active || !_cursorVisible) return;
        _cursorTexture ??= BuildCursor(device);
        int scale = Math.Max(1, device.PresentationParameters.BackBufferHeight / 540);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        batch.Draw(_cursorTexture, new Rectangle((int)_cursor.X, (int)_cursor.Y, _cursorTexture.Width * scale, _cursorTexture.Height * scale), Color.White);
        batch.End();
    }

    // A plain arrow pointer: '#' outline, '.' fill. Drawn only into scripted captures.
    private static readonly string[] Arrow =
    [
        "#",
        "##",
        "#.#",
        "#..#",
        "#...#",
        "#....#",
        "#.....#",
        "#......#",
        "#.......#",
        "#........#",
        "#.....#####",
        "#..#..#",
        "#.# #..#",
        "##  #..#",
        "#    #..#",
        "     #..#",
        "      ##",
    ];

    private static Texture2D BuildCursor(GraphicsDevice device)
    {
        int width = Arrow.Max(row => row.Length), height = Arrow.Length;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < Arrow[y].Length; x++)
                pixels[y * width + x] = Arrow[y][x] switch { '#' => Color.Black, '.' => Color.White, _ => Color.Transparent };
        var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    private static void Record(KeyboardState keys)
    {
        string held = string.Join(",", keys.GetPressedKeys().Select(k => k.ToString()).Order());
        if (Recorded.Count > 0 && Recorded[^1].Keys == held) Recorded[^1] = (held, Recorded[^1].Frames + 1);
        else Recorded.Add((held, 1));
    }

    /// <summary>Writes the recorded run as a replayable script; called when the game closes.</summary>
    public static void SaveRecording()
    {
        if (!Recording || Active || Recorded.Count == 0) return;
        var steps = Recorded.Select(r => r.Keys.Length == 0
            ? (object)new { wait = r.Frames }
            : new { hold = r.Keys.Split(','), frames = r.Frames });
        File.WriteAllText(RecordPath!, JsonSerializer.Serialize(steps, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"[Demo] recorded {_frame} frames of input to {RecordPath}");
    }
}
