using KingsValley1.Extraction.Gameplay;
namespace KingsValley1.Extraction.Tests;
public class KnifeActionTests
{
    private static int[][] Map() => Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
    private static KnifeProfile Profile(bool revised=true) => new(revised,[-5,-2,-1,0,0,1,2,5],new byte[5]);
    [Fact]
    public void PlayerReleasesKnifeBeforeHandsBecomeEmpty()
    {
        var map=Map(); Array.Fill(map[11],0x12);
        var player=new PlayerMotion(map,new MotionProfile(168,[4,2,0],new byte[10]),100,72,null,Profile());
        player.Step(16,HeldTool.Knife); Assert.Equal(4,player.Status);
        for(int i=1;i<=5;i++) player.Step(0,HeldTool.Knife);
        Assert.True(player.KnifeReleased); Assert.False(player.ToolConsumed);
        for(int i=6;i<=21;i++) player.Step(0,HeldTool.Knife);
        Assert.Equal(0,player.Status); Assert.True(player.ToolConsumed);
    }
    [Fact]
    public void ThrowReleasesOnFifthUpdateAndFinishesOnTwentyFirst()
    {
        var action=new KnifeThrowAction(Map(),Profile()); Assert.True(action.TryStart(100,72,2));
        Assert.Equal(8,action.Frame);
        for(int i=1;i<5;i++) { action.Update(); Assert.False(action.Released); }
        action.Update(); Assert.True(action.Released); Assert.Equal(9,action.Frame);
        for(int i=6;i<=21;i++) action.Update(); Assert.True(action.Complete);
    }
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public void RevisedThrowRejectsAdjacentPickaxe(bool revised,bool accepted)
    {
        var map=Map(); map[9][14]=0x80;
        Assert.Equal(accepted,new KnifeThrowAction(map,Profile(revised)).TryStart(100,72,2));
    }
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public void LaterRevisionBlocksThrowWhileAnExitOpens(bool revised,bool accepted)
    {
        Assert.Equal(accepted,new KnifeThrowAction(Map(),Profile(revised)).TryStart(100,72,2,true));
    }
    [Fact]
    public void WallThrowNeedsAlignedPlayerAndEmptyCellAbove()
    {
        var map=Map(); map[9][14]=0x12;
        var action=new KnifeThrowAction(map,Profile()); Assert.True(action.TryStart(100,72,2)); Assert.True(action.FailedLaunch);
        map[8][14]=0x12; Assert.False(new KnifeThrowAction(map,Profile()).TryStart(100,72,2));
    }
    [Fact]
    public void FlightCollidesBouncesFallsAndReturnsToGround()
    {
        var map=Map(); Array.Fill(map[14],0x12); map[9][20]=0x12;
        var flight=new KnifeFlight(map,Profile(),100,72,0,2);
        var states=new HashSet<int>();
        for(int tick=0;tick<400 && flight.Status!=1;tick++) { flight.Step(tick); states.Add(flight.Status); }
        Assert.Contains(5,states); Assert.Contains(6,states); Assert.Contains(7,states); Assert.Contains(8,states); Assert.Equal(1,flight.Status);
        Assert.Equal(0x30,map[flight.Y/8][flight.X/8]);
    }
}
