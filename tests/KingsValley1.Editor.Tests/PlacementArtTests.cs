namespace KingsValley1.Editor.Tests;

public class PlacementArtTests
{
    [Fact]
    public void ChosenGemColourAndStairDirectionApplyToTheNextPlacedObject()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel()) { Tool = EditorTool.Place, PlaceKind = ObjectKinds.Gem };
        editor.CyclePlaceVariant(1);
        editor.PointerDown(5, 5);
        editor.PointerUp();
        Assert.Equal(0x60, editor.Level.Objects[^1].Variant);

        editor.PlaceKind = ObjectKinds.Stair;
        Assert.Equal(1, editor.PlaceVariant);
        editor.CyclePlaceVariant(1);
        editor.PointerDown(10, 10);
        editor.PointerUp();
        Assert.Equal(0, editor.Level.Objects[^1].Variant);

        editor.PlaceKind = ObjectKinds.Gem;
        Assert.Equal(0x60, editor.PlaceVariant);
    }

    [Fact]
    public void ChangingAPlacedObjectMakesTheNextOneMatch()
    {
        var editor = new LevelEditor(Synthetic.EmptyLevel()) { Tool = EditorTool.Place, PlaceKind = ObjectKinds.Gem };
        editor.PointerDown(5, 5);
        editor.PointerUp();
        editor.CycleVariant(-1);
        Assert.Equal(0x40, editor.Level.Objects[^1].Variant);
        Assert.Equal(0x40, editor.PlaceVariant);
    }

    [Fact]
    public void GemTilesSurroundItsColouredCentre()
    {
        var tiles = ObjectTiles.For(ObjectKinds.Gem, 0x70, 4, 6);
        Assert.Equal([new(4, 5, 0x40), new(3, 6, 0x41), new(4, 6, 0x47), new(5, 6, 0x42)], tiles);
    }

    [Fact]
    public void StairClimbsToTheFirstTerrainCellLikeTheAssembler()
    {
        var tiles = ObjectTiles.For(ObjectKinds.Stair, 1, 10, 15, (x, y) => y == 12);
        Assert.Equal(8, tiles.Count);
        Assert.Equal(new ObjectTile(13, 12, 0x17), tiles[^2]);
        Assert.Equal(new ObjectTile(10, 15, 0x22), tiles[0]);

        var left = ObjectTiles.For(ObjectKinds.Stair, 0, 10, 15);
        Assert.Equal(new ObjectTile(7, 12, 0x15), left[^2]);
    }

    [Fact]
    public void StairWithNoLandingStopsAtTheTopOfTheRoom()
    {
        var tiles = ObjectTiles.For(ObjectKinds.Stair, 1, 2, 4, (_, _) => false);
        Assert.All(tiles, t => Assert.True(t.Y >= LevelEditor.FirstEditableRow));
        Assert.Equal(1, tiles[^1].Y);
    }

    [Fact]
    public void RotatingDoorIsTwoTilesWideAndAsTallAsItsShape()
    {
        var tiles = ObjectTiles.For(ObjectKinds.RotatingDoor, (2 << 1) | 0x100, 3, 3);
        Assert.Equal(8, tiles.Count);
        Assert.All(tiles, t => Assert.Contains(t.Tile, new[] { 0x52, 0x53 }));
    }
}
