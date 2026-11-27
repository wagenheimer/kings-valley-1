using KingsValley1.Extraction.Stages;
using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Extraction.Tests;

public class RoomAssemblyTests
{
    private static NativeStage Stage(params NativeObject[] objects)
    {
        int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[32]).ToArray();
        terrain[1][2] = 0x12; terrain[1][3] = 0x12;
        return new(0, 0, 32, [0, 0x30], terrain, [], objects);
    }

    [Fact]
    public void CollectingGemRestoresOriginalBackgroundWithoutGhosts()
    {
        var stage = Stage(new NativeObject("gem", [0x50, 16, 32], new(16, 32, 0)));
        stage.Terrain[2][4] = 0x12;
        var assembly = NativeRoomAssembler.Assemble(stage);
        Assert.Equal(0x45, assembly.Compose()[2][4]);
        Assert.Equal(0x40, assembly.Compose()[1][4]);
        Assert.Equal(0x12, assembly.Background[2][4]);
        var collected = assembly.Compose(new HashSet<int> { 0 });
        Assert.Equal(0x12, collected[2][4]);
        Assert.Equal(0, collected[1][4]);
        Assert.Equal(0x12, stage.Terrain[2][4]);
    }

    [Fact]
    public void BuildsStairsUntilNativeSolidEndpoint()
    {
        var assembly = NativeRoomAssembler.Assemble(Stage(new NativeObject("stair", [24, 32], new(24, 32, 0))));
        Assert.Equal(0x20, assembly.Background[3][4]);
        Assert.Equal(0x21, assembly.Background[3][5]);
        Assert.Equal(0x20, assembly.Background[2][3]);
        Assert.Equal(0x15, assembly.Background[1][2]);
        Assert.Equal(0x16, assembly.Background[1][3]);
    }

    [Fact]
    public void RejectsStairThatNeverReachesAValidEndpoint()
    {
        Assert.Throws<InvalidDataException>(() => NativeRoomAssembler.Assemble(Stage(new NativeObject("stair", [0, 0], new(0, 0, 0)))));
    }

    [Fact]
    public void ActorRecordsNeverPaintBackgroundTiles()
    {
        var assembly = NativeRoomAssembler.Assemble(Stage(new NativeObject("mummy", [24, 32, 2], new(24, 32, 0))));
        Assert.Equal(0, assembly.Compose()[3][4]);
        Assert.Empty(assembly.Layers);
    }

    [Fact]
    public void GroundedKnifeIsOptionalAndRestoresTheStairUnderIt()
    {
        var stage = Stage(
            new NativeObject("stair", [24, 32], new(24, 32, 0)),
            new NativeObject("knife", [24, 40], new(24, 40, 0)));
        var setupOnly = NativeRoomAssembler.Assemble(stage);
        Assert.Equal(0x21, setupOnly.Compose()[3][5]);
        var initialized = NativeRoomAssembler.Assemble(stage, initializeKnives: true);
        Assert.Equal(0x31, initialized.Compose()[3][5]);
        Assert.Equal(0x21, initialized.Compose(new HashSet<int> { 1 })[3][5]);
    }
}
