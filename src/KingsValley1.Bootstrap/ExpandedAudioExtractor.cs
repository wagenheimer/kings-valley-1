using System.Text.Json;
using KingsValley1.Extraction.Disks;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxAudio.Mixing;
using Wagenheimer.MsxAudio.Songs;
using Wagenheimer.MsxAudio.Vgm;
namespace KingsValley1.Bootstrap;
public static class ExpandedAudioExtractor
{
 public static void Extract(ExpandedDisk disk,string output,Action<string>? log=null)
 {
  using var library=new MsxAudioLibrary("King's Valley expanded disk PSG audio");
  library.Manifest.Identity=new MsxAudioIdentity {GameId="kings-valley-1",Variant="expanded-disk",RomSha1=ExpandedDisk.Sha1,ProfileId="kv1-disk-native-psg",ProfileVersion="1",Complete=false};
  library.Manifest.Source="User disk; isolated original Z80 PSG sequencer at 60 Hz";
  var names=new Dictionary<int,string>{{1,"fall"},{3,"door_spin"},{4,"pickup"},{5,"pickaxe"},{6,"knife_throw"},{7,"mummy_appear"},{8,"mummy_hit"},{9,"gem"},{10,"extra_life"},{11,"ingame"},{13,"door_close"},{15,"pyramid_bell"},{17,"map_fanfare"},{20,"stage_clear"},{23,"start_game"},{26,"game_over"},{29,"death"},{19,"ending"},{22,"ending_chime"}};
  var diagnostics=new List<object>();
  foreach(var (id,name) in names)
  {
   var m=ExpandedDiskMachine.Create(disk);m.CapturePsg=true;
   foreach(ushort address in new ushort[]{0xD812,0xD820,0xD82E})m.Write(address,0);
   m.Write(0xD83B,0);m.ResetCapture(includeChipState:true);
   int nativeId=id switch {15=>17,17=>28,20=>31,23=>28,26=>37,29=>40,_=>id};
   int command=nativeId|(id==5?0x40:id is 7 or 10 or 11 or 13 or 15 or 17 or 19 or 20 or 23 or 26?0x80:0);
   m.CallRoutine(0x8EB5,a:(byte)command);
   var observer=new DriverStateObserver(new DriverObservationOptions{Required=true,ActiveAddresses=[0xD812,0xD820,0xD82E],StateRanges=[new DriverMemoryRange{Address=0xD810,Length=47}]});
   DriverLoop? loop=null;bool finished=false;int ticks=0;
   for(int tick=1;tick<=20000;tick++)
   {
    m.CallAddress(0x8F4E);m.Advance();ticks=tick;var state=observer.Observe(a=>m.Memory((ushort)a),(long)tick*m.SamplesPerFrame);
    if(state.Finished){finished=true;break;}if(state.Loop is {} cycle){loop=cycle;break;}
   }
   if(!finished && loop==null)throw new InvalidDataException($"Expanded sound {id} exceeded its native capture bound.");
   var full=m.BuildVgm(name,ticks*m.SamplesPerFrame);VgmFile vgm=full;
   if(loop is {} cycleLoop)
   {
    var first=Period(full,cycleLoop.StartSample,cycleLoop.DurationSamples);var second=Period(full,cycleLoop.StartSample+cycleLoop.DurationSamples,cycleLoop.DurationSamples);
    if(first.Length==0 || !first.SequenceEqual(second))throw new InvalidDataException("Expanded audio cycle did not repeat identical PSG events.");
    vgm=VgmFile.FromEvents(full.Events.Where(e=>e.Sample<cycleLoop.StartSample+cycleLoop.DurationSamples),cycleLoop.StartSample+cycleLoop.DurationSamples,full.AyClock,name);
    vgm.SetLoop(cycleLoop.StartSample/44100.0,cycleLoop.DurationSamples/44100.0);
   }
   var pcm=MsxSoundRenderer.Render(vgm,new AudioProfile{Oversample=1},8000);
   if(pcm.Peak<=0)throw new InvalidDataException($"Expanded sound {id} was silent.");
   bool landing=true;
   if(id==1){m.CallRoutine(0x8EB5,a:2);m.CallAddress(0x8F4E);landing=m.Memory(0xD82E)==0;if(!landing || loop==null)throw new InvalidDataException("Expanded native falling/landing contract failed.");}
   bool music=id is 11 or 13 or 15 or 17 or 19 or 20 or 23 or 26 or 29;
   if(music)library.AddSong(name,name,vgm,loop!=null,vgm.LoopStartSeconds,vgm.LoopSeconds,id,"native-disk-psg");else library.AddClip(name,name,vgm,id,"native-disk-psg");
   diagnostics.Add(new{Id=id,Command=command,Ticks=ticks,Peak=pcm.Peak,Loop=loop!=null,LandingStopsChannel=landing,Termination=finished?"driver-stopped":"driver-cycle"});
   log?.Invoke(FormattableString.Invariant($"Expanded audio {name}: {ticks} native calls; peak {pcm.Peak:F4}."));
  }
  library.Manifest.Identity.Complete=true;Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);library.Save(output);
  File.WriteAllText(output+".diagnostics.json",JsonSerializer.Serialize(new{SourceSha1=ExpandedDisk.Sha1,Complete=true,Sounds=diagnostics},new JsonSerializerOptions{WriteIndented=true}));
 }
 private static (long,byte,byte)[] Period(VgmFile v,long start,long count)=>v.Events.Where(e=>e.Sample>=start && e.Sample<start+count && e.Kind==VgmEventKind.Psg).Select(e=>(e.Sample-start,e.P0,e.P1)).ToArray();
}
