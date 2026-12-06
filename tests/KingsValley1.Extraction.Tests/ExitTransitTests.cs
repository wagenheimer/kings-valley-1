using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Tests;
public class ExitTransitTests
{
    private static ExitDoor Door()=>new(new NativeDoor(3,true,[72,120,36],new(72,120,0),2,4),new([new byte[15],new byte[15],new byte[15]],new(8,16,3,5),new(1,2,4,6)));
    [Fact]
    public void StairMovementUsesNativeFractionAndAlternateFourCallGate()
    {
        var transit=new ExitTransit(Door(),120,72,0);
        transit.Step(1,false);Assert.Equal(120,transit.X);
        transit.Step(4,false);Assert.Equal(121,transit.X);Assert.Equal(224,transit.Fraction);Assert.Equal(71,transit.Y);
        for(int tick=8;tick<=20;tick+=4)transit.Step(tick,false);
        Assert.False(transit.Visible);Assert.False(transit.Walking);Assert.Equal(32,transit.TimerReset);
        Assert.Equal(TransitAction.None,transit.Step(21,true));
        Assert.Equal(TransitAction.Bonus,transit.Step(22,true));
        for(int tick=0;tick<111;tick++)Assert.Equal(TransitAction.None,transit.Step(tick,true));
        Assert.Equal(TransitAction.Depart,transit.Step(111,true));
    }
    [Fact]
    public void EntryEndsAtMeasuredPostEntryPositionAndWaitsFortyCalls()
    {
        var transit=new ExitTransit(Door(),128,64,0,incoming:true);
        for(int tick=4;tick<=32;tick+=4)transit.Step(tick,false);
        Assert.Equal(113,transit.X);Assert.Equal(72,transit.Y);Assert.True(transit.Visible);
        Assert.Equal(TransitAction.None,transit.Step(33,true));
        for(int tick=0;tick<39;tick++)Assert.Equal(TransitAction.None,transit.Step(tick,true));
        Assert.Equal(TransitAction.Arrived,transit.Step(39,true));
    }

    [Fact]
    public void RetryEntryWaitsBeforeTheStairsLikeNativeInitStage()
    {
        // After a lost life native StartGame waits in substate 1 before Vick moves down the stairs.
        var delayed=new ExitTransit(Door(),128,64,0,incoming:true,delay:15);
        var direct=new ExitTransit(Door(),128,64,0,incoming:true);
        for(int call=0;call<15;call++)
        {
            Assert.True(delayed.Walking);
            Assert.Equal(TransitAction.None,delayed.Step(call,false));
            Assert.Equal((128,64),(delayed.X,delayed.Y));
        }
        for(int tick=4;tick<=32;tick+=4){delayed.Step(tick,false);direct.Step(tick,false);}
        Assert.Equal((direct.X,direct.Y),(delayed.X,delayed.Y));
    }
}
