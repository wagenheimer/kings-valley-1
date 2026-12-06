using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Rooms;
using Wagenheimer.MsxGraphics.Video;
namespace KingsValley1.Bootstrap;
public static class ExpandedContentExtractor
{
 public static void Extract(byte[] image,string output,Action<string>? log=null)
 {
  var disk=ExpandedDisk.Open(image);var profiles=new ExpandedProfiles(disk);var inventory=profiles.Inventory;
  var m=ExpandedDiskMachine.Create(disk);string rooms=Path.Combine(output,"Rooms");Directory.CreateDirectory(rooms);
  var results=new List<object>();int failures=0;
  for(int i=0;i<disk.Stages.Length;i++)
  {
   var source=disk.Stages[i];log?.Invoke($"Extracting expanded pyramid {source.Number} of 60.");ExpandedDiskMachine.Setup(m,source);
   var assembly=NativeRoomAssembler.Assemble(inventory.Stages[i]);var map=assembly.Compose();int differences=0;
   for(int y=0;y<23;y++)for(int x=0;x<source.RoomCount*32;x++)if(m.Memory((ushort)(0xCF00+y*96+x))!=map[y][x])differences++;
   if(i==0)
   {
    m.Write(0xD856,(byte)(1<<source.Doors.First(d=>d.Exists).Slot));
    m.CallRoutine(0xB23A,maxInstructions:500000);m.CallRoutine(0x9754,maxInstructions:500000);
    int sat=(m.VdpRegisters[5]&127)<<7,patterns=(m.VdpRegisters[6]&7)<<11;
    Write("first-room-native-sat.bin",m.Vram[sat..(sat+128)]);Write("first-room-native-sprite-patterns.bin",m.Vram[patterns..(patterns+2048)]);
    Write("first-room-native-sprites.indices.bin",Tms9918.DecodeSprites(m.Vram,m.VdpRegisters));
    // Entry temporarily paints a door; restore the independently decoded map for room comparison.
    ExpandedDiskMachine.Setup(m,source);
   }
   for(int room=0;room<source.RoomCount;room++)
   {
    m.CallRoutine(0xA926,de:(ushort)(0xCF60+room*32),maxInstructions:500000);
    byte[] native=m.Vram[..16384],regs=m.VdpRegisters[..8];
    if(regs[7]!=disk.Program[0x8467])throw new InvalidDataException("Expanded room capture retained a non-gameplay video state.");
    byte[] rebuilt=NativeRoomRenderer.BuildVram(native,regs,map,room,profiles.Tiles);
    int pixels=Tms9918.DecodeScreen2(native,regs,true).Zip(Tms9918.DecodeScreen2(rebuilt,regs,true)).Count(p=>p.First!=p.Second);
    var withKnives=NativeRoomAssembler.Assemble(inventory.Stages[i],true);
    string stem=$"pyramid-{i+1:D2}-room-{room:D2}";
    Write(stem+".vram.bin",NativeRoomRenderer.BuildVram(native,regs,withKnives.Compose(),room,profiles.Tiles));Write(stem+".registers.bin",regs);
    Write(stem+"-clean.vram.bin",NativeRoomRenderer.BuildVram(native,regs,assembly.Background,room,profiles.Tiles));
    File.WriteAllText(Path.Combine(rooms,stem+"-layers.json"),JsonSerializer.Serialize(withKnives.Layers));
    if(differences!=0 || pixels!=0)failures++;
    results.Add(new{Pyramid=i+1,Room=room,MapDifferences=differences,PixelDifferences=pixels,BackdropRegister=regs[7]});
   }
  }
  var files=Directory.GetFiles(rooms).Select(path=>new{File=Path.GetFileName(path),Sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))}).ToArray();
  File.WriteAllText(Path.Combine(rooms,"room-audit.json"),JsonSerializer.Serialize(new{SourceSha1=ExpandedDisk.Sha1,Passed=failures==0,Results=results,Files=files},new JsonSerializerOptions{WriteIndented=true}));
  string presentation=Path.Combine(output,"Presentation");
  Directory.CreateDirectory(presentation);
  ExtractTitleScreens(disk,presentation);
  ExpandedMapExtractor.Extract(disk,presentation,log);
  ExpandedEndingExtractor.Extract(disk,presentation,log);
  File.WriteAllText(Path.Combine(output,"expanded-profile.json"),JsonSerializer.Serialize(new{SourceSha1=ExpandedDisk.Sha1,GraphicsRevision=8,NativeGameplayVideoRoutine=0x8466,GameplayBackdropRegister=disk.Program[0x8467],NativeFontRoutine=0x86C0,NativeHudRoutine=0x85EC}));
  File.WriteAllText(Path.Combine(output,"expanded-stage-inventory.json"),JsonSerializer.Serialize(disk.Stages));
  if(failures!=0)throw new InvalidDataException($"Expanded native room comparisons failed in {failures} rooms.");
  void Write(string name,byte[] bytes)=>File.WriteAllBytes(Path.Combine(rooms,name),bytes);
 }
 private static void ExtractTitleScreens(ExpandedDisk disk,string output)
 {
  var m=new Wagenheimer.MsxAudio.Extraction.MiniMsx(new byte[16384]){CapturePsg=false,CaptureScc=false};
  m.WritePort(0xA8,0xFC);
  for(int a=0x8000;a<=0xCED7;a++)m.Write((ushort)a,disk.Program[a]);
  m.Write(0x96AA,0x7E);m.Write(0x96AB,0xC9);
  m.Write(0x96CD,0xED);m.Write(0x96CE,0xB0);m.Write(0x96CF,0xC9);
  m.CallRoutine(0x878C,maxInstructions:500000);
  m.CallRoutine(0x87A0,maxInstructions:500000);
  m.CallRoutine(0x8499,maxInstructions:500000);
  for(int i=0;i<14;i++)m.CallRoutine(0x8A9B,maxInstructions:500000);
  File.WriteAllBytes(Path.Combine(output,"konami-logo.vram.bin"),m.Vram[..16384]);
  File.WriteAllBytes(Path.Combine(output,"konami-logo.registers.bin"),m.VdpRegisters[..8]);
  m.CallRoutine(0x8692,maxInstructions:500000);
  m.CallRoutine(0x8466,maxInstructions:500000);
  m.CallRoutine(0x8584,maxInstructions:500000);
  File.WriteAllBytes(Path.Combine(output,"title.vram.bin"),m.Vram[..16384]);
  File.WriteAllBytes(Path.Combine(output,"title.registers.bin"),m.VdpRegisters[..8]);
 }
}

