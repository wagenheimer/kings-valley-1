using KingsValley1.Extraction.Gameplay;

namespace KingsValley1.Editor.Tests;

public class Phase3Tests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kv1-editor-p3-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    // Synthetic physics: a walking speed and a small symmetric jump arc, not the cartridge's measured values.
    private static readonly MotionProfile Motion = new(168, [-4, -4, -4, -2, -2, 0, 0, 2, 2, 4, 4, 4], new byte[10]);
    private static readonly PickupRules Pickup = new(5, 17, 1, 9);

    private static CustomLevel Blank() => LevelTemplates.Blank(LevelEdition.Cartridge, Synthetic.Sha1, 0, 15);

    [Fact]
    public void GemOnTheEntryFloorIsReachable()
    {
        var level = Blank() with { Objects = [new LevelObject(ObjectKinds.Gem, 0, 20 * 8 + 16, 19 * 8 + 8, 0)] };
        var report = ReachabilityAnalyzer.Analyze(level, Motion, Pickup);
        Assert.Empty(report.UnreachableGems);
        Assert.True(report.StandingPlaces > 1);
    }

    [Fact]
    public void GemSealedInBricksIsReported()
    {
        var level = Blank();
        var terrain = level.Terrain;
        for (int x = 18; x <= 26; x++) { terrain = terrain.With(x, 3, 0x12).With(x, 9, 0x12); }
        for (int y = 3; y <= 9; y++) { terrain = terrain.With(18, y, 0x12).With(26, y, 0x12); }
        var sealedGem = new LevelObject(ObjectKinds.Gem, 0, 22 * 8 + 16, 7 * 8 + 8, 0);
        level = level with { Terrain = terrain, Objects = [sealedGem] };
        var report = ReachabilityAnalyzer.Analyze(level, Motion, Pickup);
        Assert.Equal(sealedGem, Assert.Single(report.UnreachableGems));
    }
}
