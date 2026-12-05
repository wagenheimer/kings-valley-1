namespace KingsValley1.Editor.Tests;

public sealed class LevelThumbnailTests
{
    [Fact]
    public void RoomsSitSideBySideWithOnePixelPerCellAndAGap()
    {
        var image = LevelThumbnail.Of(Synthetic.Level());

        Assert.Equal(2 * 32 + 1, image.Width);
        Assert.Equal(22, image.Height);
        Assert.All(Enumerable.Range(0, 22), y => Assert.Equal(ThumbnailPixel.Outside, image.At(32, y)));
        Assert.Equal(ThumbnailPixel.Empty, image.At(5, 2));
    }

    [Fact]
    public void BricksAreDiggableExceptAtTheRoomEdges()
    {
        var image = LevelThumbnail.Of(Synthetic.Level());

        Assert.Equal(ThumbnailPixel.Wall, image.At(0, 20));
        Assert.Equal(ThumbnailPixel.Soft, image.At(1, 20));
        Assert.Equal(ThumbnailPixel.Wall, image.At(31, 20));
        Assert.Equal(ThumbnailPixel.Wall, image.At(33, 20)); // first column of room 2
        Assert.Equal(ThumbnailPixel.Soft, image.At(15, 12));
    }

    [Fact]
    public void ObjectsAndDoorsAreMarkedInTheirRooms()
    {
        var image = LevelThumbnail.Of(Synthetic.Level());

        // Door slot 1 stands on the floor of room 1: its 5x3 art starts at cell (3, 18).
        for (int y = 18; y < 21; y++)
            for (int x = 3; x < 8; x++)
                Assert.Equal(ThumbnailPixel.Door, image.At(x, y));
        Assert.Equal(ThumbnailPixel.Gem, image.At(8, 11));
        Assert.Equal(ThumbnailPixel.Mummy, image.At(33 + 6, 8)); // the mummy stands in room 2
    }

    [Fact]
    public void StairsAreDrawnWhereTheGameWouldBuildThem()
    {
        var level = Synthetic.Level(); // its right-going staircase climbs from the floor to the platform on row 12

        var image = LevelThumbnail.Of(level);

        Assert.Equal(ThumbnailPixel.Stair, image.At(10, 19));
        Assert.Equal(ThumbnailPixel.Stair, image.At(13, 16));
        Assert.True(image.Pixels.Count(p => p == ThumbnailPixel.Stair) >= 14);
    }

    [Fact]
    public void UnbuildableStairsFallBackToTheRawTerrain()
    {
        var level = Synthetic.Level();
        level = level with { Objects = [.. level.Objects.Select(o => o.Kind == ObjectKinds.Stair ? o with { Y = 2 * 8 } : o)] };

        var image = LevelThumbnail.Of(level);

        Assert.DoesNotContain(ThumbnailPixel.Stair, image.Pixels);
        Assert.Equal(ThumbnailPixel.Soft, image.At(1, 20));
    }

    [Fact]
    public void ReductionKeepsTheMostImportantPixel()
    {
        var image = LevelThumbnail.Of(Synthetic.Level());

        var small = image.Reduce(2);

        Assert.Equal(33, small.Width);
        Assert.Equal(11, small.Height);
        Assert.Contains(ThumbnailPixel.Gem, small.Pixels);
        Assert.Contains(ThumbnailPixel.Mummy, small.Pixels);
        Assert.Contains(ThumbnailPixel.Door, small.Pixels);
        Assert.Equal(ThumbnailPixel.Door, small.At(2, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Reduce(0));
    }

    [Theory]
    [InlineData(0x00, 5, ThumbnailPixel.Empty)]
    [InlineData(0x12, 5, ThumbnailPixel.Soft)]
    [InlineData(0x12, 0, ThumbnailPixel.Wall)]
    [InlineData(0x19, 5, ThumbnailPixel.Wall)]
    [InlineData(0x50, 5, ThumbnailPixel.Wall)]
    [InlineData(0x15, 5, ThumbnailPixel.Stair)]
    [InlineData(0x23, 5, ThumbnailPixel.Stair)]
    public void TilesAreClassifiedByTheGamesTileFamilies(int tile, int column, ThumbnailPixel expected) =>
        Assert.Equal(expected, LevelThumbnail.Classify(tile, column));

    [Fact]
    public void EmptyLevelsHaveOnlyEmptyCells()
    {
        var image = LevelThumbnail.Of(Synthetic.EmptyLevel(3));

        Assert.Equal(98, image.Width);
        Assert.All(image.Pixels, p => Assert.True(p is ThumbnailPixel.Empty or ThumbnailPixel.Outside));
    }
}
