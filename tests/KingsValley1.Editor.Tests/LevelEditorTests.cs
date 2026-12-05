namespace KingsValley1.Editor.Tests;

public class LevelEditorTests
{
    [Fact]
    public void OnePaintStrokeIsOneUndoStep()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel());
        editor.PointerDown(1, 1);
        editor.PointerMove(2, 1);
        editor.PointerMove(3, 1);
        editor.PointerUp();

        Assert.Equal(1, editor.History.UndoCount);
        Assert.Equal(0x12, editor.Level.Terrain[3, 1]);
        Assert.True(editor.Undo());
        Assert.Equal(0, editor.Level.Terrain[1, 1]);
        Assert.Equal(0, editor.Level.Terrain[3, 1]);
        Assert.True(editor.Redo());
        Assert.Equal(0x12, editor.Level.Terrain[2, 1]);
    }

    [Fact]
    public void StrokeThatChangesNothingRecordsNoHistory()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel()) { Tool = EditorTool.Erase };
        editor.PointerDown(4, 4);
        editor.PointerUp();
        Assert.False(editor.History.CanUndo);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void HudRowAndCellsOutsideTheRoomAreNotEditable()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel());
        editor.PointerDown(0, 0);
        editor.PointerUp();
        editor.PointerDown(32, 5);
        editor.PointerUp();
        editor.PointerDown(5, 22);
        editor.PointerUp();
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void PaintWritesIntoTheCurrentRoom()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel(rooms: 2));
        editor.SetRoom(1);
        editor.PointerDown(0, 5);
        editor.PointerUp();
        Assert.Equal(0x12, editor.Level.Terrain[32, 5]);
        Assert.Equal(0, editor.Level.Terrain[0, 5]);
    }

    [Fact]
    public void RightButtonErasesTerrainAndObjectsWhateverTheTool()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Place };
        int gems = editor.Level.Objects.Count(o => o.Kind == "gem");
        editor.PointerDown(8, 12, alternate: true);
        editor.PointerUp();
        Assert.Equal(gems - 1, editor.Level.Objects.Count(o => o.Kind == "gem"));
        Assert.Equal(0, editor.Level.Terrain[8, 12]);
        Assert.Equal("Erase", editor.History.NextUndoLabel);
    }

    [Fact]
    public void PlacingOnAnExistingObjectSelectsItInsteadOfStacking()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Place, PlaceKind = "knife" };
        int count = editor.Level.Objects.Length;
        editor.PointerDown(8, 11); // top cell of the gem
        editor.PointerUp();
        Assert.Equal(count, editor.Level.Objects.Length);
        Assert.Equal("gem", editor.Level.Objects[editor.SelectedObject!.Value].Kind);
    }

    [Fact]
    public void PlacedObjectSnapsToTheCellAndIsSelected()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel()) { Tool = EditorTool.Place, PlaceKind = "pickaxe" };
        editor.PointerDown(7, 9);
        editor.PointerUp();
        var placed = Assert.Single(editor.Level.Objects);
        Assert.Equal(new LevelObject("pickaxe", 0, 56, 72, 0), placed);
        Assert.Equal(0, editor.SelectedObject);
    }

    [Fact]
    public void DoorsUseFreeSlotsAndStopAtFour()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel()) { Tool = EditorTool.Place, PlaceKind = LevelEditor.DoorKind };
        for (int i = 0; i < 5; i++) { editor.PointerDown(i * 6, 10); editor.PointerUp(); }
        Assert.Equal([0, 1, 2, 3], editor.Level.Doors.Select(d => d.Slot));
        Assert.Equal("All four door slots are in use", editor.Status);
        Assert.Equal(0, editor.Level.Doors[0].Left);
        Assert.Equal(10, editor.Level.Doors[0].Top);
    }

    [Fact]
    public void DraggingMovesTheSelectedObjectAsOneUndoStep()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        editor.PointerDown(8, 12);
        editor.PointerMove(9, 12);
        editor.PointerMove(10, 11);
        editor.PointerUp();
        var gem = editor.Level.Objects.Single(o => o.Kind == "gem");
        Assert.Equal((80, 88), (gem.X, gem.Y));
        Assert.Equal(1, editor.History.UndoCount);
        editor.Undo();
        Assert.Equal((64, 96), (editor.Level.Objects.Single(o => o.Kind == "gem").X, editor.Level.Objects.Single(o => o.Kind == "gem").Y));
    }

    [Fact]
    public void PlacingOnAnObjectDragsItInsteadOfAddingAnother()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Place, PlaceKind = ObjectKinds.Mummy };
        int count = editor.Level.Objects.Length;
        editor.PointerDown(8, 12);
        editor.PointerMove(9, 12);
        editor.PointerMove(10, 11);
        editor.PointerUp();
        var gem = editor.Level.Objects.Single(o => o.Kind == "gem");
        Assert.Equal((80, 88), (gem.X, gem.Y));
        Assert.Equal(count, editor.Level.Objects.Length);
        Assert.Equal(1, editor.History.UndoCount);
        Assert.Equal("Move gem", editor.Status);
    }

    [Fact]
    public void PlacingADoorOnADoorDragsIt()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Place, PlaceKind = LevelEditor.DoorKind };
        var door = editor.Level.Doors[0];
        editor.PointerDown(door.Left + 1, door.Top + 1);
        editor.PointerMove(door.Left + 2, door.Top + 1);
        editor.PointerUp();
        Assert.Single(editor.Level.Doors);
        Assert.Equal(door.Left + 1, editor.Level.Doors[0].Left);
        Assert.Equal(1, editor.History.UndoCount);
    }

    [Fact]
    public void ClickingAnObjectInPlaceModeOnlySelectsIt()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Place, PlaceKind = ObjectKinds.Gem };
        editor.PointerDown(8, 12);
        editor.PointerUp();
        Assert.NotNull(editor.SelectedObject);
        Assert.Equal(0, editor.History.UndoCount);
    }

    [Fact]
    public void DraggingADoorKeepsItInsideTheRoom()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        var door = editor.Level.Doors[0];
        editor.PointerDown(door.Left, door.Top);
        editor.PointerMove(door.Left - 5, door.Top);
        editor.PointerUp();
        Assert.Equal(door, editor.Level.Doors[0]);
        Assert.Equal(0, editor.SelectedDoor);
    }

    [Fact]
    public void SelectingEmptyCellClearsSelection()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        editor.PointerDown(8, 12); editor.PointerUp();
        Assert.NotNull(editor.SelectedObject);
        editor.PointerDown(30, 3); editor.PointerUp();
        Assert.Null(editor.SelectedObject);
        Assert.Null(editor.SelectedDoor);
    }

    [Fact]
    public void DeleteRemovesSelectionAndCanBeUndone()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        var door = editor.Level.Doors[0];
        editor.PointerDown(door.Left + 2, door.Top + 1); editor.PointerUp();
        editor.DeleteSelection();
        Assert.Empty(editor.Level.Doors);
        editor.Undo();
        Assert.Single(editor.Level.Doors);
    }

    [Theory]
    [InlineData("gem", 0x50, 1, 0x60)]
    [InlineData("gem", 0x85, 1, 0x35)]
    [InlineData("gem", 0x30, -1, 0x80)]
    [InlineData("mummy", 4, 1, 0)]
    [InlineData("stair", 1, 1, 0)]
    [InlineData("rotatingDoor", 0x00, 1, 0x02)]
    [InlineData("rotatingDoor", 0x06, 1, 0x100)]
    [InlineData("knife", 0, 1, 0)]
    public void VariantsCycleWithinNativeRanges(string kind, int variant, int delta, int expected) =>
        Assert.Equal(expected, LevelEditor.NextVariant(kind, variant, delta));

    [Fact]
    public void CycleVariantChangesTheSelectedObject()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        editor.PointerDown(8, 12); editor.PointerUp();
        editor.CycleVariant(1);
        Assert.Equal(0x60, editor.Level.Objects.Single(o => o.Kind == "gem").Variant);
        Assert.Equal("Change gem", editor.History.NextUndoLabel);
    }

    [Fact]
    public void DoorDestinationWrapsAroundThePyramidCount()
    {
        var editor = new LevelEditor(Synthetic.Level()) { Tool = EditorTool.Select };
        var door = editor.Level.Doors[0];
        editor.PointerDown(door.Left, door.Top); editor.PointerUp();
        editor.CycleDestination(-2, 15);
        Assert.Equal(15, editor.Level.Doors[0].Destination);
    }

    [Fact]
    public void NewEditClearsRedoAndDirtyFollowsTheSavedSnapshot()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel());
        editor.PointerDown(1, 1); editor.PointerUp();
        editor.MarkSaved();
        Assert.False(editor.IsDirty);
        editor.PointerDown(2, 2); editor.PointerUp();
        Assert.True(editor.IsDirty);
        editor.Undo();
        Assert.False(editor.IsDirty);
        Assert.True(editor.History.CanRedo);
        editor.PointerDown(3, 3); editor.PointerUp();
        Assert.False(editor.History.CanRedo);
    }

    [Fact]
    public void HistoryKeepsOnlyTheNewestSteps()
    {
        var history = new EditHistory(limit: 3);
        var level = Synthetic.EmptyLevel();
        for (int i = 0; i < 5; i++) history.Record(level with { Name = "L" + i }, "step " + i);
        Assert.Equal(3, history.UndoCount);
        Assert.Equal("L4", history.Undo(level)!.Name);
        Assert.Equal("L3", history.Undo(level)!.Name);
        Assert.Equal("L2", history.Undo(level)!.Name);
        Assert.Null(history.Undo(level));
    }

    [Fact]
    public void RoomChangeWrapsAndIsIgnoredDuringAStroke()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel(rooms: 3));
        editor.SetRoom(-1);
        Assert.Equal(2, editor.Room);
        editor.PointerDown(1, 1);
        editor.SetRoom(0);
        Assert.Equal(2, editor.Room);
        editor.PointerUp();
    }

    [Fact]
    public void RenameIsUndoableAndRejectsBlankNames()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel());
        editor.Rename("   ");
        Assert.Equal("Empty", editor.Level.Name);
        editor.Rename("Tomb of tests");
        Assert.Equal("Tomb of tests", editor.Level.Name);
        editor.Undo();
        Assert.Equal("Empty", editor.Level.Name);
    }
}
