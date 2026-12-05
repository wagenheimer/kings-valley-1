using System.Collections.Immutable;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Editor.Tests;

/// <summary>Hand-built stages. No cartridge, disk or extraction bytes are used by the editor tests.</summary>
internal static class Synthetic
{
    public const string Sha1 = "0123456789abcdef0123456789abcdef01234567";

    public static readonly ValidationContext Context = new(15, new HashSet<int> { 0x00, 0x12 }, 6);

    /// <summary>Two rooms with a floor, a platform for the stair, one door, a gem, a stair and a mummy, packed as the cartridge packs them.</summary>
    public static NativeStage CartridgeStage()
    {
        int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[64]).ToArray();
        for (int x = 0; x < 64; x++) terrain[20][x] = 0x12;
        for (int x = 10; x < 32; x++) terrain[12][x] = 0x12;
        NativeDoor[] doors =
        [
            new(0, true, [152, 40, 0x21], new(152, 40, 0), 2, 1),
            new(1, false, [255], null, null, null), new(2, false, [255], null, null, null), new(3, false, [255], null, null, null)
        ];
        NativeObject[] objects =
        [
            new("mummy", [64, 48 | 1, 2], new(64, 48, 1)),
            new("gem", [0x50, 96, 64], new(96, 64, 0)),
            new("stair", [152, 80 | 1], new(152, 80, 0))
        ];
        return new(0, 0, 64, [], terrain, doors, objects);
    }

    public static CustomLevel Level() => LevelConverter.FromNative(CartridgeStage(), LevelEdition.Cartridge, Sha1, 0);

    public static CustomLevel EmptyLevel(int rooms = 1) => new("Empty", "", LevelEdition.Cartridge, Sha1, 0, null,
        TerrainGrid.Empty(rooms), ImmutableArray<LevelDoor>.Empty, ImmutableArray<LevelObject>.Empty);
}
