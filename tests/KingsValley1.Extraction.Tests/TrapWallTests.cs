using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Tests;
public class TrapWallTests
{
 [Fact] public void ExactContactStartsAtTheCeilingAndDropsOnlyAtNativeTimerBoundaries()
 {
  var map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
  map[2][10]=0x13;map[10][10]=0x14;
  var wall=new TrapWallAction(new NativeObject("trapWall",[64,80],new(64,80,0)));
  Assert.False(wall.Step(1,map,79,64,0));Assert.Equal(0,wall.State);
  Assert.True(wall.Step(2,map,80,64,0));Assert.Equal(1,wall.State);Assert.Equal(20,wall.Y);Assert.True(wall.ResetTimer);
  Assert.Equal(0x13,map[2][10]);
  Assert.False(wall.Step(31,map,0,0,0));Assert.Equal(20,wall.Y);
  Assert.True(wall.Step(32,map,0,0,0));Assert.Equal(24,wall.Y);Assert.Equal(0x1A,map[3][10]);
  Assert.True(wall.Step(64,map,80,28,0));Assert.Equal(28,wall.Y);Assert.Equal(0x19,map[3][10]);Assert.True(wall.KilledPlayer);
 }
}
