using KingsValley1.Extraction.Disks;
namespace KingsValley1.Extraction.Tests;
public class ExpandedDiskTests
{
 [Fact] public void GameplayVideoReplacesTheBootBackdropThroughTheNativeRoutine()
 {
  var machine=new Wagenheimer.MsxAudio.Extraction.MiniMsx(new byte[16384]);
  machine.WritePort(0xA8,0xFC);
  byte[] routine=[0x06,0xE0,0x0E,0x07,0xC3,0x47,0x00];
  for(int i=0;i<routine.Length;i++)machine.Write((ushort)(0x8466+i),routine[i]);
  machine.VdpRegisters[7]=0xE4;
  KingsValley1.Bootstrap.ExpandedDiskMachine.PrepareGameplayVideo(machine);
  Assert.Equal(0xE0,machine.VdpRegisters[7]);
  Assert.All(Wagenheimer.MsxGraphics.Video.Tms9918.DecodeScreen2(machine.Vram,machine.VdpRegisters,true),pixel=>Assert.Equal(0,pixel));
 }
 [Fact] public void RejectsUnrecognizedDiskBeforeReadingItsFilesystem()=>Assert.Throws<InvalidDataException>(()=>ExpandedDisk.Open(new byte[737280]));
 [Fact] public void StageBankUsesStrictMonotonicBoundaries()
 {
  var b=new byte[242+31+736]; b[0]=(byte)b.Length;b[1]=(byte)(b.Length>>8);b[2]=242;b[4]=17;b[5]=1;
  // Three room descriptors, four absent five-byte doors, six empty object lists and two trailing flags.
  for(int i=0;i<4;i++)b[245+i*5]=255;
  var stages=ExpandedStageDecoder.DecodeBank(b,1);Assert.Single(stages);Assert.Equal(1,stages[0].RoomCount);Assert.Equal(31,stages[0].Metadata.Length);
  b[5]=0;Assert.Throws<InvalidDataException>(()=>ExpandedStageDecoder.DecodeBank(b,1));
 }
 [Fact] public void RejectsTruncatedTerrainAndOversizedObjectLists()
 {
  var b=new byte[242+31+735]; b[0]=(byte)(b.Length&255);b[1]=(byte)(b.Length>>8);b[2]=242;b[4]=17;b[5]=1;
  Assert.Throws<InvalidDataException>(()=>ExpandedStageDecoder.DecodeBank(b,1));
 }
 [Fact] public void ThirdRoomItemCollectionKeepsTheRoomIdentity()
 {
  int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
  var item=new KingsValley1.Extraction.Stages.NativeObject("gem",[0x31,80,40],new(80,40,2));
  var collection=new KingsValley1.Extraction.Gameplay.ItemCollection([item],map,map,new(8,16,8,16));
  collection.AfterMotion(40,80,0);collection.BeginUpdate();Assert.Equal(0,collection.GemsCollected);
  collection.AfterMotion(40,80,2);collection.BeginUpdate();Assert.Equal(1,collection.GemsCollected);Assert.Equal(500,collection.Score);
 }
}
