using KingsValley1.Extraction.Gameplay;
namespace KingsValley1.Extraction.Tests;
public class MummyActorTests
{
    private static int[][] Floor() { var map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[11],0x12); return map; }
    private static MummyProfile Profile()=>new([0x5F,0x59,0xA4,0xA8,0xBA],[3,3,0,0,3],[3,0,1,0,3],new byte[11],[4,2,2,2,1,1,2,0,1,1,0,0],new(8,24,8,24),true);
    [Fact]
    public void HitAlignsLogicWithoutMovingThePreviouslySubmittedSpriteEarly()
    {
        var actor=new MummyActor(Floor(),Profile(),100,75,0,status:7,timer:3,control:8,frame:2);
        actor.Step(1,200,75,0); Assert.Equal(75,actor.SpriteY);
        Assert.True(actor.TryKnifeHit(100,75)); Assert.Equal(72,actor.Y); Assert.Equal(75,actor.SpriteY);
        actor.Step(2,200,75,0); Assert.Equal(72,actor.SpriteY);
    }
    [Fact]
    public void FlyingKnifeHitsAnActiveMummyAndEntersCollisionState()
    {
        var map=Floor(); var actor=new MummyActor(map,Profile(),128,72,0,status:7,timer:5,control:8,frame:2);
        var flight=new KnifeFlight(map,new KnifeProfile(true,[-5,-2,-1,0,0,1,2,5],new byte[5]),100,72,0,2);
        int hits=0;
        for(int tick=0;tick<20 && flight.Status!=6;tick++) flight.Step(tick,(x,y)=> { if(!actor.TryKnifeHit(x,y)) return false; hits++; return true; });
        Assert.Equal(1,hits); Assert.Equal(6,actor.Status); Assert.Equal(6,flight.Status); Assert.Empty(flight.VisualTiles);
    }
    [Fact]
    public void SearchStopsAtTheFirstEmptyDropInsteadOfScanningBeyondIt()
    {
        var map=Floor(); map[11][11]=map[11][10]=0;
        var actor=new MummyActor(map,Profile(),100,72,0,status:7,timer:0,control:4,frame:2);
        actor.Step(1,200,112,0); Assert.Equal(4,actor.Control);
    }
    [Fact]
    public void StartsHiddenThenUsesNativeSpawnDelay()
    {
        var actor=new MummyActor(Floor(),Profile(),100,72,0);
        for(int tick=0;tick<30;tick++) actor.Step(tick,200,72,0);
        Assert.Equal(4,actor.Status); Assert.False(actor.Visible);
        actor.Step(30,200,72,0); Assert.Equal(5,actor.Status); Assert.Equal(130,actor.Timer);
        for(int tick=31;tick<=160;tick++) actor.Step(tick,200,72,0);
        Assert.Equal(0,actor.Status); Assert.Equal(2,actor.Frame);
    }
    [Theory]
    [InlineData(-8,0,false)]
    [InlineData(-7,0,true)]
    [InlineData(16,0,true)]
    [InlineData(17,0,false)]
    [InlineData(0,-8,false)]
    [InlineData(0,-7,true)]
    [InlineData(0,16,true)]
    [InlineData(0,17,false)]
    public void KnifeUsesNativeCarryBounds(int dx,int dy,bool hit)
    {
        var actor=new MummyActor(Floor(),Profile(),100,75,0,status:7,timer:5,control:8,frame:2);
        Assert.Equal(hit,actor.TryKnifeHit(100+dx,75+dy));
        if(hit) { Assert.Equal(6,actor.Status); Assert.Equal(72,actor.Y); Assert.Equal(34,actor.Timer); Assert.False(actor.TryKnifeHit(100,72)); }
    }
    [Fact]
    public void HitFlashesAndReturnsToLimboBeforeRespawn()
    {
        var actor=new MummyActor(Floor(),Profile(),100,72,0,status:0,timer:5,control:8,frame:2);
        Assert.True(actor.TryKnifeHit(100,72)); actor.Step(0,200,72,0); actor.Step(1,200,72,0); Assert.Equal(10,actor.Frame);
        for(int tick=2;tick<34;tick++) actor.Step(tick,200,72,0);
        Assert.Equal(4,actor.Status); Assert.Equal(128,actor.Timer); Assert.False(actor.Visible);
    }
}
