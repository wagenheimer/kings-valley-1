using KingsValley1.Extraction.Gameplay;
namespace KingsValley1.Extraction.Tests;

public class PickaxeActionTests
{
    private static int[][] Floor() { var map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[11],0x12); Array.Fill(map[12],0x12); return map; }
    private static PickaxeProfile Profile(bool revised=true) => new(revised,new byte[19]);
    [Fact]
    public void FloorDigRequestsSoundAtEveryNativeStrikeInsteadOfOnlyAtStart()
    {
        var action=new PickaxeAction(Floor(),Profile());int tick=0;
        var strikes=new List<int>();action.SoundRequested+=id=>{Assert.Equal(5,id);strikes.Add(tick);};
        Assert.True(action.TryStart(100,72,2,0,1));Assert.Empty(strikes);
        for(tick=1;tick<=92;tick++)action.Update();
        Assert.Equal(new[]{20,32,44,56,68,80},strikes);Assert.True(action.Complete);
    }
    [Fact]
    public void SideDigHasNativeInitialSoundAndContinuesThroughTheLastStrike()
    {
        var map=Floor();map[9][12]=map[9][14]=map[10][12]=map[10][14]=0x12;
        var action=new PickaxeAction(map,Profile());int tick=0;
        var strikes=new List<int>();action.SoundRequested+=id=>{Assert.Equal(5,id);strikes.Add(tick);};
        Assert.True(action.TryStart(100,72,2,0,1));
        for(tick=1;tick<=74;tick++)action.Update();
        Assert.Equal(new[]{0,2,14,26,38,50,62},strikes);Assert.True(action.Complete);
    }
    [Fact]
    public void PlayerEntersDiggingAndConsumesToolWhenActionFinishes()
    {
        var player=new PlayerMotion(Floor(),new MotionProfile(168,[4,2,0],new byte[10]),100,72,Profile());
        player.Step(16,HeldTool.Pickaxe); Assert.Equal(5,player.Status);
        for(int i=1;i<=92;i++) player.Step(0,HeldTool.Pickaxe);
        Assert.Equal(0,player.Status); Assert.True(player.ToolConsumed);
        player.Step(0); Assert.False(player.ToolConsumed);
    }
    [Theory]
    [InlineData(true,1)]
    [InlineData(false,0)]
    public void RemovesTwoRowsAtNativeStrikeUpdatesAndConsumesAction(bool revised,int empty)
    {
        var map=Floor(); var action=new PickaxeAction(map,Profile(revised));
        Assert.True(action.TryStart(100,72,2,0,1));
        Assert.Equal(116,action.HoleX); Assert.Equal(88,action.HoleY);
        for(int step=1;step<44;step++) action.Update();
        Assert.Equal(0x12,map[11][14]); action.Update(); Assert.Equal(empty,map[11][14]);
        for(int step=45;step<=80;step++) action.Update();
        Assert.Equal(empty,map[12][14]); Assert.False(action.Complete);
        for(int step=81;step<=92;step++) action.Update();
        Assert.True(action.Complete); Assert.Equal(1,action.Frame); Assert.Empty(action.VisualTiles);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RightDigOffsetIsSixteenInBothRevisions(bool revised)
    {
        var action=new PickaxeAction(Floor(),Profile(revised));
        Assert.True(action.TryStart(101,72,2,0,1)); Assert.Equal(117,action.HoleX);
    }
    [Fact]
    public void RejectsObjectAboveAndDoorBelowTarget()
    {
        var map=Floor(); map[10][14]=0x30;
        Assert.False(new PickaxeAction(map,Profile()).TryStart(100,72,2,0,1));
        map[10][14]=0; map[12][14]=0x51;
        Assert.False(new PickaxeAction(map,Profile()).TryStart(100,72,2,0,1));
    }
    [Theory]
    [InlineData(true,true)]
    [InlineData(false,false)]
    public void OnlyRevisedProfileAcceptsTrapBrick(bool revised,bool accepted)
    {
        var map=Floor(); map[11][14]=0x19;
        Assert.Equal(accepted,new PickaxeAction(map,Profile(revised)).TryStart(100,72,2,0,1));
    }
    [Fact]
    public void TrappedPlayerDigsSideWallInsteadOfFloor()
    {
        var map=Floor(); map[9][12]=map[10][12]=map[9][14]=map[10][14]=0x12;
        var action=new PickaxeAction(map,Profile());
        Assert.True(action.TryStart(100,72,2,0,1));
        Assert.Equal(72,action.HoleY); Assert.Equal(116,action.HoleX); Assert.Equal(2,action.Wait);
    }
}
