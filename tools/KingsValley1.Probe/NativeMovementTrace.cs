using System.Text.Json;
using System.Security.Cryptography;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeMovementTrace
{
    public static int Run(byte[] image, string output)
    {
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        bool ready = false; int bootFrame;
        for (bootFrame = 0; bootFrame < 2400; bootFrame++)
        {
            machine.PressKey(8, 0, bootFrame >= 420 && bootFrame < 480);
            machine.Frame(30_000);
            if (machine.Memory(0xE000) == 5 && machine.Memory(0xE053) == 1 && machine.Memory(0xE132) == 0 && (machine.Memory(0xE002) & 0x40) != 0)
            { ready = true; break; }
        }
        if (!ready) { Console.Error.WriteLine("Native player-ready gate was not reached; no movement claim is valid."); return 1; }
        var trace = new List<object>();
        for (int frame = 0; frame < 300; frame++)
        {
            machine.ReleaseAllKeys();
            string input = "idle";
            if (frame is >= 30 and < 120) { machine.PressKey(8, 7, true); input = "right"; }
            if (frame is >= 120 and < 210) { machine.PressKey(8, 4, true); input = "left"; }
            if (frame is >= 210 and < 240) { machine.PressKey(8, 0, true); input = "jump"; }
            if (frame is >= 240 and < 270) { machine.PressKey(8, 0, true); machine.PressKey(8, 7, true); input = "jump-right"; }
            machine.Frame(30_000);
            trace.Add(new { Frame = frame, Input = input, Timer = machine.Memory(0xE003), GameStatus = machine.Memory(0xE000), Alive = machine.Memory(0xE053), PlayerStatus = machine.Memory(0xE134), Facing = machine.Memory(0xE136), Y = machine.Memory(0xE137), XFraction = machine.Memory(0xE138), X = machine.Memory(0xE139), Room = machine.Memory(0xE13A), SpeedFraction = machine.Memory(0xE13B), SpeedWhole = machine.Memory(0xE13C), HeldItem = machine.Memory(0xE144) });
        }
        File.WriteAllText(Path.Combine(output, "movement-trace.json"), JsonSerializer.Serialize(new { SourceSha1 = Convert.ToHexString(SHA1.HashData(image)), ReadyAtProbeFrame = bootFrame, Status = "Native memory observations inside MiniMsx only. Probe frames and budgets are not independently validated hardware timing. Deaths and status transitions remain in the trace. No managed movement or collision model is claimed.", machine.Warnings, Trace = trace }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Recorded {trace.Count} native player observations after the ready gate.");
        return 0;
    }
}
