using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Tests;

public class StairMotionTests
{
    private static int[][] Stair()
    {
        int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[32]).ToArray();
        Array.Fill(terrain[15], 0x12);
        for (int x = 11; x < 22; x++) terrain[7][x] = 0x12;
        var stage = new NativeStage(0, 0, 32, [0, 0x30], terrain, [], [new("stair", [112, 33], new(112, 32, 0))]);
        return NativeRoomAssembler.Assemble(stage).Compose();
    }
    [Fact]
    public void AcquiresAscendingStairThenMovesOnAlternateTicks()
    {
        var player = new PlayerMotion(Stair(), new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 28, 104);
        player.Step(9);
        Assert.Equal(3, player.Status); Assert.Equal(100, player.Y);
        player.Step(8); Assert.Equal(28, player.X);
        player.Step(8); Assert.Equal(29, player.X); Assert.Equal(99, player.Y);
    }
    [Fact]
    public void ExitsAscendingStairAtTheNativePlatformEndpoint()
    {
        var player = new PlayerMotion(Stair(), new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 28, 104);
        player.Step(9);
        for (int i = 0; i < 200 && player.Status == 3; i++) player.Step(8);
        Assert.Equal(0, player.Status); Assert.Equal(40, player.Y); Assert.Equal(88, player.X);
    }
    [Fact]
    public void StartsDescendingAtAlignedEntryAndPausesWithoutHorizontalInput()
    {
        var player = new PlayerMotion(Stair(), new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 84, 40);
        player.Step(6); Assert.Equal(3, player.Status); Assert.Equal(44, player.Y);
        for (int i = 0; i < 10; i++) player.Step(0);
        Assert.Equal(84, player.X); Assert.Equal(44, player.Y);
    }
}
