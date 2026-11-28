using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;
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
        var cases = new[] { "walk", "wall-right", "wall-left", "vertical-jump", "jump-right", "jump-left", "ceiling", "fall", "stair-up-right", "stair-up-left", "stair-down-left", "stair-down-right", "stair-pause", "stair-reverse", "stair-knife", "stair-up-misaligned", "stair-down-misaligned", "jump-up-clearance" };
        var results = new List<object>(); int differences = 0;
        foreach (string scenario in cases)
        {
            int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
            Array.Fill(map[11], 0x12);
            if (scenario == "wall-right") map[9][10] = map[10][10] = 0x12;
            if (scenario == "wall-left") map[9][5] = map[10][5] = 0x12;
            if (scenario == "ceiling") Array.Fill(map[8], 0x12);
            if (scenario == "jump-up-clearance") map[9][12] = map[7][12] = 0x12;
            int x = scenario.StartsWith("wall-") ? 60 : 100;
            int y = scenario == "fall" ? 40 : 72;
            if (scenario.StartsWith("stair-"))
            {
                bool leftSlope = scenario is "stair-up-left" or "stair-down-right";
                int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[32]).ToArray();
                Array.Fill(terrain[15], 0x12);
                // Keep this stair audit inside one room; room-transition semantics are a separate milestone.
                for (int row = 0; row < 22; row++) terrain[row][0] = terrain[row][31] = 0x12;
                for (int column = leftSlope ? 0 : 11; column < (leftSlope ? 8 : 32); column++) terrain[7][column] = 0x12;
                int stairX = leftSlope ? 104 : 32;
                int packed = stairX | (leftSlope ? 0 : 1);
                var stage = new NativeStage(0, 0, 32, [0, 0x30], terrain, [], [new("stair", [112, packed], new(112, stairX, 0))]);
                map = NativeRoomAssembler.Assemble(stage).Compose();
                if (scenario == "stair-knife") map[14][4] = 0x32;
                x = scenario switch { "stair-up-left" => 109, "stair-down-left" => 84, "stair-down-right" => 52, "stair-up-misaligned" => 24, "stair-down-misaligned" => 83, _ => 28 };
                y = scenario.StartsWith("stair-down-") ? 40 : 104;
            }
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
                    "stair-up-misaligned" => 1,
                    "stair-down-misaligned" => 2,
                    "stair-up-right" or "stair-knife" => step == 0 ? 9 : 8,
                    "stair-up-left" => step == 0 ? 5 : 4,
                    "stair-down-left" => step == 0 ? 6 : 4,
                    "stair-down-right" => step == 0 ? 10 : 8,
                    "stair-pause" => step == 0 ? 9 : step is >= 40 and < 70 ? 0 : 8,
                    "stair-reverse" => step == 0 ? 9 : step < 80 ? 8 : step < 150 ? 4 : 0,
                    "walk" => step < 90 ? 8 : 4,
                    "wall-right" => 8, "wall-left" => 4,
                    "jump-up-clearance" => step < 30 ? 17 : 0,
                    "vertical-jump" or "ceiling" => step < 30 ? 16 : 0,
                    "jump-right" => step < 30 ? 24 : 0,
                    "jump-left" => step < 30 ? 20 : 0,
                    _ => 0
                };
                machine.Write(0xE008, (byte)(input & ~previous)); machine.Write(0xE009, (byte)input);
                machine.Write(0xE003, (byte)step); previous = input;
                machine.CallRoutine(0x4C59, maxInstructions: 100_000);
                managed.Step(input, HeldTool.None, step);
                bool equal = managed.X == machine.Memory(0xE139) && managed.Fraction == machine.Memory(0xE138)
                    && managed.Y == machine.Memory(0xE137) && managed.Status == machine.Memory(0xE134)
                    && managed.Facing == machine.Memory(0xE136) && managed.Frame == machine.Memory(0xE13F)
                    && (managed.Status != 3 || managed.StairDirection == machine.Memory(0xE143));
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
