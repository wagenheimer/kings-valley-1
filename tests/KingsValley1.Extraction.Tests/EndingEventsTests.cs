using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

public class EndingEventsTests
{
    private const string Sha1 = "906f91a8e86dfaf2d2321c27b5b5565b4a67c090";

    private static EndingPresentation DiskLike()
    {
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 0xE0];
        var frames = Enumerable.Range(0, 6).Select(i => new EndingFrame([new EndingSpan(i, [(byte)(i + 1)])], regs)).ToArray();
        return new EndingPresentation(new byte[16384], regs, frames, musicFrame: 1, bonusFrame: -1)
        {
            Events = new EndingEvents(TimerFrame: 2, Sounds: new() { [1] = [19], [4] = [5, 22] })
        };
    }

    [Fact]
    public void DiskEndingWithoutBonusSavesAndLoadsItsEvents()
    {
        string directory = Directory.CreateTempSubdirectory("kv1-ending-").FullName;
        try
        {
            DiskLike().Save(directory);
            File.WriteAllText(Path.Combine(directory, EndingPresentation.AuditName), $"{{\"SourceSha1\":\"{Sha1}\",\"Passed\":true}}");
            var loaded = EndingPresentation.Load(directory, Sha1);
            Assert.Equal((-1, 2), (loaded.BonusFrame, loaded.Events!.TimerFrame));
            Assert.Equal([5, 22], loaded.Events.Sounds[4]);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void SequenceReportsTheRecordedSoundsTimerAndNoBonus()
    {
        var sequence = new EndingSequence(DiskLike());
        var observed = new List<(int[] Sounds, bool Timer, bool Bonus)>();
        while (!sequence.Complete) { sequence.Step(); observed.Add((sequence.Sounds, sequence.TimerRunning, sequence.BonusAwarded)); }
        Assert.Equal([[], [19], [], [], [5, 22], []], observed.Select(o => o.Sounds));
        Assert.Equal([false, false, true, true, true, true], observed.Select(o => o.Timer));
        Assert.DoesNotContain(observed, o => o.Bonus);
    }
}
