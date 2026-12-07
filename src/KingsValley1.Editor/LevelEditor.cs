using System.Collections.Immutable;

namespace KingsValley1.Editor;

public enum EditorTool { Paint, Erase, Place, Select, Fill }

/// <summary>
/// Input-agnostic editing state. The desktop view converts mouse and keys into room-local cell
/// coordinates (0-31, 0-21) and calls these methods; every change goes through <see cref="EditHistory"/>.
/// </summary>
public sealed partial class LevelEditor
{
    public const string DoorKind = "door";
    public const int Columns = 32;
    /// <summary>Terrain row 0 sits under the HUD and the last visible row is native filler.</summary>
    public const int FirstEditableRow = 1, LastEditableRow = 21;

    private CustomLevel? _saved;
    private CustomLevel? _strokeStart;
    private string _strokeLabel = "";
    private (int X, int Y)? _dragFrom;
    private bool _strokeErases;

    public LevelEditor(CustomLevel level)
    {
        Level = _saved = level;
        PlaceKind = ObjectKinds.Gem;
    }

    public CustomLevel Level { get; private set; }
    public EditHistory History { get; } = new();
    public int Room { get; private set; }
    public EditorTool Tool { get; set; } = EditorTool.Paint;
    public byte PaintTile { get; set; } = 0x12;
    public string PlaceKind { get; set; }
    private readonly Dictionary<string, int> _placeVariants = [];

    /// <summary>The variant the next placed object of <see cref="PlaceKind"/> gets: gem colour, stair direction and so on.</summary>
    public int PlaceVariant => PlaceVariantFor(PlaceKind);

    /// <summary>The variant objects of <paramref name="kind"/> are placed with: the last one chosen, or the default.</summary>
    public int PlaceVariantFor(string kind) => _placeVariants.TryGetValue(kind, out int variant) ? variant : DefaultVariant(kind);

    /// <summary>Steps the variant objects of <see cref="PlaceKind"/> are placed with.</summary>
    public void CyclePlaceVariant(int delta)
    {
        _placeVariants[PlaceKind] = NextVariant(PlaceKind, PlaceVariant, delta);
        Status = $"Place {PlaceKind}: {DescribeVariant(PlaceKind, PlaceVariant).ToLowerInvariant()}";
    }
    public int? SelectedObject { get; private set; }
    public int? SelectedDoor { get; private set; }
    public string Status { get; private set; } = "";
    public bool IsDirty => !ReferenceEquals(Level, _saved);
    public bool StrokeActive => _strokeStart != null;

    public IReadOnlyList<string> PlaceableKinds => [.. ObjectKinds.For(Level.Edition), DoorKind];

    public void MarkSaved() => _saved = Level;

    /// <summary>Marks the document as differing from any saved file, e.g. after recovering unsaved work.</summary>
    public void MarkUnsaved() => _saved = null;

    public void SetRoom(int room)
    {
        if (StrokeActive) return;
        Room = (room % Level.Rooms + Level.Rooms) % Level.Rooms;
        ClearSelection();
    }

