using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxAudio.Extraction;

internal static class NativeItemAudit
{
    public static int Run(byte[] image, string output)
    {
        string hash = Convert.ToHexString(SHA1.HashData(image)).ToLowerInvariant();
        bool alternate = hash == "bbbb29b2b4e627e874107faed8445843380b0414";
        var rules = PickupRules.FromCartridge(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++) { machine.PressKey(8, 0, frame >= 420 && frame < 480); machine.Frame(30_000); }
        machine.ReleaseAllKeys();
        int patternDifferences = 0;
        foreach (HeldTool held in new[] { HeldTool.None, HeldTool.Knife, HeldTool.Pickaxe })
        {
            machine.Write(0xE144, (byte)held); machine.CallRoutine(alternate ? (ushort)0x5031 : (ushort)0x5056);
            byte[] decoded = NativePlayerPatterns.FromCartridge(image, held);
            foreach (int start in new[] { 0, 0x300 })
                for (int i = 0; i < 320; i++) if (decoded[start+i] != machine.Vram[0x1800+start+i]) patternDifferences++;
        }
        int cases = 0, failures = 0; var samples = new List<object>();
        void Check(string kind, int dx, int dy, int room = 0, HeldTool initial = HeldTool.None)
        {
            cases++;
            var obj = new NativeObject(kind, kind == "gem" ? [0x50,80,80] : [80,80], new(80,80,0));
            int[][] map = Enumerable.Range(0,24).Select(_ => new int[96]).ToArray();
            int[][] before = Enumerable.Range(0,24).Select(_ => new int[96]).ToArray();
            if (kind == "gem") { map[9][10] = 0x40; map[10][9] = 0x41; map[10][10] = 0x45; map[10][11] = 0x42; }
            else map[10][10] = kind == "knife" ? 0x31 : 0x80;
            if (kind == "knife") before[10][10] = 0x21;
            var managed = new ItemCollection([obj], map, before, rules, initial);
            foreach (var (x,y) in new[] { (10,9), (9,10), (10,10), (11,10) }) machine.Write((ushort)(0xE700+y*96+x), (byte)map[y][x]);
            for (int address = 0xE049; address <= 0xE04B; address++) machine.Write((ushort)address, 0);
            machine.Write(0xE137, (byte)(80+dy)); machine.Write(0xE139, (byte)(80+dx)); machine.Write(0xE13A, (byte)room); machine.Write(0xE144, (byte)initial);
            machine.Write(0xE1F2, 0); machine.Write(0xE1F3, 1);
            byte[] gem = [0x51,1,80,0,80,0,0,0,0];
            for (int i = 0; i < gem.Length; i++) machine.Write((ushort)(0xE1F5+i), gem[i]);
            machine.Write(0xE263, 1);
            for (int i = 0; i < 17; i++) machine.Write((ushort)(0xE264+i), 0);
            machine.Write(0xE264, (byte)(kind == "knife" ? 1 : 2));
            machine.Write(0xE266, 80); machine.Write(0xE268, 80); machine.Write(0xE269, 0); machine.Write(0xE26E, 0x21);
            machine.Write(0xE2CB, 1); machine.Write(0xE2CC, 1); machine.Write(0xE2CD, 80); machine.Write(0xE2CE, 0); machine.Write(0xE2CF, 80); machine.Write(0xE2D0, 0);
            ushort routine = kind switch { "gem" => alternate ? (ushort)0x5BF6 : (ushort)0x5C1F, "knife" => alternate ? (ushort)0x5B88 : (ushort)0x5BAD, _ => alternate ? (ushort)0x5C2C : (ushort)0x5C51 };
            machine.CallRoutine(routine);
            managed.AfterMotion(80+dx,80+dy,room);
            int nativeState = machine.Memory(kind == "gem" ? (ushort)0xE1F6 : kind == "knife" ? (ushort)0xE264 : (ushort)0xE2CC);
            int nativeScore = 0, multiplier = 1;
            for (int i = 0; i < 3; i++) { int b = machine.Memory((ushort)(0xE049+i)); nativeScore += ((b>>4)*10+(b&15))*multiplier; multiplier *= 100; }
            bool equal = managed.State(0) == nativeState && managed.Score == nativeScore && (int)managed.Held == machine.Memory(0xE144);
            if (kind == "gem") machine.CallRoutine(alternate ? (ushort)0x651D : (ushort)0x6532);
            managed.BeginUpdate();
            if (kind == "gem") equal &= managed.GemsCollected == machine.Memory(0xE1F2) && managed.State(0) == machine.Memory(0xE1F6);
            foreach (var (x,y) in new[] { (10,9), (9,10), (10,10), (11,10) }) equal &= managed.Map[y][x] == machine.Memory((ushort)(0xE700+y*96+x));
            if (!equal) { failures++; if (samples.Count < 8) samples.Add(new { Kind=kind, Dx=dx, Dy=dy, Room=room, Initial=initial, ManagedState=managed.State(0), NativeState=nativeState, ManagedScore=managed.Score, NativeScore=nativeScore, ManagedHeld=managed.Held, NativeHeld=machine.Memory(0xE144) }); }
        }
        foreach (string kind in new[] { "gem", "knife", "pickaxe" })
        {
            for (int dx = -16; dx <= 8; dx++) for (int dy = -12; dy <= 4; dy++) Check(kind,dx,dy);
            Check(kind,0,0,room:1);
            if (kind != "gem") foreach (HeldTool held in new[] { HeldTool.Knife, HeldTool.Pickaxe }) Check(kind,0,0,initial:held);
        }
        File.WriteAllText(Path.Combine(output,"item-audit.json"), JsonSerializer.Serialize(new { SourceSha1=hash, Passed=failures==0 && patternDifferences==0, Cases=cases, Failures=failures, PlayerPatternDifferences=patternDifferences, Status="Native pickup and held-sprite routine comparisons inside MiniMsx; no hardware validation or tool-use gameplay claim.", Samples=samples },new JsonSerializerOptions { WriteIndented=true }));
        Console.WriteLine($"Checked {cases} item cases; {failures} differed; {patternDifferences} player-pattern bytes differed.");
        return failures==0 && patternDifferences==0 ? 0 : 1;
    }
}
