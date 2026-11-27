using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Tests;

public class NativeStageTests
{
    private static byte[] Image()
    {
        byte[] rom = new byte[16384];
        byte[] data = [0x00, 0x30, 0xFF, 0xFF, 0xFF, 0xFF, 0, 1, 0x50, 0x48, 0x31, 0, 0, 0, 0, 0];
        data.CopyTo(rom, 0x100);
        rom[0x200] = 0x80;
        return rom;
    }

    [Fact]
    public void DecodesTerrainBitsAndKeepsGemSeparate()
    {
        var stage = NativeStageDecoder.Decode(Image(), 0x4100, 0x4110, [0x4200, 0x4200, 0x4200, 0x4200]);
        Assert.Equal(32, stage.Width);
        Assert.Equal(22, stage.Terrain.Length);
        Assert.Equal(0x12, stage.Terrain[0][0]);
        Assert.Equal(0, stage.Terrain[0][1]);
        Assert.Equal(0x12, stage.Terrain[0][16]);
        var gem = Assert.Single(stage.Objects);
        Assert.Equal("gem", gem.Kind);
        Assert.Equal(0x48, gem.Position.Y);
        Assert.Equal(0x30, gem.Position.X);
        Assert.Equal(1, gem.Position.Room);
        Assert.Equal(new int[] { 0x50, 0x48, 0x31 }, gem.RawBytes);
    }

    [Fact]
    public void RejectsObjectCountThatCrossesStageBoundary()
    {
        byte[] rom = Image(); rom[0x107] = 255;
        Assert.Throws<InvalidDataException>(() => NativeStageDecoder.Decode(rom, 0x4100, 0x4110, [0x4200, 0x4200, 0x4200, 0x4200]));
    }

    [Fact]
    public void RejectsUnterminatedHalfMapList()
    {
        byte[] rom = Image(); Array.Clear(rom, 0x100, 4);
        Assert.Throws<InvalidDataException>(() => NativeStageDecoder.Decode(rom, 0x4100, 0x4110, [0x4200, 0x4200, 0x4200, 0x4200]));
    }

    [Fact]
    public void RejectsHalfMapPointerOutsideCartridge()
    {
        Assert.Throws<InvalidDataException>(() => NativeStageDecoder.Decode(Image(), 0x4100, 0x4110, [0x3FFF, 0x4200, 0x4200, 0x4200]));
    }

    [Fact]
    public void UsesDifferentRoomBitsForRotatingDoorsAndStairs()
    {
        byte[] rom = Image();
        byte[] data = [0, 0x30, 255, 255, 255, 255, 0, 0, 0, 0, 1, 2, 40, 0x2D, 0, 1, 80, 0x2B];
        data.CopyTo(rom, 0x100);
        var stage = NativeStageDecoder.Decode(rom, 0x4100, 0x4112, [0x4200, 0x4200, 0x4200, 0x4200]);
        var door = Assert.Single(stage.Objects, o => o.Kind == "rotatingDoor");
        Assert.Equal(new NativePosition(40, 40, 1), door.Position);
        var stair = Assert.Single(stage.Objects, o => o.Kind == "stair");
        Assert.Equal(new NativePosition(80, 40, 1), stair.Position);
    }

    [Fact]
    public void PreservesDoorSlotAndDestinationWithoutAddingItToTerrain()
    {
        byte[] rom = Image();
        byte[] data = [0, 0x30, 32, 0x49, 0xA4, 255, 255, 255, 0, 0, 0, 0, 0, 0, 0];
        data.CopyTo(rom, 0x100);
        var stage = NativeStageDecoder.Decode(rom, 0x4100, 0x410F, [0x4200, 0x4200, 0x4200, 0x4200]);
        Assert.Equal(4, stage.Doors.Length);
        Assert.Equal(10, stage.Doors[0].DestinationPyramid);
        Assert.Equal(4, stage.Doors[0].Direction);
        Assert.Equal(new NativePosition(32, 72, 1), stage.Doors[0].Position);
        Assert.False(stage.Doors[1].Exists);
        Assert.Empty(stage.Objects);
    }

    [Fact]
    public void DoesNotGuessAProfileForUnrecognizedBytes()
    {
        Assert.Throws<InvalidDataException>(() => NativeStageExtractor.Extract(Image()));
    }
}
