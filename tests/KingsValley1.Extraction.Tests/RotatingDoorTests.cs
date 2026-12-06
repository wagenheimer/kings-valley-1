using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Tests;

public class RotatingDoorTests
{
    private static readonly byte[] StepRoutine =
    [
        0x3A, 0x03, 0xE0, 0xE6, 0x07, 0xC0, 0xE5, 0xDD, 0xE1, 0xDD, 0x7E, 0x06, 0xDD, 0x34, 0x06, 0xFE, 0x05, 0x28, 0x31,
        0x87, 0x87, 0x87, 0x47, 0xDD, 0x7E, 0x05, 0xFE, 0x08, 0x78, 0x28, 0x03, 0x3E, 0x20, 0x90, 0x11
    ];

    private static byte[] SyntheticCartridge(int routineOffset, int tableAddress)
    {
        var rom = new byte[16384];
        StepRoutine.CopyTo(rom, routineOffset);
        rom[routineOffset + StepRoutine.Length] = (byte)tableAddress;
        rom[routineOffset + StepRoutine.Length + 1] = (byte)(tableAddress >> 8);
        for (int i = 0; i < RotatingDoorProfile.TableLength; i++) rom[tableAddress - 0x4000 + i] = (byte)(0xA0 + i);
        return rom;
    }

    [Fact]
    public void CartridgeProfileReadsTheTableNamedByTheStepRoutine()
    {
        var profile = RotatingDoorProfile.FromCartridge(SyntheticCartridge(0x294B, 0x6A7B));
        Assert.False(profile.ComparesRoom);
        Assert.Equal(Enumerable.Range(0, 40).Select(i => (byte)(0xA0 + i)), profile.Patterns);
    }

    [Fact]
    public void MissingStepRoutineIsRejected() =>
        Assert.Throws<InvalidDataException>(() => RotatingDoorProfile.FromCartridge(new byte[16384]));

    private static NativeObject Door(int room) => new("rotatingDoor", [4, 80, 80], new(80, 80, room));

    [Fact]
    public void CartridgeActivationComparesOnlyTheLowByteOfX()
    {
        var profile = new RotatingDoorProfile(new byte[40], ComparesRoom: false);
        // Door in room 1 at X 80, height 4 (Y offset 16); facing right pushes from X 72.
        Assert.True(new RotatingDoorAction(Door(1), profile).Request(72, 96, 2));
        Assert.True(new RotatingDoorAction(Door(1), profile).Request(256 + 72, 96, 2));
        Assert.False(new RotatingDoorAction(Door(1), profile).Request(256 + 73, 96, 2));
    }

    [Fact]
    public void DiskActivationAlsoRequiresTheDoorsRoom()
    {
        var profile = new RotatingDoorProfile(new byte[40], ComparesRoom: true);
        Assert.False(new RotatingDoorAction(Door(1), profile).Request(72, 96, 2));
        Assert.True(new RotatingDoorAction(Door(1), profile).Request(256 + 72, 96, 2));
    }

    [Fact]
    public void AnimationShowsTableFramesThenTurnsTheCollisionTiles()
    {
        var patterns = Enumerable.Range(0, 40).Select(i => (byte)i).ToArray();
        var door = new RotatingDoorAction(Door(0), new RotatingDoorProfile(patterns, ComparesRoom: false));
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        Assert.True(door.Request(72, 96, 2));
        Assert.True(door.Step(0, map));
        Assert.Equal(0, door.VisualTiles[(10, 10)]);
        Assert.Equal(7, door.VisualTiles[(11, 13)]);
        for (int tick = 8; tick <= 40; tick += 8) door.Step(tick, map);
        Assert.False(door.Active);
        Assert.Empty(door.VisualTiles);
        for (int row = 10; row < 14; row++) { Assert.Equal(0x52, map[row][10]); Assert.Equal(0x53, map[row][11]); }
    }

    [Fact]
    public void SixteenthBlockedStepActivatesTheDoorWithoutAdvancingTheFrame()
    {
        int[][] map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        Array.Fill(map[14], 0x12);
        for (int row = 10; row < 14; row++) { map[row][10] = 0x50; map[row][11] = 0x51; }
        var profile = new MotionProfile(168, [4, 2, 0], new byte[10]);
        var player = new PlayerMotion(map, profile, 64, 96, allowRotatingDoors: true);
        var requests = new List<(int X, int Y, int Facing)>();
        player.RotatingDoorRequested += (x, y, f) => requests.Add((x, y, f));
        int frameBefore = -1;
        for (int tick = 0; tick < 60 && requests.Count == 0; tick++) { frameBefore = player.Frame; player.Step(8, HeldTool.None, tick); }
        Assert.Single(requests);
        Assert.Equal(6, player.Status);
        Assert.Equal(frameBefore, player.Frame);
    }
}
