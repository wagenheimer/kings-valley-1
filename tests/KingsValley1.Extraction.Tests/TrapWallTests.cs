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

 private static int[][] Column(params (int Row,int Id)[] cells)
 {
  var map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
  foreach(var (row,id) in cells) map[row][10]=id;
  return map;
 }
 private static TrapWallAction Started(int[][] map,TrapWallRules rules)
 {
  var wall=new TrapWallAction(new NativeObject("trapWall",[64,80],new(64,80,0)),rules);
  Assert.True(wall.Step(1,map,80,64,0));
  return wall;
 }

 [Fact] public void RevisedCartridgeStartsBelowTheCeilingWithoutTouchingTheTimer()
 {
  // VERSION2 trampaOrigen2 subtracts the full distance and no longer clears the timer.
  var wall=Started(Column((2,0x13)),TrapWallRules.CartridgeRevised);
  Assert.Equal((1,16,false),(wall.State,wall.Y,wall.ResetTimer));
 }

 [Fact] public void FirstCartridgeStartsFourPixelsLowerAndClearsTheTimer()
 {
  var wall=Started(Column((2,0x13)),TrapWallRules.CartridgeFirst);
  Assert.Equal((1,20,true),(wall.State,wall.Y,wall.ResetTimer));
 }

 private static void DropTo(TrapWallAction wall,int[][] map,int y)
 {
  for(int tick=32;wall.Y<y && tick<32*64;tick+=32) wall.Step(tick,map,0,0,0);
  Assert.Equal(y,wall.Y);
 }

 [Fact] public void RevisedCartridgeWaitsAboveAnObjectAndEndsOnMapIdOne()
 {
  // Vick's trigger is at row 8; the wall starts at Y 16 and drops past it. An object (2xh) in row 9 holds the
  // wall at Y 68; map ID 1 in row 9 ends it there.
  var map=Column((2,0x13),(9,0x21));var held=Started(map,TrapWallRules.CartridgeRevised);
  DropTo(held,map,68);
  Assert.False(held.Step(32*64,map,0,0,0));Assert.Equal((1,68),(held.State,held.Y));Assert.Equal(0x21,map[9][10]);
  map=Column((2,0x13),(9,1));var ended=Started(map,TrapWallRules.CartridgeRevised);
  DropTo(ended,map,68);
  Assert.True(ended.Step(32*64,map,0,0,0));Assert.Equal((2,72),(ended.State,ended.Y));Assert.Equal(0x13,map[9][10]);
 }

 [Fact] public void FirstCartridgeWallPassesThroughAnObject()
 {
  // trampaChoca's stray inc hl lowers the X fraction: Y keeps advancing and the next half brick covers the object.
  var map=Column((2,0x13),(9,0x21));var wall=Started(map,TrapWallRules.CartridgeFirst);
  DropTo(wall,map,68);
  Assert.False(wall.Step(32*64,map,0,0,0));Assert.Equal(72,wall.Y);Assert.Equal(0x21,map[9][10]);
  Assert.True(wall.Step(32*65,map,0,0,0));Assert.Equal(76,wall.Y);Assert.Equal(0x19,map[9][10]);
 }
}
