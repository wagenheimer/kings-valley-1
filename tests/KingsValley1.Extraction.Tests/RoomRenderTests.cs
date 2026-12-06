using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Extraction.Tests;

public class RoomRenderTests
{
    [Fact]
    public void PlacesRowsOneThroughTwentyTwoWithoutChangingHudOrFooter()
    {
        byte[] vram = Enumerable.Repeat((byte)9, 16384).ToArray();
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 4];
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        map[1][32] = 0x12;
        var table = new Dictionary<int, byte> { [0] = 0, [0x12] = 0x40 };
        var result = NativeRoomRenderer.BuildVram(vram, regs, map, 1, table);
        Assert.Equal(9, result[0x3800]);
        Assert.Equal(0x40, result[0x3820]);
        Assert.Equal(0, result[0x3821]);
        Assert.Equal(9, result[0x3AE0]);
        Assert.Equal(9, vram[0x3820]);
    }

    [Fact]
    public void ScrollViewStartsAtAnyColumnLikeNativeTickScroll()
    {
        byte[] vram = new byte[16384];
        byte[] regs = [2, 0xE2, 0x0E, 0x7F, 7, 0x76, 3, 4];
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        map[5][36] = 0x12; map[5][67] = 0x12;
        var table = new Dictionary<int, byte> { [0] = 0, [0x12] = 0x40 };
        // A view four columns into the scroll from room 1 to room 2 shows columns 36..67.
        var result = NativeRoomRenderer.BuildVramAt(vram, regs, map, 36, table);
        Assert.Equal(0x40, result[0x3800 + 5 * 32]);
        Assert.Equal(0x40, result[0x3800 + 5 * 32 + 31]);
        Assert.Equal(NativeRoomRenderer.BuildVram(vram, regs, map, 2, table), NativeRoomRenderer.BuildVramAt(vram, regs, map, 64, table));
        Assert.Throws<InvalidDataException>(() => NativeRoomRenderer.BuildVramAt(vram, regs, map, 65, table));
    }

    [Fact]
    public void RejectsUnmappedTileInsteadOfInventingArt()
    {
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        Assert.Throws<InvalidDataException>(() => NativeRoomRenderer.BuildVram(new byte[16384], new byte[8], map, 0, new Dictionary<int, byte>()));
    }
}
