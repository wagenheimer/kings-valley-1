using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxGraphics.Video;

internal static class NativeAnimationAudit
{
    public static int Run(byte[] image, string output)
    {
        var animation = NativeRoomAnimation.FromCartridge(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        {
            machine.PressKey(8, 0, frame >= 420 && frame < 480);
            machine.Frame(30_000);
        }
        machine.ReleaseAllKeys();
        byte[] baseline = machine.Vram[..16384], registers = machine.VdpRegisters[..8];
        int failures = 0;
        var samples = new List<object>();
        for (int timer = 0; timer < 256; timer++)
        {
            baseline.CopyTo(machine.Vram, 0);
            byte[] rebuilt = (byte[])baseline.Clone();
            machine.Write(0xE003, (byte)timer);
            machine.CallRoutine(0x4BE4, maxInstructions: 100_000);
            bool dirty = animation.Apply(rebuilt, registers, timer);
            int byteDifferences = Enumerable.Range(0, 16384).Count(i => machine.Vram[i] != rebuilt[i]);
            byte[] nativePixels = Tms9918.DecodeScreen2(machine.Vram, registers, true);
            byte[] rebuiltPixels = Tms9918.DecodeScreen2(rebuilt, registers, true);
            int pixelDifferences = nativePixels.Where((value, i) => value != rebuiltPixels[i]).Count();
            if (byteDifferences != 0 || pixelDifferences != 0) failures++;
            samples.Add(new { Timer = timer, Phase = NativeRoomAnimation.PhaseAt(timer), Dirty = dirty, ByteDifferences = byteDifferences, PixelDifferences = pixelDifferences });
        }
        File.WriteAllText(Path.Combine(output, "animation-audit.json"), JsonSerializer.Serialize(new
        {
            SourceSha1 = Convert.ToHexString(SHA1.HashData(image)).ToLowerInvariant(),
            Passed = failures == 0, Routine = "4BE4", TimerAddress = "E003", Cases = 256, Failures = failures,
            Status = "All native timer values compared against direct cartridge routine execution in MiniMsx, over entire VRAM and decoded SCREEN 2 pixels. Independent hardware/openMSX timing validation remains separate.",
            machine.Warnings, Results = samples
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Compared 256 native room-animation timer values; {failures} comparisons failed.");
        return failures == 0 ? 0 : 1;
    }
}
