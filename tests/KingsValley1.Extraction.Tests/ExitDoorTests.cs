using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Tests;
public class ExitDoorTests
{
    private static ExitDoor Door()=>new(new NativeDoor(3,true,[72,120,36],new(72,120,0),2,4),new([new byte[15],new byte[15],new byte[15]],new(8,16,3,5),new(1,2,4,6)));
    [Fact]
    public void RevealsOnlyAfterAllGemsAndWaitsForTheNextNativeCallToDraw()
    {
        var door=Door();door.Step(0,false,0,0,0,0);Assert.Equal(-1,door.Frame);
        door.Step(1,true,0,0,0,0);Assert.Equal(0x10,door.Status);Assert.Equal(-1,door.Frame);
        door.Step(2,true,0,0,0,0);Assert.Equal(0x20,door.Status);Assert.Equal(0,door.Frame);
    }
    [Fact]
    public void LeverRequiresJumpAndSameRoomThenUsesNativeTimerBoundaries()
    {
        var door=Door();door.Step(0,true,0,0,0,0);door.Step(1,true,0,0,0,0);
        door.Step(2,true,104,64,0,0);Assert.Equal(0x20,door.Status);
        door.Step(3,true,104,64,1,1);Assert.Equal(0x20,door.Status);
        door.Step(4,true,104,64,0,1);Assert.Equal(0x31,door.Status);Assert.Equal(20,door.TimerReset);
        door.Step(31,true,0,0,0,0);Assert.Equal(0,door.Frame);
        door.Step(32,true,0,0,0,0);Assert.Equal(1,door.Frame);Assert.Equal(13,door.Sound);
        door.Step(64,true,0,0,0,0);Assert.Equal(2,door.Frame);
        door.Step(96,true,0,0,0,0);Assert.Equal(0x44,door.Status);
        door.Step(97,true,120,72,0,0);Assert.True(door.Entered);Assert.Equal(0x50,door.Status);
        Assert.Equal(2,door.Door.DestinationPyramid);Assert.Equal(4,door.Door.Direction);
    }
}
