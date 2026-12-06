using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

/// <summary>A snapshot taken mid-action and restored into a fresh object must step on identically.</summary>
public class SnapshotTests
{
    private static int[][] Floor()
    {
        var map = Enumerable.Range(0, 24).Select(_ => new int[96]).ToArray();
        Array.Fill(map[11], 0x12);
        return map;
    }

    private static MummyProfile Mummy() => new([0x5F, 0x59, 0xA4, 0xA8, 0xBA], [3, 3, 0, 0, 3], [3, 0, 1, 0, 3], new byte[11],
        [4, 2, 2, 2, 1, 1, 2, 0, 1, 1, 0, 0], new(8, 24, 8, 24), true);

    private static KnifeProfile Knife() => new(true, [-5, -2, -1, 0, 0, 1, 2, 5], new byte[] { 1, 2, 3, 4, 5 });

    private static T JsonRoundTrip<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

    [Fact]
    public void MummyRestoredMidPatrolMatchesTheOriginalEveryTick()
    {
        var map = Floor();
        var original = new MummyActor(map, Mummy(), 100, 72, 1, status: 7, timer: 2, control: 8, frame: 2);
        for (int tick = 0; tick < 90; tick++) original.Step(tick, 40, 72, 0);

        var copy = new MummyActor(map, Mummy(), 100, 72, 1);
        copy.Restore(JsonRoundTrip(original.Capture()));
        for (int tick = 90; tick < 400; tick++)
        {
            original.Step(tick, 40, 72, 0);
            copy.Step(tick, 40, 72, 0);
            Assert.Equal(original.Capture(), copy.Capture(), new SnapshotComparer<MummySnapshot>());
        }
    }

    [Fact]
    public void PlayerRestoredMidJumpLandsExactlyLikeTheOriginal()
    {
        var profile = new MotionProfile(168, [4, 2, 1, 0], [0, 0, 0]);
        var original = new PlayerMotion(Floor(), profile, 100, 72);
        original.Step(16 | 8);
        original.Step(8);
        Assert.Equal(1, original.Status);

        var copy = new PlayerMotion(Floor(), profile, 0, 0);
        copy.Restore(JsonRoundTrip(original.Capture()));
        for (int tick = 0; tick < 40; tick++)
        {
            original.Step(8);
            copy.Step(8);
            Assert.Equal((original.X, original.Y, original.Status, original.Frame), (copy.X, copy.Y, copy.Status, copy.Frame));
        }
    }

    [Fact]
    public void KnifeRestoredInFlightKeepsItsLaunchAndTiles()
    {
        var mapA = Floor();
        var mapB = Floor();
        var original = new KnifeFlight(mapA, Knife(), 100, 72, 0, 2);
        for (int tick = 0; tick < 6; tick++) original.Step(tick);
        Assert.Equal(5, original.Status);

        var copy = KnifeFlight.FromSnapshot(mapB, Knife(), JsonRoundTrip(original.Capture()));
        Assert.Equal(original.VisualTiles, copy.VisualTiles);
        for (int tick = 6; tick < 300 && original.Status != 1; tick++)
        {
            original.Step(tick);
            copy.Step(tick);
            Assert.Equal((original.Status, original.X, original.Y, original.Counter), (copy.Status, copy.X, copy.Y, copy.Counter));
        }
        Assert.Equal(mapA.Select(r => r.ToArray()), mapB.Select(r => r.ToArray()));
    }

    [Fact]
    public void SmallStateMachinesRoundTrip()
    {
        var life = new PlayerLifeCycle(new DeathProfile(3, new(new(8, 24, 8, 24)), 5, new byte[9]));
        life.TryDie(); life.Step();
        var lifeCopy = new PlayerLifeCycle(new DeathProfile(3, new(new(8, 24, 8, 24)), 5, new byte[9]));
        lifeCopy.Restore(JsonRoundTrip(life.Capture()));
        Assert.Equal(life.Capture(), lifeCopy.Capture());

        var extra = new ExtraLifeRules();
        extra.ObserveScore(12_000);
        var extraCopy = new ExtraLifeRules();
        extraCopy.Restore(JsonRoundTrip(extra.Capture()));
        Assert.False(extraCopy.ObserveScore(15_000));
        Assert.True(extraCopy.ObserveScore(31_000) == extra.ObserveScore(31_000));
    }

    [Fact]
    public void SaveWithoutDetailStillDeserializes()
    {
        var state = new SessionSaveState(new string('a', 40), 0, 0, 0, 0, 4, 0, 0, 0, 0, [], 10, 20, 0, 0, 1, 1,
            HeldTool.None, 0, [], [[0]]);
        string json = JsonSerializer.Serialize(state).Replace(",\"Detail\":null", "");
        Assert.DoesNotContain("Detail", json);
        Assert.Null(JsonSerializer.Deserialize<SessionSaveState>(json)!.Detail);
    }

    /// <summary>Records holding arrays compare by reference; compare their JSON instead.</summary>
    private sealed class SnapshotComparer<T> : IEqualityComparer<T>
    {
        public bool Equals(T? x, T? y) => JsonSerializer.Serialize(x) == JsonSerializer.Serialize(y);
        public int GetHashCode(T obj) => JsonSerializer.Serialize(obj).GetHashCode();
    }
}
