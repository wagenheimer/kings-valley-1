using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativePickaxeAudit
{
    public static int Run(byte[] image,string output)
    {
        var profile=PickaxeProfile.FromCartridge(image);
        var machine=new MiniMsx(image) { CapturePsg=false,CaptureScc=false };
        machine.Boot(200_000);
        for(int frame=0;frame<=900;frame++) { machine.PressKey(8,0,frame>=420 && frame<480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        int cases=0,steps=0,failures=0; var samples=new List<object>();
        foreach(string scenario in new[] { "double-floor","single-floor","trap-brick","hard-brick","object-above","stairs-above","door-below","no-floor","side-two-rows","side-one-row","one-wall","left-edge","right-edge" })
        foreach(int facing in new[] { 1,2 })
        for(int offset=0;offset<8;offset++)
        {
            int x=(scenario=="left-edge"?0:scenario=="right-edge"?232:96)+offset,y=72;
            int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray();
            if(scenario!="no-floor") Array.Fill(map[11],0x12);
            if(scenario=="double-floor") Array.Fill(map[12],0x12);
            if(scenario=="trap-brick") Array.Fill(map[11],0x19);
            if(scenario=="hard-brick") Array.Fill(map[11],0x14);
            if(scenario=="object-above") Array.Fill(map[10],0x30);
            if(scenario=="stairs-above") Array.Fill(map[10],0x21);
            if(scenario=="door-below") Array.Fill(map[12],0x51);
            if(scenario.StartsWith("side-") || scenario=="one-wall")
            {
                map[10][12]=map[10][14]=0x12;
                if(scenario=="side-two-rows") map[9][12]=map[9][14]=0x12;
                if(scenario=="one-wall") map[10][12]=0;
            }
            for(int row=0;row<24;row++) for(int col=0;col<96;col++) machine.Write((ushort)(0xE700+row*96+col),(byte)map[row][col]);
            for(int address=0xE130;address<=0xE160;address++) machine.Write((ushort)address,0);
            machine.Write(0xE000,5); machine.Write(0xE136,(byte)facing); machine.Write(0xE137,(byte)y); machine.Write(0xE139,(byte)x); machine.Write(0xE13B,168); machine.Write(0xE13F,1); machine.Write(0xE144,0x20);
            int currentStep=0;
            var nativeSounds=new List<int>();var managedSounds=new List<int>();
            machine.Write(0xE02E,0);
            machine.RamWriteHook=(address,value,pc)=>{if(address==0xE02E && value==0x45)nativeSounds.Add(currentStep);};
            var action=new PickaxeAction(map,profile);action.SoundRequested+=id=>managedSounds.Add(currentStep);
            bool started=action.TryStart(x,y,facing,0,1); cases++;
            for(int step=0;step<120;step++)
            {
                currentStep=step;
                machine.Write(0xE008,(byte)(step==0?16:0)); machine.Write(0xE009,(byte)(step==0?16:0)); machine.Write(0xE003,(byte)step);
                machine.CallRoutine(0x4C59,maxInstructions:100_000);
                if(step>0) action.Update(); steps++;
                bool equal=started==(step==0?machine.Memory(0xE134)==5:true) && nativeSounds.SequenceEqual(managedSounds);
                if(started)
                {
                    equal &= action.X==machine.Memory(0xE139) && action.Y==machine.Memory(0xE137) && action.Frame==machine.Memory(0xE13F)
                        && action.Wait==machine.Memory(0xE145) && action.Remaining==machine.Memory(0xE148) && action.HoleX==machine.Memory(0xE14B) && action.HoleY==machine.Memory(0xE149)
                        && action.Complete==(machine.Memory(0xE134)==0) && machine.Memory(0xE144)==(action.Complete?0:0x20);
                    for(int row=0;row<24;row++) for(int col=0;col<32;col++) equal &= map[row][col]==machine.Memory((ushort)(0xE700+row*96+col));
                    byte[] vram=machine.Vram; int names=(machine.VdpRegisters[2]&15)<<10;
                    foreach(var tile in action.VisualTiles) equal &= vram[names+tile.Key.Y*32+tile.Key.X]==tile.Value;
                }
                if(!equal)
                {
                    failures++; if(samples.Count<12) samples.Add(new { Scenario=scenario,Facing=facing,Offset=offset,Step=step,Started=started,NativeSoundTicks=nativeSounds.ToArray(),ManagedSoundTicks=managedSounds.ToArray(),Managed=new { action.X,action.Y,action.Frame,action.Wait,action.Remaining,action.HoleX,action.HoleY,action.Complete },Native=new { X=machine.Memory(0xE139),Y=machine.Memory(0xE137),Frame=machine.Memory(0xE13F),Wait=machine.Memory(0xE145),Remaining=machine.Memory(0xE148),HoleX=machine.Memory(0xE14B),HoleY=machine.Memory(0xE149),Status=machine.Memory(0xE134) } });
                    break;
                }
                if(!started || action.Complete) break;
            }
        }
        File.WriteAllText(Path.Combine(output,"pickaxe-audit.json"),JsonSerializer.Serialize(new { SourceSha1=Convert.ToHexString(SHA1.HashData(image)),Passed=failures==0,Cases=cases,Steps=steps,Failures=failures,Status="Controlled map and native name-table overlay and accepted pickaxe-sound timing comparisons in MiniMsx; independent hardware validation pending.",Samples=samples },new JsonSerializerOptions { WriteIndented=true }));
        Console.WriteLine($"Compared {cases} pickaxe scenarios / {steps} updates; {failures} failed."); return failures==0?0:1;
    }
}
