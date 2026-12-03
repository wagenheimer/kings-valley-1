using KingsValley1.Extraction.Disks;
using Wagenheimer.MsxAudio.Extraction;
namespace KingsValley1.Bootstrap;

/// <summary>Isolated disk-program runner. File reads receive the extracted metadata in RAM; original graphics routines remain unchanged.</summary>
public static class ExpandedDiskMachine
{
 public static MiniMsx Create(ExpandedDisk disk)
 {
  var m=new MiniMsx(new byte[16384]) { CapturePsg=false,CaptureScc=false };
  m.WritePort(0xA8,0xFC);
  for(int a=0x8000;a<=0xCED7;a++)m.Write((ushort)a,disk.Program[a]);
  // Adapt native file-byte and file-block helpers to a RAM buffer for bounded isolated calls.
  m.Write(0x96AA,0x7E);m.Write(0x96AB,0xC9);
  m.Write(0x96CD,0xED);m.Write(0x96CE,0xB0);m.Write(0x96CF,0xC9);
  m.CallRoutine(0x878C,maxInstructions:500000);
  PrepareGameplayVideo(m);
  m.CallRoutine(0x86C0,maxInstructions:500000);
  m.CallRoutine(0x9BA8,maxInstructions:500000);
  return m;
 }
 public static void PrepareGameplayVideo(MiniMsx machine)
 {
  // Native gameplay setup at $8207 calls $8466, replacing boot R7=$E4 with R7=$E0.
  machine.CallRoutine(0x8466);
  if(machine.VdpRegisters[7]!=machine.Memory(0x8467) || (machine.VdpRegisters[7]&15)!=0)
   throw new InvalidDataException("Expanded gameplay did not establish its native black backdrop.");
 }
 public static void PrepareMapVideo(MiniMsx machine)
 {
  // Native boot setup $8499 initializes the solid white tile (01) used by the parchment/Nile map,
  // and $85EC draws the top SCORE/HI/REST HUD row preserved by $BBFC.
  machine.CallRoutine(0x8499,maxInstructions:500000);
  machine.Write(0xD850,4);
  machine.CallRoutine(0x85EC,maxInstructions:500000);
 }
 public static void Setup(MiniMsx m,ExpandedStage stage)
 {
  for(int a=0xCF00;a<0xDD00;a++)m.Write((ushort)a,0);
  m.CallRoutine(0xBB77);
  for(int room=0;room<stage.RoomCount;room++)
   for(int y=0;y<23;y++)for(int x=0;x<32;x++)m.Write((ushort)(0xCF00+y*96+room*32+x),stage.Terrain[room*736+y*32+x]);
  for(int i=0;i<stage.Metadata.Length;i++)m.Write((ushort)(0x4000+i),stage.Metadata[i]);
  m.Write(0xD855,(byte)stage.Number);m.Write(0xD854,(byte)stage.Number);m.Write(0xD856,4);m.Write(0xD803,1);
  m.CallRoutine(0xAA55,maxInstructions:500000);
  m.CallRoutine(0xB9D9,de:0x4003,maxInstructions:500000);
  m.Write(0xD850,4);m.CallRoutine(0x85EC,maxInstructions:500000);
 }
}
