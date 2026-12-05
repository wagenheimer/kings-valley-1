using System.Collections.Immutable;

namespace KingsValley1.Editor;

/// <summary>A rectangle of room-local cells.</summary>
public sealed record CellArea(int X, int Y, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;

    public static CellArea Between(int x0, int y0, int x1, int y1) =>
        new(Math.Min(x0, x1), Math.Min(y0, y1), Math.Abs(x1 - x0) + 1, Math.Abs(y1 - y0) + 1);
}

/// <summary>Copied cells and the objects whose anchor cell lies inside them, relative to the area's corner.</summary>
public sealed record LevelClipboard(int Width, int Height, ImmutableArray<byte> Tiles, ImmutableArray<LevelObject> Objects);

/// <summary>Area selection, clipboard, flood fill, rooms and door direction.</summary>
public sealed partial class LevelEditor
{
    private (int X, int Y)? _areaAnchor;

    public CellArea? SelectionArea { get; private set; }
    public LevelClipboard? Clipboard { get; private set; }
    public bool CanAddRoom => Level.Rooms < CustomLevel.MaxRoomsFor(Level.Edition);
    public bool CanRemoveRoom => Level.Rooms > 1;

    private void StartArea(int cellX, int cellY)
    {
        _areaAnchor = (cellX, cellY);
        SelectionArea = new CellArea(cellX, cellY, 1, 1);
    }

    private void ExtendArea(int cellX, int cellY)
    {
        if (_areaAnchor is { } anchor) SelectionArea = CellArea.Between(anchor.X, anchor.Y, cellX, cellY);
    }

    /// <summary>Copies the selected area, or the selected object alone.</summary>
    public bool Copy()
    {
        if (StrokeActive) return false;
        var area = SelectionArea;
        if (area == null && SelectedObject is { } index)
        {
            var o = Level.Objects[index];
            area = new CellArea(o.CellX, o.CellY, 1, 1);
        }
        if (area == null) { Status = "Select an area first (SELECT tool, drag on an empty cell)"; return false; }
        var tiles = ImmutableArray.CreateBuilder<byte>(area.Width * area.Height);
        for (int y = 0; y < area.Height; y++)
            for (int x = 0; x < area.Width; x++)
                tiles.Add(Level.Terrain[Room * Columns + area.X + x, area.Y + y]);
        var objects = Level.Objects
            .Where(o => o.Room == Room && area.Contains(o.CellX, o.CellY))
            .Select(o => o with { Room = 0, X = o.X - area.X * 8, Y = o.Y - area.Y * 8 })
            .ToImmutableArray();
        Clipboard = new LevelClipboard(area.Width, area.Height, tiles.MoveToImmutable(), objects);
        Status = $"Copied {area.Width}x{area.Height} cells and {objects.Length} objects";
        return true;
    }

    /// <summary>Pastes the clipboard with its corner on a cell, clipped to the editable part of the room. One undo step.</summary>
    public bool Paste(int cellX, int cellY)
    {
        if (StrokeActive || Clipboard is not { } clip || !InRoom(cellX, cellY)) return false;
        var changes = new List<(int, int, byte)>();
        for (int y = 0; y < clip.Height; y++)
            for (int x = 0; x < clip.Width; x++)
                if (InRoom(cellX + x, cellY + y))
                    changes.Add((Room * Columns + cellX + x, cellY + y, clip.Tiles[y * clip.Width + x]));
        var pasted = clip.Objects
            .Select(o => o with { Room = Room, X = o.X + cellX * 8, Y = o.Y + cellY * 8 })
            .Where(o => o.X <= 248 && o.CellY <= LastEditableRow)
            .ToList();
        var area = new CellArea(cellX, cellY, Math.Min(clip.Width, Columns - cellX), Math.Min(clip.Height, LastEditableRow + 1 - cellY));
        // Pasting replaces what was under the area, as painting does.
        var kept = Level.Objects.Where(o => o.Room != Room || !area.Contains(o.CellX, o.CellY));
        Commit(Level with { Terrain = Level.Terrain.WithCells(changes), Objects = [.. kept, .. pasted] }, "Paste");
        ClearSelection();
        SelectionArea = area;
        return true;
    }

