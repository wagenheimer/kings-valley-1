using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Extraction.Tests;

public class Screen2Tests
{
    [Fact]
    public void DecodesThreeIndependentPatternAndColorBanks()
    {
        byte[] vram = new byte[16384];
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 4];
        for (int third = 0; third < 3; third++)
        {
            vram[0x3800 + third * 256] = 1;
            vram[0x2000 + third * 2048 + 8] = 0x80;
            vram[third * 2048 + 8] = (byte)(((third + 2) << 4) | 1);
        }
        var pixels = Tms9918.DecodeScreen2(vram, regs);
        for (int third = 0; third < 3; third++)
        {
            Assert.Equal(third + 2, pixels[third * 64 * 256]);
            Assert.Equal(1, pixels[third * 64 * 256 + 1]);
        }
    }

    [Fact]
    public void ResolvesBackdropWithoutMutatingVram()
    {
        byte[] vram = new byte[16384];
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 4];
        Assert.Equal(0, Tms9918.DecodeScreen2(vram, regs)[0]);
        Assert.Equal(4, Tms9918.DecodeScreen2(vram, regs, true)[0]);
        Assert.All(vram, b => Assert.Equal(0, b));
    }

    [Fact]
    public void RejectsTruncatedVramAndRegisters()
    {
        Assert.Throws<ArgumentException>(() => Tms9918.DecodeScreen2(new byte[16383], new byte[8]));
        Assert.Throws<ArgumentException>(() => Tms9918.DecodeSprites(new byte[16384], new byte[7]));
    }
}
