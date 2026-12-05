namespace KingsValley1.Editor.Tests;

public class Phase2Tests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kv1-editor-p2-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static LevelEditor Blank() =>
        new(LevelTemplates.Blank(LevelEdition.Cartridge, Synthetic.Sha1, 0, 15)) { Tool = EditorTool.Select };

    [Fact]
    public void BlankLevelIsWalledHasAnEntryAndOnlyWarnsAboutGems()
    {
        var level = LevelTemplates.Blank(LevelEdition.Cartridge, Synthetic.Sha1, 0, 15);
        Assert.Equal(1, level.Rooms);
        Assert.Null(level.DerivedFrom);
        Assert.Equal(0x12, level.Terrain[0, 10]);
        Assert.Equal(0x12, level.Terrain[31, 10]);
        Assert.Equal(0x12, level.Terrain[15, LevelTemplates.FloorRow]);
        Assert.Equal(0, level.Terrain[15, 10]);
        var door = Assert.Single(level.Doors);
        Assert.Equal((2, 18, 2), (door.Left, door.Top, door.Destination));
        var issue = Assert.Single(LevelValidator.Validate(level, Synthetic.Context));
        Assert.Equal(IssueSeverity.Warning, issue.Severity);
        Assert.True(LevelValidator.TryAssemble(level));
    }

    [Fact]
    public void BlankLevelOfTheLastPyramidLeadsBackToTheFirst() =>
        Assert.Equal(1, LevelTemplates.Blank(LevelEdition.Cartridge, Synthetic.Sha1, 14, 15).Doors[0].Destination);

    [Fact]
    public void FloodFillStaysInsideTheRegionAndIsOneUndoStep()
    {
        var editor = Blank();
        editor.Tool = EditorTool.Fill;
        editor.PaintTile = 0x12;
        editor.PointerDown(10, 10);
        editor.PointerUp();
        // The whole interior was one empty region bounded by the shell.
        Assert.Equal(0x12, editor.Level.Terrain[1, 2]);
        Assert.Equal(0x12, editor.Level.Terrain[30, 20]);
        Assert.Equal(0, editor.Level.Terrain[5, 0]); // HUD row untouched
        Assert.Equal(1, editor.History.UndoCount);
        editor.Undo();
        Assert.Equal(0, editor.Level.Terrain[10, 10]);
    }

    [Fact]
    public void FloodFillStopsAtDifferentTiles()
    {
        var editor = Blank();
        editor.Tool = EditorTool.Paint;
        editor.PointerDown(1, 10);
        for (int x = 2; x <= 30; x++) editor.PointerMove(x, 10);
        editor.PointerUp();
        editor.Tool = EditorTool.Fill;
        editor.PaintTile = 0x12;
        editor.PointerDown(5, 15);
        editor.PointerUp();
        Assert.Equal(0x12, editor.Level.Terrain[5, 11]);
        Assert.Equal(0, editor.Level.Terrain[5, 9]);
    }

    [Fact]
    public void DraggingOnAnEmptyCellSelectsAnAreaWithoutEditing()
    {
        var editor = Blank();
        editor.PointerDown(12, 8);
        editor.PointerMove(9, 6);
        editor.PointerUp();
        Assert.Equal(new CellArea(9, 6, 4, 3), editor.SelectionArea);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void CopyPasteMovesTilesAndObjectsAsOneStep()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        // Area around the gem (cell 8,12) on an empty spot first so the drag selects an area.
        editor.PointerDown(6, 13);
        editor.PointerMove(9, 11);
        editor.PointerUp();
        Assert.True(editor.Copy());
        Assert.Single(editor.Clipboard!.Objects);
        int before = editor.Level.Objects.Length;
        Assert.True(editor.Paste(20, 4));
        Assert.Equal(before + 1, editor.Level.Objects.Length);
        var copy = editor.Level.Objects[^1];
        Assert.Equal(("gem", 0, 20 * 8 + 16, 4 * 8 + 8), (copy.Kind, copy.Room, copy.X, copy.Y));
        Assert.Equal(new CellArea(20, 4, 4, 3), editor.SelectionArea);
        Assert.Equal("Paste", editor.History.NextUndoLabel);
        editor.Undo();
        Assert.Equal(before, editor.Level.Objects.Length);
    }

    [Fact]
    public void PasteIsClippedToTheRoomAndReplacesObjectsUnderIt()
    {
        var editor = Blank();
        editor.PointerDown(0, 20);
        editor.PointerMove(5, 21);
        editor.PointerUp();
        editor.Copy();
        editor.Tool = EditorTool.Place;
        editor.PlaceKind = "knife";
        editor.PointerDown(29, 20); editor.PointerUp();
        Assert.True(editor.Paste(28, 20));
        Assert.DoesNotContain(editor.Level.Objects, o => o.Kind == "knife");
        Assert.Equal(new CellArea(28, 20, 4, 2), editor.SelectionArea);
        Assert.Equal(32, editor.Level.Terrain.Width);
    }

    [Fact]
    public void DeleteClearsTheSelectedArea()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        editor.PointerDown(30, 21);
        editor.PointerMove(0, 20);
        editor.PointerUp();
        editor.DeleteSelection();
        Assert.Equal(0, editor.Level.Terrain[5, 20]);
        Assert.Null(editor.SelectionArea);
        Assert.Equal("Clear area", editor.History.NextUndoLabel);
    }

    [Fact]
    public void CopyWithoutSelectionExplainsWhatToDo()
    {
        var editor = Blank();
        Assert.False(editor.Copy());
        Assert.StartsWith("Select an area", editor.Status);
        Assert.False(editor.Paste(1, 1));
    }

    [Fact]
    public void DoorDirectionCyclesThroughNativeValues()
    {
        var editor = Blank();
        var door = editor.Level.Doors[0];
        editor.PointerDown(door.Left, door.Top); editor.PointerUp();
        editor.CycleDirection(1);
        Assert.Equal(2, editor.Level.Doors[0].Direction);
        editor.CycleDirection(-2);
        Assert.Equal(8, editor.Level.Doors[0].Direction);
    }

    [Fact]
    public void AddRoomInsertsAfterTheCurrentRoomAndShiftsLaterObjects()
    {
        var editor = new LevelEditor(Synthetic.Level()); // two rooms, mummy in room 1
        Assert.False(editor.CanAddRoom); // the cartridge holds two rooms
        var disk = new LevelEditor(Synthetic.Level() with { Edition = LevelEdition.Expanded, Objects = [new("mummy", 1, 48, 64, 2)] });
        Assert.True(disk.AddRoom());
        Assert.Equal(3, disk.Level.Rooms);
        Assert.Equal(1, disk.Room);
        Assert.Equal(2, disk.Level.Objects[0].Room);
        Assert.Equal(0x12, disk.Level.Terrain[32 + 5, LevelTemplates.FloorRow]);
        Assert.Equal(0, disk.Level.Terrain[32 + 5, 10]);
        Assert.False(disk.AddRoom());
        disk.Undo();
        Assert.Equal(2, disk.Level.Rooms);
    }

    [Fact]
    public void RemoveRoomDropsItsContentsAndKeepsOneRoom()
    {
        var editor = new LevelEditor(Synthetic.Level());
        editor.SetRoom(0);
        Assert.True(editor.RemoveRoom());
        Assert.Equal(1, editor.Level.Rooms);
        Assert.Empty(editor.Level.Doors); // the door was in room 0
        var mummy = Assert.Single(editor.Level.Objects);
        Assert.Equal(0, mummy.Room);
        Assert.False(editor.RemoveRoom());
        Assert.Equal("A level needs at least one room", editor.Status);
    }

    [Fact]
    public void TooManyRoomsForTheCartridgeIsAnError()
    {
        var level = LevelTemplates.Blank(LevelEdition.Expanded, Synthetic.Sha1, 0, 15);
        var cartridge = level with { Edition = LevelEdition.Cartridge, Terrain = level.Terrain.WithRoomInserted(1, (_, _) => 0).WithRoomInserted(2, (_, _) => 0) };
        Assert.Contains(LevelValidator.Validate(cartridge, Synthetic.Context), i => i.Message.StartsWith("This edition holds at most 2"));
    }

    [Fact]
    public void TerrainRoomOperationsKeepTheOtherRooms()
    {
        var grid = TerrainGrid.Empty(2).With(3, 4, 7).With(40, 5, 9);
        var inserted = grid.WithRoomInserted(1, (x, y) => (byte)(x == 0 ? 1 : 0));
        Assert.Equal(96, inserted.Width);
        Assert.Equal(7, inserted[3, 4]);
        Assert.Equal(1, inserted[32, 0]);
        Assert.Equal(9, inserted[72, 5]);
        var removed = inserted.WithRoomRemoved(0);
        Assert.Equal(1, removed[0, 0]);
        Assert.Equal(9, removed[40, 5]);
        Assert.Throws<ArgumentOutOfRangeException>(() => TerrainGrid.Empty(1).WithRoomRemoved(0));
    }

    [Fact]
    public void RecoveryRoundTripsAndRemembersTheSavedFile()
    {
        var store = new CustomLevelStore(_root);
        Assert.Null(store.LoadRecovery());
        string saved = store.Save(Synthetic.Level());
        store.SaveRecovery(Synthetic.Level() with { Name = "Unsaved work" }, saved);
        var recovered = store.LoadRecovery();
        Assert.NotNull(recovered);
        Assert.Equal("Unsaved work", recovered.Value.Level.Name);
        Assert.Equal(saved, recovered.Value.SourcePath);
        Assert.Single(store.List()); // the recovery file is not a saved level
        store.ClearRecovery();
        Assert.Null(store.LoadRecovery());
    }

    [Fact]
    public void RecoveryIgnoresSourcesOutsideTheLevelFolder()
    {
        var store = new CustomLevelStore(_root);
        store.SaveRecovery(Synthetic.Level(), Path.Combine(_root, "elsewhere.kv1level"));
        Assert.Null(store.LoadRecovery()!.Value.SourcePath);
    }

    [Fact]
    public void DamagedRecoveryIsIgnored()
    {
        var store = new CustomLevelStore(_root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.RecoveryPath)!);
        File.WriteAllText(store.RecoveryPath, "{");
        Assert.Null(store.LoadRecovery());
    }

    [Fact]
    public void DeleteOnlyRemovesLevelsInsideTheFolder()
    {
        var store = new CustomLevelStore(_root);
        string saved = store.Save(Synthetic.Level());
        Assert.Throws<InvalidDataException>(() => store.Delete(Path.Combine(_root, "other.kv1level")));
        store.Delete(saved);
        Assert.Empty(store.List());
    }
}
