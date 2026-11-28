using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeMotionAudit
{
    public static int Run(byte[] image, string output)
    {
        var profile = MotionProfile.FromCartridge(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        { machine.PressKey(8, 0, frame >= 420 && frame < 480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        int nativeStartupSpeed = machine.Memory(0xE13B) | machine.Memory(0xE13C) << 8;
        if (nativeStartupSpeed != profile.WalkingSpeed256) { Console.Error.WriteLine("Native startup speed disagrees with the measured profile."); return 1; }
        var cases = new[] { "walk", "wall-right", "wall-left", "vertical-jump", "jump-right", "jump-left", "ceiling", "fall" };
        var results = new List<object>(); int differences = 0;
        foreach (string scenario in cases)
        {
            int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
            Array.Fill(map[11], 0x12);
            if (scenario == "wall-right") map[9][10] = map[10][10] = 0x12;
            if (scenario == "wall-left") map[9][5] = map[10][5] = 0x12;
            if (scenario == "ceiling") Array.Fill(map[8], 0x12);
            int x = scenario.StartsWith("wall-") ? 60 : 100;
            int y = scenario == "fall" ? 40 : 72;
            for (int row = 0; row < 24; row++) for (int col = 0; col < 96; col++) machine.Write((ushort)(0xE700+row*96+col), (byte)map[row][col]);
            for (int address = 0xE130; address <= 0xE160; address++) machine.Write((ushort)address, 0);
            machine.Write(0xE000, 5); machine.Write(0xE136, 1); machine.Write(0xE137, (byte)y); machine.Write(0xE139, (byte)x);
            machine.Write(0xE13F, 1);
            machine.Write(0xE13B, (byte)profile.WalkingSpeed256); machine.Write(0xE13C, 0); machine.Write(0xE13D, 0);
            var managed = new PlayerMotion(map, profile, x, y);
            int previous = 0, caseDifferences = 0; var samples = new List<object>();
            for (int step = 0; step < 180; step++)
            {
                int input = scenario switch
                {
                    "walk" => step < 90 ? 8 : 4,
                    "wall-right" => 8, "wall-left" => 4,
                    "vertical-jump" or "ceiling" => step < 30 ? 16 : 0,
                    "jump-right" => step < 30 ? 24 : 0,
                    "jump-left" => step < 30 ? 20 : 0,
                    _ => 0
                };
                machine.Write(0xE008, (byte)(input & ~previous)); machine.Write(0xE009, (byte)input);
                machine.Write(0xE003, (byte)step); previous = input;
                machine.CallRoutine(0x4C59, maxInstructions: 100_000);
                managed.Step(input);
                bool equal = managed.X == machine.Memory(0xE139) && managed.Fraction == machine.Memory(0xE138)
                    && managed.Y == machine.Memory(0xE137) && managed.Status == machine.Memory(0xE134)
                    && managed.Facing == machine.Memory(0xE136) && managed.Frame == machine.Memory(0xE13F);
                if (!equal)
                {
                    caseDifferences++;
                    if (samples.Count < 8) samples.Add(new { Step = step, Input = input, Managed = new { managed.X, managed.Fraction, managed.Y, managed.Status, managed.Facing, managed.Frame }, Native = new { X=machine.Memory(0xE139), Fraction=machine.Memory(0xE138), Y=machine.Memory(0xE137), Status=machine.Memory(0xE134), Facing=machine.Memory(0xE136), Frame=machine.Memory(0xE13F) } });
                }
            }
            differences += caseDifferences; results.Add(new { Scenario = scenario, Steps = 180, Differences = caseDifferences, Samples = samples });
        }
        File.WriteAllText(Path.Combine(output, "motion-audit.json"), JsonSerializer.Serialize(new { SourceSha1 = Convert.ToHexString(SHA1.HashData(image)), NativeStartupSpeed = nativeStartupSpeed, Status = "Controlled synthetic-map comparisons against the cartridge player routine in MiniMsx; not full gameplay or independent hardware validation.", Passed = differences == 0, Results = results }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Compared {cases.Length*180} player steps; {differences} differed.");
        return differences == 0 ? 0 : 1;
    }
}
