using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Gameplay;

public enum HeldTool { None = 0, Knife = 0x10, Pickaxe = 0x20 }
public sealed record PickupRules(int OffsetX, int Width, int OffsetY, int Height)
{
    public static PickupRules FromCartridge(byte[] image)
    {
        var hash = CartridgeInspector.Inspect(image).Sha1;
        int address = hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x5C4D,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x5C28,
            _ => throw new InvalidDataException("No measured item-contact profile exists for this image.")
        };
        var data = image.AsSpan(address-0x4000, 4);
        return new(data[0], data[1], data[2], data[3]);
    }
    public bool Touches(int playerX, int playerY, int itemX, int itemY) =>
        (((playerX-itemX-OffsetX)&255)+Width > 255) && (((playerY-itemY-OffsetY)&255)+Height > 255);
}

public sealed class ItemCollection
{
    public event Action<int>? SoundRequested;
    private readonly NativeObject[] _objects;
    private readonly PickupRules _rules;
    private readonly Dictionary<int, int> _knifeBacking = [];
    private readonly HashSet<int> _pending = [], _removed = [];
    public int[][] Map { get; }
    public HeldTool Held { get; private set; }
    public int? HeldKnifeIndex { get; private set; }
    public int Score { get; private set; }
    /// <summary>Native <c>SumaPuntos</c> adds nothing while the player is not in control (the title demo).</summary>
    public bool ScoreLocked { get; set; }
    public int GemsCollected { get; private set; }
    public int Version { get; private set; }
    public IReadOnlySet<int> Removed => _removed;
    public int TotalGems => _objects.Count(o => o.Kind == "gem");
    public int State(int index) => _objects[index].Kind switch
    {
        "gem" => _removed.Contains(index) ? 3 : _pending.Contains(index) ? 2 : 1,
        "knife" => _removed.Contains(index) ? 2 : 1,
        "pickaxe" => _removed.Contains(index) ? 0 : 1,
        _ => 0
    };
    public ItemCollection(NativeObject[] objects, int[][] map, int[][] beforeKnives, PickupRules rules, HeldTool initialHeld = HeldTool.None)
    {
        _objects = objects.ToArray(); _rules = rules; Held = initialHeld;
        Map = map.Select(row => row.ToArray()).ToArray();
        for (int i = 0; i < objects.Length; i++)
            if (objects[i].Kind == "knife")
            {
                var p = objects[i].Position;
                _knifeBacking[i] = beforeKnives[p.Y/8][p.Room*32+p.X/8];
            }
    }
    private (int X, int Y) Cell(int index)
    {
        var p = _objects[index].Position;
        return (p.Room*32+p.X/8, p.Y/8);
    }
    public void BeginUpdate()
    {
        foreach (int index in _pending)
        {
            var p = Cell(index);
            foreach (var (x,y) in new[] { (p.X,p.Y-1), (p.X-1,p.Y), (p.X,p.Y), (p.X+1,p.Y) })
            {
                Map[y][x] = 0;
                foreach (int knife in _knifeBacking.Keys.ToArray())
                    if (!_removed.Contains(knife) && Cell(knife) == (x,y))
                    { _knifeBacking[knife] = 0; Map[y][x] = 0x30; }
            }
            _removed.Add(index); GemsCollected++; Version++;
        }
        _pending.Clear();
    }
    public void RestoreScore(int score) { Score=score; Version++; }
    public void RestoreState(HeldTool held, int score, int gemsCollected, int[] removed, int[][] map)
    {
        Held = held; Score = score; GemsCollected = gemsCollected;
        _pending.Clear(); _removed.Clear();
        foreach (int index in removed) _removed.Add(index);
        for (int y = 0; y < Math.Min(Map.Length, map.Length); y++)
            Array.Copy(map[y], Map[y], Math.Min(Map[y].Length, map[y].Length));
        Version++;
    }
    public ItemsSnapshot CaptureDetail() => new(
        _knifeBacking.OrderBy(k => k.Key).Select(k => new[] { k.Key, k.Value }).ToArray(),
        _pending.Order().ToArray(), HeldKnifeIndex, Version,
        Enumerable.Range(0, _objects.Length).Where(i => _objects[i].Kind == "knife")
            .Select(i => new[] { i, _objects[i].Position.Y, _objects[i].Position.X, _objects[i].Position.Room }).ToArray());
    /// <summary>Applies the detail on top of <see cref="RestoreState"/>; call that first.</summary>
    public void RestoreDetail(ItemsSnapshot s)
    {
        _knifeBacking.Clear();
        foreach (var pair in s.KnifeBacking) _knifeBacking[pair[0]] = pair[1];
        _pending.Clear();
        foreach (int index in s.Pending) _pending.Add(index);
        foreach (var knife in s.KnifePositions)
        {
            int index = knife[0];
            if (index < 0 || index >= _objects.Length || _objects[index].Kind != "knife") throw new InvalidDataException("Save state knife identity does not match the stage.");
            _objects[index] = _objects[index] with { Position = new NativePosition(knife[1], knife[2], knife[3]) };
        }
        HeldKnifeIndex = s.HeldKnifeIndex; Version = s.Version;
    }
    public void SeedCompletedGems()
    {
        for(int i=0;i<_objects.Length;i++) if(_objects[i].Kind=="gem" && !_removed.Contains(i)) _pending.Add(i);
        BeginUpdate();
    }
    public void RemoveRotatingDoors()
    {
        foreach(var obj in _objects.Where(o=>o.Kind=="rotatingDoor"))
        {
            int left=obj.Position.Room*32+obj.Position.X/8,top=obj.Position.Y/8;
            int height=((obj.RawBytes[0]>>1)&3)+2;
            for(int row=0;row<height;row++) { Map[top+row][left]=0; Map[top+row][left+1]=1; }
        }
        Version++;
    }
    public void RefreshKnifeBackgrounds()
    {
        foreach(int index in _knifeBacking.Keys.ToArray())
        {
            if(_removed.Contains(index)) continue;
            var p=Cell(index); int tile=Map[p.Y][p.X];
            if((tile&0xF0)==0x30) continue;
            _knifeBacking[index]=tile;
            Map[p.Y][p.X]=tile is 0x21 or 0x22?tile+16:0x30;
        }
    }
    public void AddScore(int points) { if (ScoreLocked) return; Score=(Score+points)%1_000_000; Version++; }
    public void ConsumeHeldTool() { Held = HeldTool.None; HeldKnifeIndex = null; Version++; }
    public void ReturnKnife(int index, int x, int y, int backing)
    {
        if (index < 0 || index >= _objects.Length || _objects[index].Kind != "knife") throw new InvalidDataException("Invalid returning knife identity.");
        _objects[index] = _objects[index] with { Position = new NativePosition(y, x & 255, x / 256) };
        _knifeBacking[index] = backing; _removed.Remove(index); Version++;
    }
    public void AfterMotion(int x, int y, int room)
    {
        foreach (string kind in new[] { "knife", "gem", "pickaxe" })
            for (int i = 0; i < _objects.Length; i++)
            {
                var obj = _objects[i];
                if (obj.Kind != kind || _removed.Contains(i) || _pending.Contains(i) || obj.Position.Room != room) continue;
                if (kind != "gem" && Held != HeldTool.None) continue;
                if (!_rules.Touches(x, y, obj.Position.X, obj.Position.Y)) continue;
                Version++;
                SoundRequested?.Invoke(kind == "gem" ? 9 : 4);
                if (kind == "gem") { _pending.Add(i); if (!ScoreLocked) Score = (Score+500)%1_000_000; }
                else
                {
                    Held = kind == "knife" ? HeldTool.Knife : HeldTool.Pickaxe;
                    HeldKnifeIndex = kind == "knife" ? i : null;
                    _removed.Add(i); var p = Cell(i);
                    Map[p.Y][p.X] = kind == "knife" ? _knifeBacking[i] : 0;
                }
            }
    }
}
