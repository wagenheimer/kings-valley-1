using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Tests;

public class ItemCollectionTests
{
    [Fact]
    public void CompletionClearsTheWholeRotatingDoorWithoutTouchingAdjacentWalls()
    {
        int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
        for(int y=10;y<14;y++) { map[y][9]=0x12;map[y][10]=0x50;map[y][11]=0x51;map[y][12]=0x12; }
        var items=new ItemCollection([new NativeObject("rotatingDoor",[4,80,80],new(80,80,0))],map,map,new PickupRules(5,17,1,9));
        items.RemoveRotatingDoors();
        for(int y=10;y<14;y++) { Assert.Equal(0,items.Map[y][10]);Assert.Equal(1,items.Map[y][11]);Assert.Equal(0x12,items.Map[y][9]);Assert.Equal(0x12,items.Map[y][12]); }
    }
    [Fact]
    public void RevisitingCompletedPyramidSeedsRemovedGemsWithoutScoreOrSound()
    {
        var items=Collection(new NativeObject("gem",[0x50,80,80],new(80,80,0)));
        items.RestoreScore(4000);var sounds=new List<int>();items.SoundRequested+=sounds.Add;
        items.SeedCompletedGems();items.AfterMotion(80,80,0);
        Assert.Equal(4000,items.Score);Assert.Equal(1,items.GemsCollected);
        Assert.Equal(3,items.State(0));Assert.Empty(sounds);
    }
    [Fact]
    public void GemRequestsNativeSoundAtContactOnlyOnceBeforeDeferredRemoval()
    {
        var items = Collection(new NativeObject("gem", [0x50,80,80], new(80,80,0)));
        var sounds = new List<int>(); items.SoundRequested += sounds.Add;
        items.AfterMotion(80,80,1); Assert.Empty(sounds);
        items.AfterMotion(80,80,0); Assert.Equal(new[] { 9 }, sounds);
        Assert.Equal(0,items.GemsCollected);
        items.AfterMotion(80,80,0); items.BeginUpdate(); items.AfterMotion(80,80,0);
        Assert.Equal(new[] { 9 }, sounds);
    }

    [Fact]
    public void ToolSoundRequiresAcceptedPickupAndCanRepeatOnKnifeRecovery()
    {
        var items = Collection(new NativeObject("knife", [80,80], new(80,80,0)),new NativeObject("pickaxe", [80,80], new(80,80,0)));
        var sounds = new List<int>(); items.SoundRequested += sounds.Add;
        items.AfterMotion(80,80,0); items.AfterMotion(80,80,0);
        Assert.Equal(new[] { 4 }, sounds);
        items.ConsumeHeldTool(); items.ReturnKnife(0,120,96,0);
        items.AfterMotion(120,96,0);
        Assert.Equal(new[] { 4,4 }, sounds);
    }
    private static ItemCollection Collection(params NativeObject[] objects)
    {
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        return new(objects, map, map, new PickupRules(5, 17, 1, 9));
    }
    [Fact]
    public void LandedKnifeCanBeRecoveredAtItsNewPositionWithoutChangingStageSource()
    {
        var source=new NativeObject("knife",[80,80],new(80,80,0)); var original=new[] { source }; var items=Collection(original);
        items.AfterMotion(80,80,0); Assert.Equal(0,items.HeldKnifeIndex);
        items.ConsumeHeldTool(); items.ReturnKnife(0,120,96,0x21);
        items.AfterMotion(80,80,0); Assert.Equal(HeldTool.None,items.Held);
        items.AfterMotion(120,96,0); Assert.Equal(HeldTool.Knife,items.Held); Assert.Equal(0x21,items.Map[12][15]);
        Assert.Equal(new NativePosition(80,80,0),original[0].Position);
    }
    [Fact]
    public void GemScoresOnceAndDisappearsOnTheFollowingUpdate()
    {
        var items = Collection(new NativeObject("gem", [0x50, 80, 80], new(80, 80, 0)));
        items.AfterMotion(80, 80, 0);
        Assert.Equal(500, items.Score); Assert.Equal(0, items.GemsCollected); Assert.Empty(items.Removed);
        items.BeginUpdate();
        Assert.Equal(1, items.GemsCollected); Assert.Contains(0, items.Removed);
        items.AfterMotion(80, 80, 0); items.BeginUpdate(); Assert.Equal(500, items.Score);
    }
    [Theory]
    [InlineData(68, 72, true)]
    [InlineData(67, 72, false)]
    [InlineData(84, 80, true)]
    [InlineData(85, 80, false)]
    [InlineData(80, 81, false)]
    public void HonorsNativeContactEdges(int x, int y, bool collected)
    {
        var items = Collection(new NativeObject("gem", [0x50, 80, 80], new(80, 80, 0)));
        items.AfterMotion(x, y, 0);
        Assert.Equal(collected ? 500 : 0, items.Score);
    }
    [Fact]
    public void SameRoomAndEmptyHandsAreRequiredForTools()
    {
        var items = Collection(new NativeObject("knife", [80, 80], new(80, 80, 0)), new NativeObject("pickaxe", [80, 80], new(80, 80, 0)));
        items.AfterMotion(80, 80, 1); Assert.Equal(HeldTool.None, items.Held);
        items.AfterMotion(80, 80, 0); Assert.Equal(HeldTool.Knife, items.Held);
        Assert.Contains(0, items.Removed); Assert.DoesNotContain(1, items.Removed);
    }

    [Fact]
    public void RemovingGemRefreshesAnOverlappingKnifeBackground()
    {
        var gem = new NativeObject("gem", [0x50,80,80], new(80,80,0));
        var knife = new NativeObject("knife", [80,72], new(80,72,0));
        int[][] map = Enumerable.Range(0,24).Select(_ => new int[96]).ToArray();
        int[][] before = Enumerable.Range(0,24).Select(_ => new int[96]).ToArray();
        map[10][9] = 0x30; before[10][9] = 0x41;
        var items = new ItemCollection([gem,knife], map, before, new PickupRules(5,17,1,9));
        items.AfterMotion(80,80,0); items.BeginUpdate();
        Assert.Equal(0x30, items.Map[10][9]);
        items.AfterMotion(72,80,0);
        Assert.Equal(0, items.Map[10][9]); Assert.Equal(HeldTool.Knife, items.Held);
    }
}
