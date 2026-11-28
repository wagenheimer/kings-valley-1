using KingsValley1.Extraction.Gameplay;

namespace KingsValley1.Extraction.Tests;

public class PlayerPatternTests
{
    [Fact]
    public void DecodesLiteralRunAndAddressChangeWithoutInventingPixels()
    {
        byte[] bytes = [0, 0x18, 0x82, 0x80, 0x01, 2, 0xFF, 0x80, 1, 0x18, 1, 0x40, 0];
        var result = NativePlayerPatterns.DecodeStream(bytes, 0);
        Assert.Equal(0x80, result[0]); Assert.Equal(0x40, result[1]);
        Assert.Equal(0xFF, result[2]); Assert.Equal(0xFF, result[3]);
    }
    [Fact]
    public void RejectsTruncatedLiteralAndOutOfRangeAddress()
    {
        Assert.Throws<InvalidDataException>(() => NativePlayerPatterns.DecodeStream([0, 0x18, 0x82, 1], 0));
        Assert.Throws<InvalidDataException>(() => NativePlayerPatterns.DecodeStream([0, 0x17, 1, 1, 0], 0));
    }
}
