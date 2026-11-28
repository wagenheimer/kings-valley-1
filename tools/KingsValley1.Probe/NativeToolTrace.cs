using System.Text.Json;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeToolTrace
{
    public static int Run(byte[] image, string output)
    {
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++) { machine.PressKey(8, 0, frame >= 420 && frame < 480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        var results = new List<object>();
        foreach (int held in new[] { 0x10, 0x20 })
        foreach (int facing in new[] { 1, 2 })
        {
            for (int row = 0; row < 24; row++) for (int col = 0; col < 96; col++) machine.Write((ushort)(0xE700+row*96+col), (byte)(row is 11 or 12 ? 0x12 : 0));
            for (int address = 0xE130; address <= 0xE160; address++) machine.Write((ushort)address, 0);
            for (int address = 0xE264; address < 0xE264+17; address++) machine.Write((ushort)address, 0);
            machine.Write(0xE263, 1); machine.Write(0xE264, 2); machine.Write(0xE000, 5);
            machine.Write(0xE136, (byte)facing); machine.Write(0xE137, 72); machine.Write(0xE139, 100);
            machine.Write(0xE13B, 168); machine.Write(0xE13F, 1); machine.Write(0xE144, (byte)held);
            var steps = new List<object>();
            for (int step = 0; step < 160; step++)
            {
                machine.Write(0xE008, (byte)(step == 0 ? 16 : 0)); machine.Write(0xE009, (byte)(step == 0 ? 16 : 0)); machine.Write(0xE003, (byte)step);
                machine.CallRoutine(0x4C59, maxInstructions: 100_000);
                steps.Add(new { Step=step, Status=machine.Memory(0xE134), X=machine.Memory(0xE139), Y=machine.Memory(0xE137), Frame=machine.Memory(0xE13F), Held=machine.Memory(0xE144), Wait=machine.Memory(0xE145), Hole=machine.Memory(0xE148), HoleY=machine.Memory(0xE149), HoleX=machine.Memory(0xE14B), Row11=Enumerable.Range(10,7).Select(x=>machine.Memory((ushort)(0xE700+11*96+x))).ToArray(), Row12=Enumerable.Range(10,7).Select(x=>machine.Memory((ushort)(0xE700+12*96+x))).ToArray(), Knife=Enumerable.Range(0,17).Select(x=>machine.Memory((ushort)(0xE264+x))).ToArray() });
            }
            results.Add(new { Held=held, Facing=facing, Steps=steps });
        }
        File.WriteAllText(Path.Combine(output,"tool-trace.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions { WriteIndented=true }));
        Console.WriteLine("Recorded controlled native tool-action traces; no managed equivalence claim."); return 0;
    }
}
