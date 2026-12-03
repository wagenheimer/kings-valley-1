using KingsValley1.Extraction.Gameplay;

namespace KingsValley1.Extraction.Tests;

public class RoomAnimationTests
{
    [Fact]
    public void NativeTimerHoldsEachColorForTwoCallsAndRepeatsAfterEight()
    {
        var animation = new NativeRoomAnimation([0x10, 0xf0, 0xa0, 0xa0], [0x16, 0xf6, 0xa6, 0xa6]);
        byte[] vram = new byte[16384], regs = [2, 0xe0, 6, 0xff, 3, 0x36, 7, 1];
        byte[] expected = [0x10, 0x10, 0xf0, 0xf0, 0xa0, 0xa0, 0xa0, 0xa0, 0x10];
        for (int tick = 0; tick < expected.Length; tick++)
        {
            animation.Apply(vram, regs, tick);
            for (int bank = 0; bank < 3; bank++)
            {
                Assert.All(vram[(bank * 0x800 + 0x288)..(bank * 0x800 + 0x2a0)], b => Assert.Equal(expected[tick], b));
                Assert.All(vram[(bank * 0x800 + 0x2e5)..(bank * 0x800 + 0x2e8)], b => Assert.Equal((byte)(expected[tick] | 6), b));
            }
        }
    }

    [Fact]
    public void DirtyResultReflectsActualColorChangesAndPreservesOtherVram()
    {
        var animation = new NativeRoomAnimation([0x10, 0xf0, 0xa0, 0xa0], [0x16, 0xf6, 0xa6, 0xa6]);
        byte[] vram = Enumerable.Repeat((byte)0x55, 16384).ToArray(), regs = new byte[8];
        Assert.True(animation.Apply(vram, regs, 0));
        Assert.False(animation.Apply(vram, regs, 1));
        Assert.True(animation.Apply(vram, regs, 2));
        Assert.Equal(81, vram.Count(b => b != 0x55));
        Assert.True(animation.Apply(vram, regs, 4));
        Assert.False(animation.Apply(vram, regs, 6));
    }
}
