using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Bootstrap;

public static class MapCaptureExtractor
{
    public static void Extract(byte[] rom, string outputDirectory, Action<string>? log = null)
    {
        var profile = WorldMapProfile.FromCartridge(rom);
        var native = new MiniMsx(rom) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        {
            native.PressKey(8, 0, frame >= 420 && frame < 480);
            native.Frame(30_000);
        }
        native.ReleaseAllKeys();
        if (native.Memory(0xE000) != 5 || native.Memory(0xE054) != 1 || native.Memory(0xE053) != 1)
            throw new InvalidDataException("Native world-map capture did not reach a living first-stage gate.");
        // Enter the authentic departure transition. Its stage-clear logic toggles the map flag,
        // performs the complete native wipe and calls setupPergamino itself.
        native.Write(0xE054, 1); native.Write(0xE055, 2);
        native.Write(0xE056, 4); native.Write(0xE057, 8);
        native.Write(0xE000, 8); native.Write(0xE001, 0);
        int setupFrames = 0;
        var setupTrace = new List<object>();
        bool reached = false;
        for (; setupFrames < 180; setupFrames++)
        {
            native.Frame(30_000);
            setupTrace.Add(new { Frame = setupFrames + 1, State = native.Memory(0xE000), Substate = native.Memory(0xE001), Timer = native.Memory(0xE003), Wait = native.Memory(0xE004), Gate = native.Memory(0xE005) });
            if (native.Memory(0xE000) == 5 && (native.Memory(0xE051) & 1) == 0 && native.Memory(0xE130) == 0)
            { setupFrames++; reached = true; break; }
        }
        if (!reached || native.Memory(0xE053) != 1)
            throw new InvalidDataException("The native departure/wipe did not reach the clean world-map setup gate.");
        byte[] vram = native.Vram[..16384], registers = native.VdpRegisters[..8];
        int initialTimer = native.Memory(0xE003);
        int sat = (registers[5] & 127) << 7;
        int mismatches = 0, pixelDifferences = 0;
        var trace = new List<object>();
        byte[] Expected(int pyramid, int direction, bool incoming, byte color)
        {
            var point = profile.Nodes[pyramid - 1];
            int index = profile.ArrowIndex(direction);
            var offset = profile.ArrowOffsets[index];
            return [point.Y, point.X, profile.OutlinePattern, color,
                unchecked((byte)(point.Y + offset.Y)), unchecked((byte)(point.X + offset.X)),
                (incoming ? profile.IncomingPatterns : profile.OutgoingPatterns)[index], color];
        }
        for (int call = 1; call <= profile.CompletionCall; call++)
        {
            // The actual ISR increments timer once for each logic call. Direct routine calls
            // preserve the exact map logic while avoiding unrelated gameplay transitions.
            byte timer = unchecked((byte)(initialTimer + call));
            native.Write(0xE003, timer);
            native.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
            byte color = profile.Colors[timer & 7];
            bool displayedDestination = call > profile.DestinationUpdateCall;
            bool ramDestination = call >= profile.DestinationUpdateCall;
            byte[] displayed = Expected(displayedDestination ? 2 : 1, displayedDestination ? 4 : 8, displayedDestination, color);
            byte[] ram = Expected(ramDestination ? 2 : 1, ramDestination ? 4 : 8, ramDestination, color);
            bool equal = Enumerable.Range(0, 8).All(i => native.Memory((ushort)(0xE0FC + i)) == ram[i] && native.Vram[sat + 19 * 4 + i] == displayed[i]);
            equal &= native.Memory(0xE130) == call && (native.Memory(0xE00D) != 0) == (call == profile.CompletionCall);
            if (!equal) mismatches++;
            byte[] expectedVram = vram.ToArray();
            displayed.CopyTo(expectedVram, sat + 19 * 4);
            byte[] expectedPixels = Tms9918.DecodeSprites(expectedVram, registers);
            byte[] actualPixels = Tms9918.DecodeSprites(native.Vram, native.VdpRegisters);
            int differences = expectedPixels.Where((value, index) => value != actualPixels[index]).Count();
            pixelDifferences += differences;
            trace.Add(new { Call = call, Timer = timer, TimerPhase = timer & 7, RamDestination = ramDestination, VisibleDestination = displayedDestination, Equal = equal, PixelDifferences = differences });
        }
        // Independently exercise every node, incoming direction and native destination update.
        for (int pyramid = 1; pyramid <= 15; pyramid++)
            foreach (int direction in new[] { 1, 2, 4, 8 })
            {
                native.Write(0xE054, 1); native.Write(0xE055, (byte)pyramid); native.Write(0xE056, (byte)direction);
                native.Write(0xE130, (byte)(profile.DestinationUpdateCall - 1)); native.Write(0xE00D, 0);
                native.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
                byte[] expected = Expected(pyramid, direction, true, profile.Colors[native.Memory(0xE003) & 7]);
                if (Enumerable.Range(0, 8).Any(i => native.Memory((ushort)(0xE0FC + i)) != expected[i])) mismatches++;
            }
        native.Write(0xE054, 15); native.Write(0xE055, 1);
        native.Write(0xE130, (byte)(profile.DestinationUpdateCall - 1));
        native.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
        int goalArrowY = unchecked((byte)(profile.GoalPoint.Y + profile.ArrowOffsets[0].Y));
        int goalArrowX = unchecked((byte)(profile.GoalPoint.X + profile.ArrowOffsets[0].X));
        bool goalPositionPassed = native.Memory(0xE0FC) == profile.GoalHiddenOutlineY && native.Memory(0xE100) == goalArrowY && native.Memory(0xE101) == goalArrowX && native.Memory(0xE102) == profile.IncomingPatterns[0];
        if (!goalPositionPassed) mismatches++;
        bool alternate = profile.SourceSha1 == "bbbb29b2b4e627e874107faed8445843380b0414";
        ushort setMusic = alternate ? (ushort)0x7A9E : (ushort)0x7AA9;
        ushort updateSound = alternate ? (ushort)0x7B37 : (ushort)0x7B36;
        native.CallRoutine(setMusic, a: 0x20, maxInstructions: 500_000);
        native.CallRoutine(updateSound, maxInstructions: 500_000);
        foreach (ushort address in new ushort[] { 0xE012, 0xE020, 0xE02E }) native.Write(address, 0);
        native.CallRoutine(setMusic, a: 0x91, maxInstructions: 500_000);
        native.Write(0xE054, 15); native.Write(0xE055, 1); native.Write(0xE130, 0);
        native.Write(0xE140, 0); native.Write(0xE000, 5); native.Write(0xE00D, 0);
        int goalMusicGateCall = 0, goalCompletionCall = 0;
        for (int call = 1; call <= 1200; call++)
        {
            native.CallRoutine(updateSound, maxInstructions: 500_000);
            if (goalMusicGateCall == 0 && native.Memory(0xE010) == 0) goalMusicGateCall = call;
            native.Write(0xE003, unchecked((byte)(initialTimer + call)));
            native.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
            if (native.Memory(0xE000) == 10) { goalCompletionCall = call; break; }
        }
        if (goalMusicGateCall == 0 || goalCompletionCall != goalMusicGateCall + profile.GoalPauseCalls - 1) mismatches++;
        native.Write(0xE054, 15); native.Write(0xE055, 1);
        // Exercise the original final pause after its native music-ended prerequisite.
        native.Write(0xE010, 0); native.Write(0xE140, 0); native.Write(0xE130, (byte)profile.DestinationUpdateCall); native.Write(0xE000, 5);
        int goalPauseCalls = 0;
        while (goalPauseCalls < 140 && native.Memory(0xE000) != 10)
        {
            native.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
            goalPauseCalls++;
        }
        if (goalPauseCalls != profile.GoalPauseCalls || native.Memory(0xE000) != 10) mismatches++;
        if (mismatches != 0 || pixelDifferences != 0)
            throw new InvalidDataException($"Native world-map audit failed: {mismatches} state mismatches and {pixelDifferences} sprite pixel differences; goal gate {goalMusicGateCall}, completion {goalCompletionCall}, pause {goalPauseCalls}.");
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllBytes(Path.Combine(outputDirectory, "world-map.vram.bin"), vram);
        File.WriteAllBytes(Path.Combine(outputDirectory, "world-map.registers.bin"), registers);
        File.WriteAllText(Path.Combine(outputDirectory, "world-map-audit.json"), JsonSerializer.Serialize(new
        {
            profile.SourceSha1, Passed = true, Width = 256, Height = 192, VramBytes = vram.Length, RegisterBytes = registers.Length,
            SetupTrace = setupTrace, SetupFrames = setupFrames, InitialTimer = initialTimer, TimerPhase = initialTimer & 7,
            InitialStatusEntrada = 0, MapFlag = 2, profile.DestinationUpdateCall, VisibleDestinationCall = profile.DestinationUpdateCall + 1,
            profile.CompletionCall, StateMismatches = mismatches, SpritePixelDifferences = pixelDifferences,
            profile.GoalPoint, profile.GoalHiddenOutlineY, profile.GoalPauseCalls, GoalPositionPassed = goalPositionPassed,
            GoalPauseAuditCalls = goalPauseCalls, GoalMusicGateCall = goalMusicGateCall, GoalCompletionCall = goalCompletionCall,
            GoalTiming = "Destination marker updates on call 88; final pause is 129 native calls after the music-ended prerequisite. Total duration depends on native music playback.",
            NodeDirectionCases = 60, SpriteAttributeSlots = new[] { 19, 20 },
            VramSha256 = Convert.ToHexString(SHA256.HashData(vram)).ToLowerInvariant(),
            RegistersSha256 = Convert.ToHexString(SHA256.HashData(registers)).ToLowerInvariant(),
            Evidence = "Native cartridge stage-clear/wipe/setup path and map routine inside MiniMsx; independent hardware and runtime presentation validation remain separate.", Trace = trace
        }, new JsonSerializerOptions { WriteIndented = true }));
        log?.Invoke("Validated native world-map setup, 224 map calls, 60 node/direction cases and sprite pixels.");
    }
}







