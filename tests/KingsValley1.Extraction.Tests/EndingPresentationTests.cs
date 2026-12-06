using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

public sealed class EndingPresentationTests : IDisposable
{
    private const string Sha1 = "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kv1-ending-" + Guid.NewGuid().ToString("N"));

    public EndingPresentationTests() => Directory.CreateDirectory(_directory);
    public void Dispose() => Directory.Delete(_directory, true);

    private static EndingPresentation Sample()
    {
        byte[] start = new byte[16384], regs = [2, 0xE2, 0x0E, 0xFF, 3, 0x76, 3, 1];
        start[100] = 7;
        var frames = new[]
        {
            new EndingFrame([new EndingSpan(100, [8, 9])], regs),
            new EndingFrame([], regs),
            new EndingFrame([new EndingSpan(16383, [5]), new EndingSpan(0, [1])], regs),
            new EndingFrame([new EndingSpan(101, [4])], regs),
        };
        return new EndingPresentation(start, regs, frames, musicFrame: 0, bonusFrame: 2);
    }

    private void WriteAudit(string sha1, bool passed = true) =>
        File.WriteAllText(Path.Combine(_directory, EndingPresentation.AuditName), $"{{\"SourceSha1\":\"{sha1}\",\"Passed\":{(passed ? "true" : "false")}}}");

    [Fact]
    public void VramAtAppliesEveryFrameUpToTheRequestedCall()
    {
        var ending = Sample();
        Assert.Equal(7, ending.VramAt(-1)[100]);
        Assert.Equal(new byte[] { 8, 9 }, ending.VramAt(0)[100..102]);
        var last = ending.VramAt(3);
        Assert.Equal(new byte[] { 1, 5, 8, 4 }, new[] { last[0], last[16383], last[100], last[101] });
        Assert.Equal(7, ending.Start[100]);
    }

    [Fact]
    public void SavedStreamLoadsBackIdentically()
    {
        var ending = Sample();
        ending.Save(_directory); WriteAudit(Sha1);
        Assert.True(EndingPresentation.Exists(_directory));
        var loaded = EndingPresentation.Load(_directory, Sha1);
        Assert.Equal(ending.Frames.Count, loaded.Frames.Count);
        Assert.Equal((0, 2), (loaded.MusicFrame, loaded.BonusFrame));
        for (int frame = -1; frame < ending.Frames.Count; frame++) Assert.Equal(ending.VramAt(frame), loaded.VramAt(frame));
    }

    [Fact]
    public void LoadRejectsAnotherCartridgeAFailedAuditAndTrailingData()
    {
        Sample().Save(_directory);
        WriteAudit("0000000000000000000000000000000000000000");
        Assert.Throws<InvalidDataException>(() => EndingPresentation.Load(_directory, Sha1));
        WriteAudit(Sha1, passed: false);
        Assert.Throws<InvalidDataException>(() => EndingPresentation.Load(_directory, Sha1));
        WriteAudit(Sha1);
        File.AppendAllText(Path.Combine(_directory, EndingPresentation.FramesName), "x");
        Assert.Throws<InvalidDataException>(() => EndingPresentation.Load(_directory, Sha1));
    }

    [Fact]
    public void SequenceRaisesMusicAndBonusOnTheirNativeCallsOnly()
    {
        var sequence = new EndingSequence(Sample());
        var music = new List<int>(); var bonus = new List<int>();
        while (!sequence.Complete)
        {
            sequence.Step();
            if (sequence.MusicStarted) music.Add(sequence.Calls);
            if (sequence.BonusAwarded) bonus.Add(sequence.Calls);
        }
        Assert.Equal(new[] { 1 }, music);
        Assert.Equal(new[] { 3 }, bonus);
        Assert.Equal(4, sequence.Calls);
        sequence.Step();
        Assert.Equal(4, sequence.Calls);
    }

    [Fact]
    public void SeekRebuildsTheSameScreenAsStepping()
    {
        var data = Sample();
        var seeked = new EndingSequence(data); seeked.Seek(3);
        Assert.Equal(data.VramAt(2), seeked.Vram);
        Assert.Throws<ArgumentOutOfRangeException>(() => seeked.Seek(5));
    }
}
