using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Bootstrap;

public static class ExpandedMapExtractor
{
    public static void Extract(ExpandedDisk disk, string outputDirectory, Action<string>? log = null)
    {
        var profile = WorldMapProfile.FromExpandedDisk(disk);
        byte expectedBackdrop = disk.Program[0x8467];
        var pages = new List<(byte[] Vram, byte[] Registers)>(4);
        foreach (int startPyramid in new[] { 1, 16, 31, 46 })
        {
            var m = ExpandedDiskMachine.Create(disk);
            ExpandedDiskMachine.PrepareMapVideo(m);
            m.Write(0xD854, (byte)startPyramid);
            m.Write(0xD855, (byte)(startPyramid + 1));
            m.Write(0xD856, 4);
            m.Write(0xD857, 8);
            m.Write(0xD800, 5);
            m.Write(0xD80D, 0);
            m.Write(0xD803, 0);
            m.CallRoutine(0xBBFC, maxInstructions: 500_000);
            byte[] vram = m.Vram[..16384], regs = m.VdpRegisters[..8];
            if (regs[7] != expectedBackdrop)
                throw new InvalidDataException("Expanded world-map capture retained an unexpected backdrop register.");
            pages.Add((vram, regs));
        }

        int mismatches = 0, pixelDifferences = 0;
        byte[] Expected(int pyramid, int direction, bool incoming, byte color)
        {
            var point = profile.Nodes[pyramid - 1];
            int index = profile.ArrowIndex(direction);
            var offset = profile.ArrowOffsets[index];
            return [point.Y, point.X, profile.OutlinePattern, color,
                unchecked((byte)(point.Y + offset.Y)), unchecked((byte)(point.X + offset.X)),
                (incoming ? profile.IncomingPatterns : profile.OutgoingPatterns)[index], color];
        }

        void AuditSequence(int src, int dst, int inDir, int outDir, bool boundary)
        {
            var m = ExpandedDiskMachine.Create(disk);
            ExpandedDiskMachine.PrepareMapVideo(m);
            m.Write(0xD854, (byte)src);
            m.Write(0xD855, (byte)dst);
            m.Write(0xD856, (byte)inDir);
            m.Write(0xD857, (byte)outDir);
            m.Write(0xD800, 5);
            m.Write(0xD80D, 0);
            m.Write(0xD803, 0);
            m.CallRoutine(0xBBFC, maxInstructions: 500_000);
            int sat = (m.VdpRegisters[5] & 127) << 7;
            int outSlot = outDir switch { 1 => 0, 2 => 1, 4 => 2, 8 => 3, _ => throw new InvalidDataException("Invalid outgoing direction.") };
            var door = new NativeDoor(outSlot, true, [], new(0, 0, 0), dst, inDir);
            var seq = new WorldMapSequence(profile, 0, src, door);
            seq.Step();
            for (int i = 0; i < 33; i++) seq.Step();
            seq.Step();
            if (seq.Phase != WorldMapPhase.Showing) mismatches++;

            byte[] bgVram = pages[(src - 1) / 15].Vram;
            byte[] bgRegs = pages[(src - 1) / 15].Registers;
            for (int call = 1; call <= profile.CompletionCall; call++)
            {
                byte timer = unchecked((byte)call);
                m.Write(0xD803, timer);
                m.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
                seq.Step();
                byte color = profile.Colors[timer & 7];
                bool ramDest = call >= profile.DestinationUpdateCall;
                byte[] ram = Expected(ramDest ? dst : src, ramDest ? inDir : outDir, ramDest, color);
                byte[] displayed = Expected(seq.DisplayDestination ? dst : src, seq.DisplayDestination ? inDir : outDir, seq.DisplayDestination, color);
                bool equal = Enumerable.Range(0, 8).All(i => m.Memory((ushort)(0xD8FC + i)) == ram[i] && m.Vram[sat + 19 * 4 + i] == displayed[i]);
                equal &= m.Memory(0xD930) == call;
                if (boundary)
                    equal &= (m.Memory(0xD800) == 13) == (call == profile.CompletionCall);
                else
                    equal &= (m.Memory(0xD80D) != 0) == (call == profile.CompletionCall);
                if (seq.BackgroundPage != ((call >= profile.DestinationUpdateCall ? dst : src) - 1) / 15) mismatches++;
                if (call == profile.DestinationUpdateCall)
                {
                    bgVram = pages[seq.BackgroundPage].Vram;
                    bgRegs = pages[seq.BackgroundPage].Registers;
                }
                if (!m.Vram[..0x1800].SequenceEqual(bgVram[..0x1800]) || !m.Vram[0x3800..0x3B00].SequenceEqual(bgVram[0x3800..0x3B00]))
                    mismatches++;
                if (!equal) mismatches++;
                byte[] expectedVram = bgVram.ToArray();
                displayed.CopyTo(expectedVram, sat + 19 * 4);
                if (seq.PageMarker is { } pageMarker)
                {
                    byte[] markerBytes = [pageMarker.Y, pageMarker.X, pageMarker.Pattern, pageMarker.Color];
                    markerBytes.CopyTo(expectedVram, sat + 21 * 4);
                    if (!m.Vram[(sat + 21 * 4)..(sat + 22 * 4)].SequenceEqual(markerBytes)) mismatches++;
                }
                byte[] expectedPixels = Tms9918.DecodeSprites(expectedVram, bgRegs);
                byte[] actualPixels = Tms9918.DecodeSprites(m.Vram, m.VdpRegisters);
                pixelDifferences += expectedPixels.Where((value, index) => value != actualPixels[index]).Count();
            }
        }

        AuditSequence(1, 2, 4, 8, boundary: false);
        AuditSequence(15, 16, 4, 8, boundary: true);
        AuditSequence(30, 31, 4, 8, boundary: true);
        AuditSequence(45, 46, 4, 8, boundary: true);

        // Exercise all 60 nodes x 4 incoming directions in MiniMsx.
        var machine = ExpandedDiskMachine.Create(disk);
        machine.Write(0xD854, 1); machine.Write(0xD855, 2); machine.Write(0xD856, 4); machine.Write(0xD857, 8);
        machine.CallRoutine(0xBBFC, maxInstructions: 500_000);
        for (int pyramid = 1; pyramid <= 60; pyramid++)
            foreach (int direction in new[] { 1, 2, 4, 8 })
            {
                machine.Write(0xD854, 1); machine.Write(0xD855, (byte)pyramid); machine.Write(0xD856, (byte)direction);
                machine.Write(0xD930, (byte)(profile.DestinationUpdateCall - 1)); machine.Write(0xD80D, 0); machine.Write(0xD800, 5);
                machine.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
                byte[] expected = Expected(pyramid, direction, true, profile.Colors[machine.Memory(0xD803) & 7]);
                if (Enumerable.Range(0, 8).Any(i => machine.Memory((ushort)(0xD8FC + i)) != expected[i])) mismatches++;
            }

        // Verify GOAL marker and music-gated ending timing (60 -> 1).
        machine.Write(0xD854, 60); machine.Write(0xD855, 1); machine.Write(0xD856, 1); machine.Write(0xD857, 8);
        machine.CallRoutine(0xBBFC, maxInstructions: 500_000);
        int goalArrowY = unchecked((byte)(profile.GoalPoint.Y + profile.ArrowOffsets[0].Y));
        int goalArrowX = unchecked((byte)(profile.GoalPoint.X + profile.ArrowOffsets[0].X));
        machine.Write(0xD930, (byte)(profile.DestinationUpdateCall - 1)); machine.Write(0xD800, 5);
        machine.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
        bool goalPositionPassed = machine.Memory(0xD8FC) == profile.GoalHiddenOutlineY && machine.Memory(0xD900) == goalArrowY && machine.Memory(0xD901) == goalArrowX && machine.Memory(0xD902) == profile.IncomingPatterns[0];
        if (!goalPositionPassed) mismatches++;

        machine.CallRoutine(0x8EB5, a: 0x20, maxInstructions: 500_000);
        machine.CallRoutine(0x8F4E, maxInstructions: 500_000);
        foreach (ushort address in new ushort[] { 0xD812, 0xD820, 0xD82E }) machine.Write(address, 0);
        machine.CallRoutine(0x8EB5, a: 0x9C, maxInstructions: 500_000);
        machine.Write(0xD854, 60); machine.Write(0xD855, 1); machine.Write(0xD930, 0);
        machine.Write(0xD940, 0); machine.Write(0xD800, 5); machine.Write(0xD80D, 0);
        int goalMusicGateCall = 0, goalCompletionCall = 0;
        for (int call = 1; call <= 1200; call++)
        {
            machine.CallRoutine(0x8F4E, maxInstructions: 500_000);
            if (goalMusicGateCall == 0 && machine.Memory(0xD810) == 0) goalMusicGateCall = call;
            machine.Write(0xD803, unchecked((byte)call));
            machine.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
            if (machine.Memory(0xD800) == 10) { goalCompletionCall = call; break; }
        }
        if (goalMusicGateCall == 0 || goalCompletionCall != goalMusicGateCall + profile.GoalPauseCalls - 1) mismatches++;

        var goalDoor = new NativeDoor(3, true, [], new(0, 0, 0), 1, 1);
        var goalSeq = new WorldMapSequence(profile, 0, 60, goalDoor, goalMusicGateCall);
        goalSeq.Step();
        for (int i = 0; i < 33; i++) goalSeq.Step();
        goalSeq.Step();
        for (int call = 1; call <= goalCompletionCall; call++)
        {
            goalSeq.Step();
            if (call < goalCompletionCall && goalSeq.Complete) mismatches++;
        }
        if (!goalSeq.Complete || !goalSeq.IsGoal || goalSeq.BackgroundPage != 3) mismatches++;

        // Audit every existing exit link across all 60 disk stages.
        int exitLinkCases = 0;
        foreach (var stage in disk.Stages)
            foreach (var door in stage.Doors.Where(d => d.Exists))
            {
                var nativeDoor = new NativeDoor(door.Slot, true, door.RawBytes.Select(b => (int)b).ToArray(), new(door.Y, door.X, door.Room), door.Destination, door.Direction);
                var linkSeq = new WorldMapSequence(profile, 0, stage.Number, nativeDoor, goalMusicGateCall);
                linkSeq.Step();
                for (int i = 0; i < 33; i++) linkSeq.Step();
                linkSeq.Step();
                if (linkSeq.BackgroundPage != (stage.Number - 1) / 15) mismatches++;
                for (int i = 0; i < profile.DestinationUpdateCall; i++) linkSeq.Step();
                if (linkSeq.DisplayDestination) mismatches++;
                bool expectedGoal = stage.Number == 60 && door.Destination == 1;
                if (linkSeq.IsGoal != expectedGoal || linkSeq.BackgroundPage != (expectedGoal ? 3 : (door.Destination - 1) / 15)) mismatches++;
                linkSeq.Step();
                if (!linkSeq.DisplayDestination) mismatches++;
                exitLinkCases++;
            }

        if (mismatches != 0 || pixelDifferences != 0)
            throw new InvalidDataException($"Expanded world-map audit failed: {mismatches} mismatches and {pixelDifferences} sprite pixel differences.");

        Directory.CreateDirectory(outputDirectory);
        var pageEntries = new List<object>(4);
        for (int i = 0; i < 4; i++)
        {
            string vramFile = $"world-map-page-{i + 1:D2}.vram.bin";
            string regFile = $"world-map-page-{i + 1:D2}.registers.bin";
            File.WriteAllBytes(Path.Combine(outputDirectory, vramFile), pages[i].Vram);
            File.WriteAllBytes(Path.Combine(outputDirectory, regFile), pages[i].Registers);
            pageEntries.Add(new
            {
                Page = i + 1,
                StartPyramid = i * 15 + 1,
                EndPyramid = (i + 1) * 15,
                VramSha256 = Convert.ToHexString(SHA256.HashData(pages[i].Vram)).ToLowerInvariant(),
                RegistersSha256 = Convert.ToHexString(SHA256.HashData(pages[i].Registers)).ToLowerInvariant()
            });
        }
        File.WriteAllText(Path.Combine(outputDirectory, "world-map-audit.json"), JsonSerializer.Serialize(new
        {
            SourceSha1 = ExpandedDisk.Sha1,
            Passed = true,
            Width = 256,
            Height = 192,
            Pages = pageEntries,
            profile.DestinationUpdateCall,
            VisibleDestinationCall = profile.DestinationUpdateCall + 1,
            profile.CompletionCall,
            profile.GoalPoint,
            profile.GoalHiddenOutlineY,
            profile.GoalPauseCalls,
            GoalPositionPassed = goalPositionPassed,
            GoalMusicGateCall = goalMusicGateCall,
            GoalCompletionCall = goalCompletionCall,
            NodeDirectionCases = 240,
            ExitLinkCases = exitLinkCases,
            StateMismatches = mismatches,
            SpritePixelDifferences = pixelDifferences
        }, new JsonSerializerOptions { WriteIndented = true }));
        log?.Invoke("Validated expanded 4-page world map, group boundaries, 240 node/direction cases and all exit links.");
    }
}
