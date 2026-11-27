using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

public class DesktopDataTests
{
    [Theory]
    [InlineData(1024, 848, 4, 0, 40)]
    [InlineData(3840, 2160, 10, 640, 120)]
    public void KeepsNativeSquarePixelsAndTenPixelFramePadding(int width, int height, int scale, int x, int y)
    {
        var layout = NativeViewport.Fit(width, height);
        Assert.Equal(scale, layout.Scale); Assert.Equal(x, layout.X); Assert.Equal(y, layout.Y);
        Assert.Equal(256 * scale, layout.Width); Assert.Equal(192 * scale, layout.Height);
    }

    [Fact]
    public void RejectsCaptureTamperingAndPathTraversal()
    {
        string dir = Path.Combine(Path.GetTempPath(), "kv1-capture-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            byte[] data = [1, 2, 3]; File.WriteAllBytes(Path.Combine(dir, "test.bin"), data);
            void Manifest(string file) => File.WriteAllText(Path.Combine(dir, "room-audit.json"), JsonSerializer.Serialize(new
            {
                Passed = true, SourceSha1 = "source", Files = new[] { new { File = file, Sha256 = Convert.ToHexString(SHA256.HashData(data)) } }
            }));
            Manifest("test.bin");
            var capture = VerifiedCaptureFiles.Open(dir, "source");
            Assert.Equal(data, capture.Read("test.bin"));
            File.WriteAllBytes(Path.Combine(dir, "test.bin"), [9]);
            Assert.Throws<InvalidDataException>(() => VerifiedCaptureFiles.Open(dir, "source"));
            Manifest("../outside.bin");
            Assert.Throws<InvalidDataException>(() => VerifiedCaptureFiles.Open(dir, "source"));
        }
        finally { Directory.Delete(dir, true); }
    }
}
