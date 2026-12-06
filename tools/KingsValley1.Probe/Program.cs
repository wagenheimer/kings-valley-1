using System.Security.Cryptography;
using System.Text.Json;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxGraphics.Video;

if (args.Length != 2 && !(args.Length == 3 && args[2] is "--audit-stages" or "--audit-rooms" or "--trace-movement" or "--audit-motion" or "--audit-items" or "--trace-tools" or "--audit-pickaxe" or "--audit-knives" or "--audit-mummies" or "--audit-death" or "--audit-animation" or "--audit-extra-life" or "--audit-exits" or "--audit-rotation" or "--audit-demo" or "--audit-scroll" or "--audit-entry" or "--audit-traps" or "--walkthrough-exits" or "--audit-expanded" or "--audit-expanded-traps" or "--audit-expanded-death" or "--audit-expanded-scroll" or "--audit-expanded-ending")) { Console.Error.WriteLine("Usage: KingsValley1.Probe <raw-rom> <new-output-directory> [--audit-stages|--audit-rooms|--trace-movement|--audit-motion|--audit-items|--trace-tools|--audit-pickaxe|--audit-knives|--audit-mummies|--audit-death|--audit-animation|--audit-extra-life|--audit-exits|--audit-rotation|--audit-demo|--audit-scroll|--audit-entry|--audit-traps|--walkthrough-exits]"); return 2; }
byte[] image = File.ReadAllBytes(args[0]);
string hash = Convert.ToHexString(SHA1.HashData(image)).ToLowerInvariant();
string[] allowed = ["dda0d1bf4da8b159d08add8b7f4dc75da3e6e242", "bbbb29b2b4e627e874107faed8445843380b0414", "43dc3911b9a336bb7b17bdbe6e48464e01f2c425", "a4383f789482a9e868a9f136aa722129673c2a81"];
if (!(args.Length==3 && args[2] is "--audit-expanded" or "--audit-expanded-traps" or "--audit-expanded-death" or "--audit-expanded-scroll" or "--audit-expanded-ending" && KingsValley1.Extraction.Disks.ExpandedDisk.Matches(image)) && (image.Length != 16384 || !allowed.Contains(hash))) { Console.Error.WriteLine("This research probe only accepts the four inventoried 16 KiB images."); return 2; }
string output = Path.GetFullPath(args[1]);
if (Directory.Exists(output) || File.Exists(output)) { Console.Error.WriteLine("Output already exists; use a new directory to preserve earlier evidence."); return 2; }
Directory.CreateDirectory(output);
if (args.Length == 3) return args[2] switch
{
    "--audit-expanded-death" => ExpandedDeathAudit.Run(image,output),
    "--audit-expanded-traps" => ExpandedTrapAudit.Run(image,output),
    "--audit-expanded-scroll" => ExpandedScrollAudit.Run(image,output),
    "--audit-expanded-ending" => ExpandedEndingAudit.Run(image,output),
    "--audit-expanded" => ExpandedRuntimeAudit.Run(image,output),
    "--audit-rooms" => NativeRoomAudit.Run(image, output),
    "--audit-demo" => NativeDemoAudit.Run(image, output),
    "--audit-scroll" => NativeScrollAudit.Run(image, output),
    "--audit-entry" => NativeEntryAudit.Run(image, output),
    "--audit-traps" => NativeTrapAudit.Run(image, output),
    "--trace-movement" => NativeMovementTrace.Run(image, output),
    "--audit-motion" => NativeMotionAudit.Run(image, output),
    "--audit-items" => NativeItemAudit.Run(image, output),
    "--trace-tools" => NativeToolTrace.Run(image, output),
    "--audit-pickaxe" => NativePickaxeAudit.Run(image, output),
    "--audit-knives" => NativeKnifeAudit.Run(image, output),
    "--audit-mummies" => NativeMummyAudit.Run(image, output),
    "--audit-death" => NativeDeathAudit.Run(image, output),
    "--audit-animation" => NativeAnimationAudit.Run(image, output),
    "--audit-extra-life" => NativeExtraLifeAudit.Run(image, output),
    "--audit-exits" => NativeExitAudit.Run(image, output),
    "--audit-rotation" => NativeRotationAudit.Run(image, output),
    "--walkthrough-exits" => ManagedExitWalkthrough.Run(image, output),
    _ => NativeStageAudit.Run(image, output)
};
var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
var terrainWrites = new Dictionary<int, byte>();
machine.RamWriteHook = (address, value, pc) =>
{
    // First terrain writes during native Pyramid 01 setup, before object overlays.
    if (address >= 0xE700 && address < 0xE700 + 22 * 96 && value is 0 or 0x12
        && machine.Memory(0xE000) == 4 && machine.Memory(0xE054) == 1)
        terrainWrites.TryAdd(address, value);
};
machine.Boot(200_000);
var captures = new List<object>();
for (int frame = 0; frame <= 900; frame++)
{
    // Scripted research input; frame numbers are probe parameters, not measured game timing.
    machine.PressKey(8, 0, frame >= 420 && frame < 480);
    machine.Frame(30_000);
    if (frame % 60 != 0) continue;
    string stem = $"frame-{frame:D4}";
    byte[] vram = machine.Vram[..0x4000];
    byte[] regs = machine.VdpRegisters[..8];
    File.WriteAllBytes(Path.Combine(output, stem + ".vram.bin"), vram);
    File.WriteAllBytes(Path.Combine(output, stem + ".registers.bin"), regs);
    byte[] background = Tms9918.DecodeScreen2(vram, regs, true);
    byte[] sprites = Tms9918.DecodeSprites(vram, regs);
    byte[] rgb = new byte[256 * 192 * 3];
    for (int i = 0; i < background.Length; i++)
    {
        var color = Tms9918.Palette[sprites[i] == 0 ? background[i] : sprites[i]];
        rgb[3*i] = color.R; rgb[3*i+1] = color.G; rgb[3*i+2] = color.B;
    }
    File.WriteAllBytes(Path.Combine(output, stem + ".rgb"), rgb);
    captures.Add(new { Frame = frame, Pc = machine.Pc, Registers = Convert.ToHexString(regs), VramSha256 = Convert.ToHexString(SHA256.HashData(vram)), NonzeroVramBytes = vram.Count(b => b != 0) });
}
File.WriteAllText(Path.Combine(output, "terrain-write-evidence.json"), JsonSerializer.Serialize(terrainWrites.OrderBy(kv => kv.Key).Select(kv => new { Address = kv.Key, Value = kv.Value }), new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(new { SourceSha1 = hash, Status = "Research captures only; not independently validated against hardware or openMSX.", Width = 256, Height = 192, RefreshRate = machine.RefreshRate, BootBudget = 200000, FrameBudget = 30000, Input = "SPACE held on probe frames 420..479", machine.Warnings, Captures = captures }, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Saved {captures.Count} native VRAM/register snapshots to {output}");
return 0;