    public void Rename(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0 || trimmed.Length > CustomLevelFormat.MaxTextLength || trimmed == Level.Name) return;
        Commit(Level with { Name = trimmed }, "Rename");
    }

    public void PointerDown(int cellX, int cellY, bool alternate = false)
    {
        if (!InRoom(cellX, cellY) || StrokeActive) return;
        _strokeStart = Level;
        _strokeErases = alternate;
        var tool = alternate ? EditorTool.Erase : Tool;
        switch (tool)
        {
            case EditorTool.Paint: _strokeLabel = "Paint"; PaintCell(cellX, cellY, PaintTile); break;
            case EditorTool.Erase: _strokeLabel = "Erase"; EraseCell(cellX, cellY); break;
            case EditorTool.Place: Place(cellX, cellY); break;
            case EditorTool.Select: _strokeLabel = "Move"; Select(cellX, cellY); break;
            case EditorTool.Fill: _strokeLabel = "Fill"; FloodFill(cellX, cellY, PaintTile); break;
        }
    }

    public void PointerMove(int cellX, int cellY)
    {
        if (!StrokeActive || !InRoom(cellX, cellY)) return;
        var tool = _strokeErases ? EditorTool.Erase : Tool;
        if (tool == EditorTool.Paint) PaintCell(cellX, cellY, PaintTile);
        else if (tool == EditorTool.Erase) EraseCell(cellX, cellY);
        else if (tool is EditorTool.Select or EditorTool.Place) Drag(cellX, cellY);
    }

    public void PointerUp()
    {
        if (_strokeStart is not { } start) return;
        _strokeStart = null;
        _dragFrom = null;
        if (!ReferenceEquals(start, Level))
        {
            History.Record(start, _strokeLabel);
            Status = _strokeLabel;
        }
    }

    public bool Undo()
    {
        if (StrokeActive || History.Undo(Level) is not { } previous) return false;
        Status = "Undo";
        Level = previous;
        ClampRoomAndSelection();
        return true;
    }

    public bool Redo()
    {
        if (StrokeActive || History.Redo(Level) is not { } next) return false;
        Status = "Redo";
        Level = next;
        ClampRoomAndSelection();
        return true;
    }

    public void DeleteSelection()
    {
        if (StrokeActive) return;
        if (SelectionArea is { } area) { ClearArea(area); return; }
        if (SelectedObject is { } index)
        {
            string kind = Level.Objects[index].Kind;
            Commit(Level with { Objects = Level.Objects.RemoveAt(index) }, "Delete " + kind);
        }
        else if (SelectedDoor is { } slot)
            Commit(Level with { Doors = Level.Doors.RemoveAll(d => d.Slot == slot) }, "Delete door");
        ClearSelection();
    }

    /// <summary>Steps the selected object's native variant: gem colour, mummy type, stair direction, rotating-door shape.</summary>
    public void CycleVariant(int delta)
    {
        if (StrokeActive || SelectedObject is not { } index) return;
        var o = Level.Objects[index];
        int variant = NextVariant(o.Kind, o.Variant, delta);
        if (variant == o.Variant) return;
        // The next one placed matches the one just changed, so a row of red gems needs one change.
        _placeVariants[o.Kind] = variant;
        Commit(Level with { Objects = Level.Objects.SetItem(index, o with { Variant = variant }) }, "Change " + o.Kind);
    }

    /// <summary>Steps the selected door's destination pyramid.</summary>
    public void CycleDestination(int delta, int pyramidCount)
    {
        if (StrokeActive || SelectedDoor is not { } slot || pyramidCount < 1) return;
        var door = Level.Doors.First(d => d.Slot == slot);
        int destination = ((door.Destination - 1 + delta) % pyramidCount + pyramidCount) % pyramidCount + 1;
        Commit(Level with { Doors = Level.Doors.Replace(door, door with { Destination = destination }) }, "Change door");
    }

    public static int NextVariant(string kind, int variant, int delta)
    {
        switch (kind)
        {
            case ObjectKinds.Gem:
                // Gem centres use tiles 43-48; the low nibble is kept as stored.
                int colour = Math.Clamp(variant >> 4, 3, 8) - 3;
                colour = ((colour + delta) % 6 + 6) % 6;
                return ((colour + 3) << 4) | (variant & 15);
            case ObjectKinds.Mummy: return ((variant + delta) % 5 + 5) % 5;
            case ObjectKinds.Stair: return variant ^ 1;
            case ObjectKinds.RotatingDoor:
                // Three bits: height (bits 1-2 of the flag byte) and orientation (bit 8).
                int shape = ((variant >> 1) & 3) | ((variant >> 6) & 4);
                shape = ((shape + delta) % 8 + 8) % 8;
                return (variant & 0xF9) | ((shape & 3) << 1) | ((shape & 4) << 6);
            default: return variant;
        }
    }

    public static string DescribeVariant(string kind, int variant) => kind switch
    {
        ObjectKinds.Gem => $"COLOUR {(variant >> 4) - 2}",
        ObjectKinds.Mummy => $"TYPE {variant}",
        ObjectKinds.Stair => (variant & 1) != 0 ? "UP RIGHT" : "UP LEFT",
        ObjectKinds.RotatingDoor => $"HEIGHT {((variant >> 1) & 3) + 2} {((variant >> 8) & 1) switch { 0 => "L", _ => "R" }}",
        _ => ""
    };

    /// <summary>Cells an object covers in its room, for hit-testing and highlighting.</summary>
    public static IEnumerable<(int X, int Y)> Footprint(LevelObject o)
    {
        int x = o.CellX, y = o.CellY;
        switch (o.Kind)
        {
            case ObjectKinds.Gem: return [(x, y - 1), (x - 1, y), (x, y), (x + 1, y)];
            case ObjectKinds.Mummy: return [(x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1)];
            case ObjectKinds.Stair: return [(x, y), (x + 1, y)];
            case ObjectKinds.RotatingDoor:
                int height = ((o.Variant >> 1) & 3) + 2;
                return Enumerable.Range(0, height).SelectMany(row => new[] { (x, y + row), (x + 1, y + row) });
            default: return [(x, y)];
        }
    }

    public static IEnumerable<(int X, int Y)> Footprint(LevelDoor door) =>
        Enumerable.Range(0, LevelDoor.Height).SelectMany(row => Enumerable.Range(0, LevelDoor.Width).Select(col => (door.Left + col, door.Top + row)));

    public int? ObjectAt(int cellX, int cellY)
    {
        for (int i = Level.Objects.Length - 1; i >= 0; i--)
            if (Level.Objects[i].Room == Room && Footprint(Level.Objects[i]).Contains((cellX, cellY))) return i;
        return null;
    }

    public int? DoorAt(int cellX, int cellY) =>
        Level.Doors.FirstOrDefault(d => d.Room == Room && Footprint(d).Contains((cellX, cellY)))?.Slot;

    public void ClearSelection()
    {
        SelectedObject = null;
        SelectedDoor = null;
        SelectionArea = null;
        _areaAnchor = null;
    }

    internal static bool InRoom(int cellX, int cellY) =>
        cellX is >= 0 and < Columns && cellY is >= FirstEditableRow and <= LastEditableRow;

    private void PaintCell(int cellX, int cellY, byte tile)
    {
        var terrain = Level.Terrain.With(Room * Columns + cellX, cellY, tile);
        if (!ReferenceEquals(terrain, Level.Terrain)) Level = Level with { Terrain = terrain };
    }

    private void EraseCell(int cellX, int cellY)
    {
        PaintCell(cellX, cellY, 0);
        if (ObjectAt(cellX, cellY) is { } index) { Level = Level with { Objects = Level.Objects.RemoveAt(index) }; ClearSelection(); }
        else if (DoorAt(cellX, cellY) is { } slot) { Level = Level with { Doors = Level.Doors.RemoveAll(d => d.Slot == slot) }; ClearSelection(); }
    }

    private void Place(int cellX, int cellY)
    {
        // Placing on an existing object (or a door on a door) picks it up instead of stacking a duplicate:
        // dragging then moves it.
        if (ObjectAt(cellX, cellY) is { } existing) { PickUp(cellX, cellY, existing, null); return; }
        if (PlaceKind == DoorKind && DoorAt(cellX, cellY) is { } slot) { PickUp(cellX, cellY, null, slot); return; }
        _strokeLabel = "Place " + PlaceKind;
        if (PlaceKind == DoorKind) { PlaceDoor(cellX, cellY); return; }
        var placed = new LevelObject(PlaceKind, Room, cellX * 8, cellY * 8, PlaceVariant);
        Level = Level with { Objects = Level.Objects.Add(placed) };
        ClearSelection();
        SelectedObject = Level.Objects.Length - 1;
    }

    private void PickUp(int cellX, int cellY, int? objectIndex, int? doorSlot)
    {
        ClearSelection();
        SelectedObject = objectIndex;
        SelectedDoor = doorSlot;
        _dragFrom = (cellX, cellY);
        _strokeLabel = "Move " + (objectIndex is { } index ? Level.Objects[index].Kind : "door");
    }

    private void PlaceDoor(int cellX, int cellY)
    {
        var used = Level.Doors.Select(d => d.Slot).ToHashSet();
        int free = Enumerable.Range(0, 4).FirstOrDefault(s => !used.Contains(s), -1);
        if (free < 0) { Status = "All four door slots are in use"; return; }
        int destination = Level.TemplatePyramid + 2;
        Level = Level with { Doors = Level.Doors.Add(new LevelDoor(free, Room, cellX * 8 + 16, cellY * 8 + 8, destination, 1)) };
        ClearSelection();
        SelectedDoor = free;
    }

    private void Select(int cellX, int cellY)
    {
        ClearSelection();
        SelectedObject = ObjectAt(cellX, cellY);
        if (SelectedObject == null) SelectedDoor = DoorAt(cellX, cellY);
        _dragFrom = SelectedObject != null || SelectedDoor != null ? (cellX, cellY) : null;
        if (_dragFrom == null) StartArea(cellX, cellY);
    }

    private void Drag(int cellX, int cellY)
    {
        if (_areaAnchor != null) { ExtendArea(cellX, cellY); return; }
        if (_dragFrom is not { } from) return;
        int dx = (cellX - from.X) * 8, dy = (cellY - from.Y) * 8;
        if (dx == 0 && dy == 0) return;
        if (SelectedObject is { } index)
        {
            var o = Level.Objects[index];
            if (o.X + dx is < 0 or > 248 || o.Y + dy is < 8 or > 168) return;
            Level = Level with { Objects = Level.Objects.SetItem(index, o with { X = o.X + dx, Y = o.Y + dy }) };
        }
        else if (SelectedDoor is { } slot)
        {
            var door = Level.Doors.First(d => d.Slot == slot);
            var moved = door with { X = door.X + dx, Y = door.Y + dy };
            if (moved.Left < 0 || moved.Left + LevelDoor.Width > Columns || moved.Top < 1 || moved.Top + LevelDoor.Height > 23) return;
            Level = Level with { Doors = Level.Doors.Replace(door, moved) };
        }
        _dragFrom = (cellX, cellY);
    }

    public static int DefaultVariant(string kind) => kind switch
    {
        ObjectKinds.Gem => 0x50,
        ObjectKinds.Stair => 1,
        _ => 0
    };

    internal void Commit(CustomLevel next, string label)
    {
        if (ReferenceEquals(next, Level)) return;
        History.Record(Level, label);
        Level = next;
        Status = label;
    }

    private void ClampRoomAndSelection()
    {
        Room = Math.Min(Room, Level.Rooms - 1);
        SelectionArea = null;
        if (SelectedObject is { } i && i >= Level.Objects.Length) SelectedObject = null;
        if (SelectedDoor is { } s && Level.Doors.All(d => d.Slot != s)) SelectedDoor = null;
    }
}
