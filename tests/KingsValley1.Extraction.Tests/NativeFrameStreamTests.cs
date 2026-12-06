using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

public class NativeFrameStreamTests
{
    private const string Sha1 = "0123456789abcdef0123456789abcdef01234567";

    private static NativeFrameStream Sample()
    {
        byte[] start = new byte[16384]; start[10] = 7;
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 0xE0];
        var frames = new[]
        {
            new EndingFrame([new EndingSpan(100, [1, 2, 3])], regs),
            new EndingFrame([new EndingSpan(10, [9]), new EndingSpan(16383, [5])], [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 0xE4]),
        };
        return new NativeFrameStream(start, regs, frames, marker: 1, startTimer: 250, endTimer: 3);
    }

    private static void WriteAudit(string directory, string sha1, bool passed) =>
        File.WriteAllText(Path.Combine(directory, NativeFrameStream.AuditName("title-start")), $"{{\"SourceSha1\":\"{sha1}\",\"Passed\":{(passed ? "true" : "false")}}}");

    [Fact]
    public void SavedStreamLoadsWithTheSameFramesTimersAndMarker()
    {
        string directory = Directory.CreateTempSubdirectory("kv1-stream-").FullName;
        try
        {
            Sample().Save(directory, "title-start");
            WriteAudit(directory, Sha1, passed: true);
            Assert.True(NativeFrameStream.Exists(directory, "title-start"));
            var loaded = NativeFrameStream.Load(directory, "title-start", Sha1);
            Assert.Equal((2, 1, 250, 3), (loaded.Frames.Count, loaded.Marker, loaded.StartTimer, loaded.EndTimer));
            byte[] last = loaded.VramAt(1);
            Assert.Equal((9, 1, 3, 5), (last[10], last[100], last[102], last[16383]));
            Assert.Equal(7, loaded.VramAt(-1)[10]);
            Assert.Equal(0xE4, loaded.RegistersAt(1)[7]);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void StreamFromAnotherCartridgeOrAFailedAuditIsRejected()
    {
        string directory = Directory.CreateTempSubdirectory("kv1-stream-").FullName;
        try
        {
            Sample().Save(directory, "title-start");
            WriteAudit(directory, Sha1, passed: false);
            Assert.Throws<InvalidDataException>(() => NativeFrameStream.Load(directory, "title-start", Sha1));
            WriteAudit(directory, Sha1, passed: true);
            Assert.Throws<InvalidDataException>(() => NativeFrameStream.Load(directory, "title-start", new string('f', 40)));
        }
        finally { Directory.Delete(directory, true); }
    }
}
