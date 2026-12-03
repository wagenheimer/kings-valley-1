using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
internal static class ExpandedDeathAudit
{
 public static int Run(byte[] image,string output)
 {
  var disk=ExpandedDisk.Open(image);var profile=new ExpandedProfiles(disk).Death;
  var m=ExpandedDiskMachine.Create(disk);ExpandedDiskMachine.Setup(m,disk.Stages[0]);
  m.Write(0xD856,8);m.CallRoutine(0xB23A);m.CallRoutine(0x9754);
  int sat=(m.VdpRegisters[5]&127)<<7;var before=m.Vram[sat..(sat+128)];
  m.Write(0xD802,64);m.Write(0xD850,4);m.Write(0xD853,0);
  foreach(ushort address in new ushort[]{0xD812,0xD820,0xD82E})m.Write(address,0);
  m.CallRoutine(0x8EB5,a:40);var life=new PlayerLifeCycle(profile);life.TryDie();
  int differences=0,ticks=0,poseChanges=0;var results=new List<object>();
  while(life.State==PlayerLifeState.WaitingForDeathMusic && ticks<500)
  {
   m.CallRoutine(0x8F4E);m.CallRoutine(0x834C);life.Step();ticks++;
   bool unchanged=before.SequenceEqual(m.Vram[sat..(sat+128)]);if(!unchanged)poseChanges++;
   if((m.Memory(0xD810)!=0)!=(life.State==PlayerLifeState.WaitingForDeathMusic) || !life.ActorsVisible)differences++;
  }
  if(ticks!=profile.MusicTicks || poseChanges!=0 || m.Memory(0xD800)!=4)differences++;
  for(int step=1;step<=32;step++)
  {
   m.CallRoutine(0x84FD);life.Step();
   bool nativeVisible=false;
   for(int i=0;i<32;i++){int y=m.Vram[sat+i*4];if(y==208)break;if(y<192 && (m.Vram[sat+i*4+3]&15)!=0)nativeVisible=true;}
   if(nativeVisible!=life.ActorsVisible)differences++;
   results.Add(new{Column=step,NativeVisible=nativeVisible,ManagedVisible=life.ActorsVisible});
  }
  File.WriteAllText(Path.Combine(output,"expanded-death-visibility-audit.json"),JsonSerializer.Serialize(new{Passed=differences==0,DeathMusicCalls=ticks,NativeSatChangesDuringDeathSound=poseChanges,Differences=differences,Results=results},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine($"Expanded death: {ticks} sound calls, {poseChanges} SAT changes, {differences} visibility differences.");return differences==0?0:1;
 }
}
