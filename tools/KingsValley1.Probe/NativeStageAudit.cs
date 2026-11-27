using System.Text.Json;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeStageAudit
{
    public static int Run(byte[] image, string output)
    {
        var inventory = NativeStageExtractor.Extract(image);
        ushort routine = inventory.SourceSha1 == "bbbb29b2b4e627e874107faed8445843380b0414" ? (ushort)0x6A90 : (ushort)0x6AA3;
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        {
            machine.PressKey(8, 0, frame >= 420 && frame < 480);
            machine.Frame(30_000);
        }
        machine.ReleaseAllKeys();
        var results = new List<object>();
        int failures = 0;
        for (int index = 0; index < inventory.Stages.Length; index++)
        {
            var writes = new Dictionary<int, byte>();
            machine.RamWriteHook = (address, value, pc) =>
            {
                if (address >= 0xE700 && address < 0xE700 + 22 * 96 && value is 0 or 0x12)
                    writes.TryAdd(address, value);
            };
            machine.Write(0xE000, 4); // Native starting-game state.
            machine.Write(0xE055, (byte)(index + 1)); // Native destination pyramid.
            machine.CallRoutine(routine, maxInstructions: 500_000);
            machine.RamWriteHook = null;
            var stage = inventory.Stages[index];
            int missing = 0, differences = 0;
            for (int y = 0; y < 22; y++)
                for (int x = 0; x < stage.Width; x++)
                {
                    if (!writes.TryGetValue(0xE700 + y * 96 + x, out byte actual)) missing++;
                    else if (actual != stage.Terrain[y][x]) differences++;
                }
            if (missing != 0 || differences != 0) failures++;
            File.WriteAllText(Path.Combine(output, $"pyramid-{index+1:D2}-terrain-writes.json"), JsonSerializer.Serialize(writes.OrderBy(kv => kv.Key).Select(kv => new { Address = kv.Key, Value = kv.Value })));
            results.Add(new { Pyramid = index + 1, ExpectedCells = stage.Width * 22, MissingCells = missing, DifferentCells = differences });
        }
        File.WriteAllText(Path.Combine(output, "audit.json"), JsonSerializer.Serialize(new { inventory.SourceSha1, SetupRoutine = routine, Status = "Terrain-only comparison against native Z80 routine inside MiniMsx; not an independent emulator or hardware validation. Stage setup is invoked directly, not through campaign progression.", machine.Warnings, Results = results }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Audited {results.Count} pyramids; {failures} terrain comparisons failed.");
        return failures == 0 ? 0 : 1;
    }
}
