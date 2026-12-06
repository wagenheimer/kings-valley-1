using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxAudio.Extraction;

/// <summary>
/// Compares managed cartridge rotating doors with the original routines: activation ($69DC) plus the six
/// animation updates ($694B) for every door and both facings, then a full push through the native motion
/// routine ($4C59), which activates the door on the sixteenth blocked step.
/// </summary>
internal static class NativeRotationAudit
{
    public static int Run(byte[] image, string output)
    {
        var inventory = NativeStageExtractor.Extract(image);
        bool alternate = inventory.SourceSha1 == "bbbb29b2b4e627e874107faed8445843380b0414";
        ushort loadGraphics = alternate ? (ushort)0x4FC9 : (ushort)0x4FEE;
        ushort setup = alternate ? (ushort)0x6A90 : (ushort)0x6AA3;
        ushort draw = alternate ? (ushort)0x5D31 : (ushort)0x5D54;
        ushort step = alternate ? (ushort)0x6938 : (ushort)0x694B;
        ushort activate = alternate ? (ushort)0x69C9 : (ushort)0x69DC;
        const ushort motion = 0x4C59;
        var profile = RotatingDoorProfile.FromCartridge(image);
        var motionProfile = MotionProfile.FromCartridge(image);
        var tiles = NativeRoomRenderer.ReadTileTable(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++) { machine.PressKey(8, 0, frame >= 420 && frame < 480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        if (machine.Memory(0xE000) != 5 || machine.Memory(0xE054) != 1)
            throw new InvalidDataException("The cartridge did not reach the verified living first-stage gate.");

        int[][] Prepare(int index, NativeObject door)
        {
            machine.Write(0xE000, 4); machine.Write(0xE055, (byte)(index + 1));
            machine.CallRoutine(loadGraphics, maxInstructions: 500_000);
            machine.CallRoutine(setup, maxInstructions: 500_000);
            machine.Write(0xE000, 5);
            machine.CallRoutine(draw, de: (ushort)(0xE760 + door.Position.Room * 32), maxInstructions: 500_000);
            return NativeRoomAssembler.Assemble(inventory.Stages[index]).Compose();
        }
        int Compare(int[][] map, RotatingDoorAction rotation)
        {
            int failed = 0, names = (machine.VdpRegisters[2] & 15) << 10;
            for (int y = 1; y <= 22; y++)
                for (int x = 0; x < 96; x++)
                    if (machine.Memory((ushort)(0xE700 + y * 96 + x)) != map[y][x]) failed++;
            foreach (var cell in rotation.VisualTiles)
                if (machine.Vram[names + cell.Key.Y * 32 + cell.Key.X % 32] != cell.Value) failed++;
            return failed;
        }

        var results = new List<object>();
        int cases = 0, differences = 0, pushCases = 0, pushDifferences = 0, unopened = 0;
        var openedDoors = new HashSet<(int, int, int, int)>(); var doors = new HashSet<(int, int, int, int)>();
        for (int index = 0; index < inventory.Stages.Length; index++)
            foreach (var door in inventory.Stages[index].Objects.Where(o => o.Kind == "rotatingDoor"))
                foreach (int facing in new[] { 1, 2 })
                {
                    int px = door.Position.X + (facing == 1 ? 8 : -8), py = door.Position.Y + (door.RawBytes[0] & 6) * 4;

                    // 1. Activation and animation.
                    var map = Prepare(index, door);
                    machine.Write(0xE136, (byte)facing); machine.Write(0xE137, (byte)py);
                    machine.Write(0xE139, (byte)px); machine.Write(0xE13A, (byte)door.Position.Room);
                    machine.CallRoutine(activate);
                    var rotation = new RotatingDoorAction(door, profile);
                    int failed = rotation.Request(door.Position.Room * 256 + px, py, facing) ? 0 : 1;
                    for (int tick = 0; tick < 48; tick++)
                    {
                        machine.Write(0xE003, (byte)tick); machine.CallRoutine(step); rotation.Step(tick, map);
                        failed += Compare(map, rotation);
                    }
                    cases++; differences += failed;

                    // 2. Push: walk into the closed door through the native motion routine.
                    map = Prepare(index, door);
                    for (int a = 0xE130; a <= 0xE160; a++) machine.Write((ushort)a, 0);
                    machine.Write(0xE136, (byte)facing); machine.Write(0xE137, (byte)py); machine.Write(0xE139, (byte)px);
                    machine.Write(0xE13A, (byte)door.Position.Room); machine.Write(0xE13F, 1);
                    machine.Write(0xE13B, (byte)motionProfile.WalkingSpeed256);
                    var pushed = new RotatingDoorAction(door, profile);
                    var player = new PlayerMotion(map, motionProfile, door.Position.Room * 256 + px, py, allowRotatingDoors: true);
                    player.RotatingDoorRequested += (x, y, f) => pushed.Request(x, y, f);
                    int input = facing == 1 ? 4 : 8, previous = 0, pushFailed = 0, firstTick = -1; bool opened = false;
                    for (int tick = 0; tick < 160; tick++)
                    {
                        int held = tick < 100 ? input : 0;
                        machine.Write(0xE008, (byte)(held & ~previous)); machine.Write(0xE009, (byte)held);
                        machine.Write(0xE003, (byte)tick); previous = held;
                        machine.CallRoutine(motion, maxInstructions: 100_000); machine.CallRoutine(step);
                        player.Step(held, HeldTool.None, tick); opened |= pushed.Active; pushed.Step(tick, map);
                        int nativeX = machine.Memory(0xE139) + machine.Memory(0xE13A) * 256;
                        bool same = player.X == nativeX && player.Y == machine.Memory(0xE137) && player.Status == machine.Memory(0xE134)
                            && player.Frame == machine.Memory(0xE13F) && Compare(map, pushed) == 0;
                        if (!same) { pushFailed++; if (firstTick < 0) firstTick = tick; }
                    }
                    pushCases++; pushDifferences += pushFailed; if (!opened) unopened++;
                    var key = (index, door.Position.Room, door.Position.X, door.Position.Y); doors.Add(key); if (opened) openedDoors.Add(key);
                    results.Add(new { Pyramid = index + 1, door.Position, Facing = facing, Differences = failed, PushDifferences = pushFailed, FirstPushDifference = firstTick, DoorOpened = opened });
                }

        // Doors turn one way: pushing from the other side must leave them shut, but every door must open from one side.
        int neverOpened = doors.Count - openedDoors.Count;
        bool passed = differences == 0 && pushDifferences == 0 && cases > 0 && neverOpened == 0;
        File.WriteAllText(Path.Combine(output, "cartridge-rotation-audit.json"), JsonSerializer.Serialize(new
        {
            inventory.SourceSha1, Passed = passed, Cases = cases, Differences = differences, PushCases = pushCases, PushDifferences = pushDifferences, BlockedSides = unopened, DoorsNeverOpened = neverOpened,
            Scope = "Every cartridge rotating door, both facings: native activation and animation, then a 160-call push through the native motion routine.",
            Results = results
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Cartridge rotating doors: {cases} cases, {differences} differences; push {pushCases} cases, {pushDifferences} differences, {unopened} blocked sides, {neverOpened} doors never opened.");
        return passed ? 0 : 1;
    }
}
