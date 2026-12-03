using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Stages;
using KingsValley1.Extraction.Rooms;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Bootstrap;

public static class RoomCaptureExtractor
{
    public static void Extract(byte[] image, string output, Action<string>? log = null, bool includeReviews = false)
    {
        Directory.CreateDirectory(output);
        var inventory = NativeStageExtractor.Extract(image);
        bool alternate = inventory.SourceSha1 == "bbbb29b2b4e627e874107faed8445843380b0414";
        ushort loadGraphics = alternate ? (ushort)0x4FC9 : (ushort)0x4FEE;
        ushort setup = alternate ? (ushort)0x6A90 : (ushort)0x6AA3;
        ushort initializeKnives = alternate ? (ushort)0x57DA : (ushort)0x57FF;
        ushort draw = alternate ? (ushort)0x5D31 : (ushort)0x5D54;
        var tiles = NativeRoomRenderer.ReadTileTable(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        {
            machine.PressKey(8, 0, frame >= 420 && frame < 480);
            machine.Frame(30_000);
        }
        machine.ReleaseAllKeys();
        if(machine.Memory(0xE000)!=5 || machine.Memory(0xE054)!=1 || machine.Memory(0xE053)!=1)
            throw new InvalidDataException("The cartridge did not reach the verified living first-stage capture gate.");
        int nativeSat = (machine.VdpRegisters[5] & 127) << 7;
        int nativePatterns = (machine.VdpRegisters[6] & 7) << 11;
        File.WriteAllBytes(Path.Combine(output, "first-room-native-sat.bin"), machine.Vram[nativeSat..(nativeSat+128)]);
        File.WriteAllBytes(Path.Combine(output, "first-room-native-sprite-patterns.bin"), machine.Vram[nativePatterns..(nativePatterns+2048)]);
        File.WriteAllBytes(Path.Combine(output, "first-room-native-sprites.indices.bin"), Tms9918.DecodeSprites(machine.Vram, machine.VdpRegisters));
        var results = new List<object>();
        int failures = 0;
        for (int index = 0; index < inventory.Stages.Length; index++)
        {
            log?.Invoke($"Preparing pyramid {index+1} of {inventory.Stages.Length}.");
            machine.Write(0xE000, 4); machine.Write(0xE055, (byte)(index+1));
            machine.CallRoutine(loadGraphics, maxInstructions: 500_000);
            machine.CallRoutine(setup, maxInstructions: 500_000);
            var assembly = NativeRoomAssembler.Assemble(inventory.Stages[index]);
            var composed = assembly.Compose();
            int mapDifferences = 0;
            var mapSamples = new List<object>();
            for (int y = 1; y <= 22; y++)
                for (int x = 0; x < inventory.Stages[index].Width; x++)
                    if (machine.Memory((ushort)(0xE700+y*96+x)) != composed[y][x])
                    {
                        mapDifferences++;
                        if (mapSamples.Count < 12) mapSamples.Add(new { X=x, Y=y, Native=machine.Memory((ushort)(0xE700+y*96+x)), Rebuilt=composed[y][x] });
                    }
            machine.CallRoutine(initializeKnives, maxInstructions: 500_000);
            var withKnives = NativeRoomAssembler.Assemble(inventory.Stages[index], initializeKnives: true);
            composed = withKnives.Compose();
            int knifeMapDifferences = 0;
            for (int y = 1; y <= 22; y++)
                for (int x = 0; x < inventory.Stages[index].Width; x++)
                    if (machine.Memory((ushort)(0xE700+y*96+x)) != composed[y][x]) knifeMapDifferences++;
            for (int room = 0; room < inventory.Stages[index].Width/32; room++)
            {
                machine.CallRoutine(draw, de: (ushort)(0xE760+room*32), maxInstructions: 500_000);
                byte[] native = machine.Vram[..16384], regs = machine.VdpRegisters[..8];
                byte[] rebuilt = NativeRoomRenderer.BuildVram(native, regs, composed, room, tiles);
                byte[] nativePixels = Tms9918.DecodeScreen2(native, regs, true);
                byte[] rebuiltPixels = Tms9918.DecodeScreen2(rebuilt, regs, true);
                int differences = nativePixels.Where((value, i) => value != rebuiltPixels[i]).Count();
                if (differences != 0 || mapDifferences != 0 || knifeMapDifferences != 0) failures++;
                string stem = $"pyramid-{index+1:D2}-room-{room:D2}";
                File.WriteAllBytes(Path.Combine(output, stem+".vram.bin"), rebuilt);
                File.WriteAllBytes(Path.Combine(output, stem+".registers.bin"), regs);
                var clean = NativeRoomRenderer.BuildVram(native, regs, assembly.Background, room, tiles);
                File.WriteAllBytes(Path.Combine(output, stem+"-clean.vram.bin"), clean);
                File.WriteAllText(Path.Combine(output, stem+"-layers.json"), JsonSerializer.Serialize(withKnives.Layers));
                if (includeReviews && index == 0 && room == 0)
                {
                    var displayed = NativeRoomRenderer.BuildVram(native, regs, withKnives.Compose(), room, tiles);
                    WriteRgb(Path.Combine(output, "first-room-with-items.rgb"), Tms9918.DecodeScreen2(displayed, regs, true));
                    WriteRgb(Path.Combine(output, "first-room-clean.rgb"), Tms9918.DecodeScreen2(clean, regs, true));
                    int gem = Array.FindIndex(inventory.Stages[index].Objects, o => o.Kind == "gem");
                    var collected = NativeRoomRenderer.BuildVram(native, regs, withKnives.Compose(new HashSet<int> { gem }), room, tiles);
                    WriteRgb(Path.Combine(output, "first-room-gem-collected.rgb"), Tms9918.DecodeScreen2(collected, regs, true));
                }
                results.Add(new { Pyramid = index+1, Room = room, MapDifferences = mapDifferences, KnifeMapDifferences = knifeMapDifferences, PixelDifferences = differences, MapSamples = mapSamples });
            }
        }
        File.WriteAllText(Path.Combine(output, "room-audit.json"), JsonSerializer.Serialize(new { inventory.SourceSha1, SourceSha256 = Convert.ToHexString(SHA256.HashData(image)), Passed = failures == 0,
            SetupRoutine = setup, LoadGraphicsRoutine = loadGraphics, DrawRoutine = draw, KnifeRoutine = initializeKnives,
            Files = Directory.EnumerateFiles(output).Order().Select(path => new { File = Path.GetFileName(path), Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) }).ToArray(), Status = "Static native-setup map and SCREEN 2 background comparison inside MiniMsx. Includes native grounded-knife initialization. Actors, exit animation and independent reference validation remain separate.", machine.Warnings, Results = results }, new JsonSerializerOptions { WriteIndented = true }));
        if(failures!=0) throw new InvalidDataException($"Native room validation failed in {failures} comparisons.");
        log?.Invoke($"Validated {results.Count} room backgrounds.");
    }

    private static void WriteRgb(string path, byte[] indices)
    {
        byte[] rgb = new byte[indices.Length*3];
        for (int i = 0; i < indices.Length; i++)
        {
            var color = Tms9918.Palette[indices[i]];
            rgb[3*i] = color.R; rgb[3*i+1] = color.G; rgb[3*i+2] = color.B;
        }
        File.WriteAllBytes(path, rgb);
    }
}
