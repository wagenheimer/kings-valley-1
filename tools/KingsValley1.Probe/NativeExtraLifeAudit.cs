using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeExtraLifeAudit
{
    public static int Run(byte[] image,string output)
    {
        var machine=new MiniMsx(image) { CapturePsg=false, CaptureScc=false };
        machine.Boot(200_000);
        for(int frame=0;frame<=900;frame++)
        {
            machine.PressKey(8,0,frame>=420 && frame<480);
            machine.Frame(30_000);
        }
        machine.ReleaseAllKeys();
        machine.Write(0xE002,0x40);
        machine.Write(0xE049,0); machine.Write(0xE04A,0); machine.Write(0xE04B,0);
        machine.Write(0xE052,0); machine.Write(0xE050,4);
        var rules=new ExtraLifeRules(); int reserves=4, failures=0, awards=0;
        for(int total=500;total<=1_000_000;total+=500)
        {
            machine.CallRoutine(0x4412,de:0x0500,maxInstructions:100_000);
            bool award=rules.ObserveScore(total%1_000_000);
            if(award) { reserves=(reserves+1)&255; awards++; }
            if(machine.Memory(0xE050)!=reserves || machine.Memory(0xE052)!=rules.NativeCounter) failures++;
        }
        bool passed=failures==0 && awards==50;
        File.WriteAllText(Path.Combine(output,"extra-life-audit.json"),JsonSerializer.Serialize(new
        { Passed=passed, Cases=2000, Awards=awards, Failures=failures, NativeCounter=rules.NativeCounter,
          Evidence="Native SumaPuntos at 4412, 500-point BCD increments including score wrap; MiniMsx, not hardware." },
          new JsonSerializerOptions { WriteIndented=true }));
        return passed?0:1;
    }
}
