using KingsValley1.Extraction.Gameplay;

namespace KingsValley1.Extraction.Tests;

public class PlayerMotionTests
{
    private static int[][] Floor()
    {
        var map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        Array.Fill(map[11], 0x12); return map;
    }
    [Fact]
    public void CarriesFractionalWalkingPositionAndStopsAtWall()
    {
        var map = Floor(); map[9][10] = map[10][10] = 0x12;
        var player = new PlayerMotion(map, new MotionProfile(168, [4, 2, 1, 0], [0, 0, 0]), 60, 72);
        for (int i = 0; i < 90; i++) player.Step(8);
        Assert.Equal(68, player.X); Assert.Equal(72, player.Y);
        Assert.Equal(0, player.Status);
    }
    [Fact]
    public void JumpRequiresRisingEdgeAndReturnsToFloor()
    {
        var player = new PlayerMotion(Floor(), new MotionProfile(168, [4, 2, 1, 0], [0, 0, 0]), 100, 72);
        player.Step(16); Assert.Equal(1, player.Status);
        player.Step(16); Assert.Equal(68, player.Y);
        for (int i = 0; i < 50; i++) player.Step(16);
        Assert.Equal(72, player.Y); Assert.Equal(0, player.Status);
    }

    [Fact]
    public void UpAndJumpUsesNativeForwardClearanceInsteadOfVerticalOnlyRules()
    {
        var map = Floor(); map[9][12] = map[7][12] = 0x12;
        var player = new PlayerMotion(map, new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 100, 72);
        player.Step(17);
        Assert.Equal(0, player.Status); Assert.Equal(72, player.Y);
    }

    [Fact]
    public void HoldingToolDoesNotStartAnEmptyHandsJump()
    {
        var player = new PlayerMotion(Floor(), new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 100, 72);
        player.Step(16, HeldTool.Knife);
        Assert.Equal(0, player.Status); Assert.Equal(72, player.Y);
    }
}
