using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxAudio.Extraction;

/// <summary>
/// Compares managed cartridge falling walls with native <c>MurosTrampa</c>. For every trap wall of the 15
/// pyramids, three scenarios run 800 updates each: Vick stays on the trigger, Vick leaves after starting it, and
/// Vick passes the trigger in the air (status 1). After each update the wall states and Y, the timer, the
/// crushing decision and every map column holding a wall must match.
/// </summary>
internal static class NativeTrapAudit
{
    public static int Run(byte[] image, string output)
    {
        var inventory = NativeStageExtractor.Extract(image);
        bool first = inventory.SourceSha1 == "bbbb29b2b4e627e874107faed8445843380b0414";
        var rules = first ? TrapWallRules.CartridgeFirst : TrapWallRules.CartridgeRevised;
        ushort loadGraphics = first ? (ushort)0x4FC9 : (ushort)0x4FEE;
        ushort setup = first ? (ushort)0x6A90 : (ushort)0x6AA3;
        ushort traps = first ? (ushort)0x67F2 : (ushort)0x680B;
        const ushort records = 0xE3FF, map = 0xE700;
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++) { machine.PressKey(8, 0, frame >= 420 && frame < 480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        if (machine.Memory(0xE000) != 5 || machine.Memory(0xE054) != 1)
            throw new InvalidDataException("The cartridge did not reach the verified living first-stage gate.");

        var results = new List<object>();
        int differences = 0, updates = 0, crushes = 0, activations = 0;
        for (int stage = 0; stage < inventory.Stages.Length; stage++)
        {
            var sources = inventory.Stages[stage].Objects.Where(o => o.Kind == "trapWall").ToArray();
            foreach (var target in sources)
                foreach (int scenario in new[] { 0, 1, 2 })
                {
                    machine.Write(0xE000, 4); machine.Write(0xE055, (byte)(stage + 1));
                    machine.CallRoutine(loadGraphics, maxInstructions: 500_000);
                    machine.CallRoutine(setup, maxInstructions: 500_000);
                    machine.Write(0xE000, 5);
                    var managedMap = NativeRoomAssembler.Assemble(inventory.Stages[stage]).Compose();
                    var walls = sources.Select(o => new TrapWallAction(o, rules)).ToArray();
                    int timer = 0, failed = 0; bool crushed = false, started = false;
                    var samples = new List<object>();
                    for (int step = 0; step < 800; step++)
                    {
                        int x = target.Position.Room * 256 + target.Position.X, y = target.Position.Y, status = scenario == 2 ? 1 : 0;
                        if (scenario == 1 && step > 0) { x = 8; y = 8; }
                        machine.Write(0xE139, (byte)x); machine.Write(0xE13A, (byte)(x / 256)); machine.Write(0xE137, (byte)y);
                        machine.Write(0xE134, (byte)status); machine.Write(0xE053, 1); machine.Write(0xE003, (byte)timer);
                        machine.CallRoutine(traps, maxInstructions: 100_000);
                        bool killed = false;
                        foreach (var wall in walls) { wall.Step(timer, managedMap, x, y, status); if (wall.ResetTimer) timer = 0; killed |= wall.KilledPlayer; }
                        crushed |= killed; started |= walls.Any(w => w.State != 0);
                        bool same = machine.Memory(0xE003) == timer && killed == (machine.Memory(0xE053) == 0);
                        for (int i = 0; i < walls.Length; i++)
                        {
                            same &= walls[i].State == machine.Memory((ushort)(records + i * 5)) && walls[i].Y == machine.Memory((ushort)(records + 1 + i * 5));
                            int column = sources[i].Position.Room * 32 + sources[i].Position.X / 8;
                            for (int row = 0; row < 24; row++) same &= managedMap[row][column] == machine.Memory((ushort)(map + row * 96 + column));
                        }
                        if (!same)
                        {
                            failed++;
                            if (samples.Count < 3)
                                samples.Add(new
                                {
                                    Step = step, Timer = timer, NativeTimer = machine.Memory(0xE003), Killed = killed, NativeKilled = machine.Memory(0xE053) == 0,
                                    Managed = walls.Select(w => new { w.State, w.Y }).ToArray(),
                                    Native = walls.Select((_, i) => new { State = machine.Memory((ushort)(records + i * 5)), Y = machine.Memory((ushort)(records + 1 + i * 5)) }).ToArray()
                                });
                        }
                        timer = (timer + 1) & 255; updates++;
                    }
                    differences += failed; if (crushed) crushes++; if (started) activations++;
                    results.Add(new { Pyramid = stage + 1, target.Position, Scenario = scenario, Started = started, Crushed = crushed, Differences = failed, Samples = samples });
                }
        }
        File.WriteAllText(Path.Combine(output, "trap-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = differences == 0, inventory.SourceSha1, Rules = rules.ToString(), Cases = results.Count, Updates = updates,
            Activations = activations, Crushes = crushes, Differences = differences, Results = results,
            Evidence = "Native MurosTrampa called directly inside MiniMsx after native setupStage; not an independent emulator or hardware validation."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Cartridge trap walls ({rules}): {results.Count} cases, {activations} started, {crushes} crushed, {updates} updates, {differences} differences.");
        return differences == 0 ? 0 : 1;
    }
}