    private void ClearArea(CellArea area)
    {
        var changes = new List<(int, int, byte)>();
        for (int y = area.Y; y < area.Y + area.Height; y++)
            for (int x = area.X; x < area.X + area.Width; x++)
                changes.Add((Room * Columns + x, y, (byte)0));
        var kept = Level.Objects.Where(o => o.Room != Room || !area.Contains(o.CellX, o.CellY)).ToImmutableArray();
        Commit(Level with { Terrain = Level.Terrain.WithCells(changes), Objects = kept }, "Clear area");
        ClearSelection();
    }

    /// <summary>4-way flood fill of same-tile cells inside the current room's editable rows.</summary>
    private void FloodFill(int cellX, int cellY, byte tile)
    {
        int offset = Room * Columns;
        byte target = Level.Terrain[offset + cellX, cellY];
        if (target == tile) return;
        var seen = new HashSet<(int, int)>();
        var queue = new Queue<(int X, int Y)>([(cellX, cellY)]);
        var changes = new List<(int, int, byte)>();
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (!InRoom(x, y) || !seen.Add((x, y)) || Level.Terrain[offset + x, y] != target) continue;
            changes.Add((offset + x, y, tile));
            queue.Enqueue((x + 1, y)); queue.Enqueue((x - 1, y)); queue.Enqueue((x, y + 1)); queue.Enqueue((x, y - 1));
        }
        Level = Level with { Terrain = Level.Terrain.WithCells(changes) };
    }

    /// <summary>Steps the selected door's entry direction through the native values 1, 2, 4 and 8.</summary>
    public void CycleDirection(int delta)
    {
        if (StrokeActive || SelectedDoor is not { } slot) return;
        var door = Level.Doors.First(d => d.Slot == slot);
        int index = Array.IndexOf(DoorDirections, door.Direction);
        int next = DoorDirections[((Math.Max(index, 0) + delta) % 4 + 4) % 4];
        Commit(Level with { Doors = Level.Doors.Replace(door, door with { Direction = next }) }, "Change door");
    }

    public static readonly int[] DoorDirections = [1, 2, 4, 8];

    /// <summary>Adds a room after the current one, with a floor and ceiling, and moves to it.</summary>
    public bool AddRoom()
    {
        if (StrokeActive || !CanAddRoom) { Status = $"This edition holds at most {CustomLevel.MaxRoomsFor(Level.Edition)} rooms"; return false; }
        int at = Room + 1;
        var terrain = Level.Terrain.WithRoomInserted(at, (x, y) => LevelTemplates.ShellTile(x, y, leftWall: false, rightWall: false));
        Commit(Level with
        {
            Terrain = terrain,
            Objects = [.. Level.Objects.Select(o => o.Room >= at ? o with { Room = o.Room + 1 } : o)],
            Doors = [.. Level.Doors.Select(d => d.Room >= at ? d with { Room = d.Room + 1 } : d)]
        }, "Add room");
        SetRoom(at);
        return true;
    }

    /// <summary>Removes the current room with its objects and doors. One undo step.</summary>
    public bool RemoveRoom()
    {
        if (StrokeActive || !CanRemoveRoom) { Status = "A level needs at least one room"; return false; }
        int room = Room;
        Commit(Level with
        {
            Terrain = Level.Terrain.WithRoomRemoved(room),
            Objects = [.. Level.Objects.Where(o => o.Room != room).Select(o => o.Room > room ? o with { Room = o.Room - 1 } : o)],
            Doors = [.. Level.Doors.Where(d => d.Room != room).Select(d => d.Room > room ? d with { Room = d.Room - 1 } : d)]
        }, "Remove room");
        SetRoom(Math.Min(room, Level.Rooms - 1));
        return true;
    }
}
