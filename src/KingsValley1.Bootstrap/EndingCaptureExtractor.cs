using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Presentation;
using Wagenheimer.MsxAudio.Extraction;

namespace KingsValley1.Bootstrap;

/// <summary>
/// Records the cartridge's native ending (game state 10) from the user's ROM. The original reaches it from
/// the GOAL map: a curtain wipe draws the night scene, Vick leaves the great pyramid, walks left and makes
/// the high ending jump, then CONGRATULATIONS / SPECIAL BONUS awards 10,000 points and a life before
/// the game returns to stage clear. Each native logic call is stored as the VRAM bytes it changed.
/// </summary>
public static class EndingCaptureExtractor
{
    private const ushort GameStatus = 0xE000, SubStatus = 0xE001, Lives = 0xE050;
    private const int EndingStatus = 10, StageClearStatus = 8, MaxFrames = 2000;

    public static void Extract(byte[] rom, string outputDirectory, Action<string>? log = null)
    {
        var native = new MiniMsx(rom) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++)
        {
            native.PressKey(8, 0, frame >= 420 && frame < 480);
            native.Frame(30_000);
        }
        native.ReleaseAllKeys();
        if (native.Memory(GameStatus) != 5 || native.Memory(0xE054) != 1 || native.Memory(0xE053) != 1)
            throw new InvalidDataException("Native ending capture did not reach a living first-stage gate.");
        // Leave pyramid 15 towards pyramid 1: the original stage-clear, wipe and GOAL map run unchanged.
        native.Write(0xE054, 15); native.Write(0xE055, 1);
        native.Write(0xE056, 4); native.Write(0xE057, 8);
        native.Write(GameStatus, StageClearStatus); native.Write(SubStatus, 0);
        int mapFrames = 0;
        while (native.Memory(GameStatus) != EndingStatus)
        {
            if (++mapFrames > MaxFrames) throw new InvalidDataException("The native GOAL map did not reach the ending state.");
            native.Frame(30_000);
        }
        byte[] start = native.Vram[..16384], registers = native.VdpRegisters[..8];
        int startScore = Score(native), startLives = native.Memory(Lives);
        byte[] previous = start.ToArray();
        var frames = new List<EndingFrame>();
        var subStatuses = new List<int>();
        int musicFrame = -1, bonusFrame = -1, livesDelta = 0, scoreDelta = 0;
        while (true)
        {
            if (frames.Count >= MaxFrames) throw new InvalidDataException("The native ending did not return to stage clear.");
            int sub = native.Memory(SubStatus), lives = native.Memory(Lives), score = Score(native);
            native.Frame(30_000);
            if (native.Memory(GameStatus) != EndingStatus)
            {
                if (native.Memory(GameStatus) != StageClearStatus)
                    throw new InvalidDataException($"The native ending left to state {native.Memory(GameStatus)}, not stage clear.");
                break;
            }
            byte[] vram = native.Vram[..16384];
            frames.Add(new EndingFrame(Diff(previous, vram), native.VdpRegisters[..8]));
            previous = vram;
            int now = native.Memory(SubStatus);
            subStatuses.Add(now);
            if (sub == 0 && now == 1) musicFrame = frames.Count - 1;
            if (sub == 4 && now == 5)
            {
                bonusFrame = frames.Count - 1;
                livesDelta = native.Memory(Lives) - lives;
                scoreDelta = Score(native) - score;
            }
        }
        var sequence = subStatuses.Where((s, i) => i == 0 || s != subStatuses[i - 1]).ToArray();
        bool passed = sequence.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) && musicFrame >= 0 && bonusFrame > musicFrame
            && scoreDelta == 10000 && livesDelta >= 1 && frames.Count > bonusFrame;
        if (!passed)
            throw new InvalidDataException($"Native ending audit failed: substates {string.Join(",", sequence)}, music {musicFrame}, bonus {bonusFrame}, score +{scoreDelta}, lives +{livesDelta}.");
        // Replaying the stream must rebuild the native final screen exactly.
        var replay = new EndingPresentation(start, registers, frames.ToArray(), musicFrame, bonusFrame);
        byte[] rebuilt = replay.VramAt(frames.Count - 1);
        if (!rebuilt.AsSpan().SequenceEqual(previous)) throw new InvalidDataException("The ending stream does not rebuild the native final frame.");
        Directory.CreateDirectory(outputDirectory);
        replay.Save(outputDirectory);
        File.WriteAllText(Path.Combine(outputDirectory, EndingPresentation.AuditName), JsonSerializer.Serialize(new
        {
            SourceSha1 = Convert.ToHexString(SHA1.HashData(rom)).ToLowerInvariant(), Passed = true, MapFrames = mapFrames,
            Frames = frames.Count, SubStatusOrder = sequence,
            SubStatusFirstFrames = sequence.Select(s => subStatuses.IndexOf(s)).ToArray(),
            MusicFrame = musicFrame, MusicId = 11, BonusFrame = bonusFrame, BonusSoundId = 10,
            ScoreDelta = scoreDelta, LivesDelta = livesDelta, StartScore = startScore, StartLives = startLives,
            ChangedBytes = frames.Sum(f => f.Spans.Sum(s => s.Bytes.Length)),
            StartSha256 = Convert.ToHexString(SHA256.HashData(start)).ToLowerInvariant(),
            FinalSha256 = Convert.ToHexString(SHA256.HashData(previous)).ToLowerInvariant(),
            Evidence = "Native cartridge GOAL map, ending state 10 and its return to stage clear inside MiniMsx; one stored frame per native logic call."
        }, new JsonSerializerOptions { WriteIndented = true }));
        log?.Invoke($"Validated native ending: {frames.Count} calls, bonus on call {bonusFrame + 1}.");
    }

    private static int Score(MiniMsx m)
    {
        int Bcd(byte b) => (b >> 4) * 10 + (b & 15);
        return Bcd(m.Memory(0xE04B)) * 10000 + Bcd(m.Memory(0xE04A)) * 100 + Bcd(m.Memory(0xE049));
    }

    internal static EndingSpan[] Diff(byte[] before, byte[] after)
    {
        var spans = new List<EndingSpan>();
        for (int i = 0; i < after.Length; i++)
        {
            if (before[i] == after[i]) continue;
            int end = i;
            // Merge changes separated by short unchanged runs to keep the stream compact.
            for (int gap = 0; end + 1 < after.Length && gap < 4; )
            {
                end++;
                if (before[end] != after[end]) gap = 0; else gap++;
            }
            while (before[end] == after[end]) end--;
            spans.Add(new EndingSpan(i, after[i..(end + 1)]));
            i = end;
        }
        return spans.ToArray();
    }
}
