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

    private static CustomCampaign Campaign(params string[] files) =>
        new("My campaign", LevelEdition.Cartridge, Synthetic.Sha1, [.. files]);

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

    [Fact]
    public void CampaignRoundTripsAndRejectsPathsInEntries()
    {
        var campaign = Campaign("first.kv1level", "second-level.kv1level");
        Assert.Equal(campaign.Levels, CustomCampaignFormat.Read(CustomCampaignFormat.Write(campaign)).Levels);
        Assert.Throws<InvalidDataException>(() => CustomCampaignFormat.Write(Campaign(@"..\secret.kv1level")));
        Assert.Throws<InvalidDataException>(() => CustomCampaignFormat.Write(Campaign("sub/level.kv1level")));
        Assert.Throws<InvalidDataException>(() => CustomCampaignFormat.Write(Campaign("level.txt")));
        Assert.Throws<InvalidDataException>(() => CustomCampaignFormat.Read("{\"format\":\"kingsvalley1.campaign\",\"version\":1,\"extra\":1}"u8.ToArray()));
    }

    [Fact]
    public void StoreListsLoadsAndDeletesCampaigns()
    {
        var store = new CustomLevelStore(_root);
        string level = Path.GetFileName(store.Save(Blank()));
        string path = store.SaveCampaign(Campaign(level, "missing.kv1level"));
        var stored = Assert.Single(store.ListCampaigns());
        Assert.Equal("My campaign", stored.Campaign.Name);
        var levels = store.LoadCampaignLevels(stored.Campaign);
        Assert.NotNull(levels[0]);
        Assert.Null(levels[1]);
        Assert.Single(store.List()); // campaigns are not listed as levels
        Assert.Throws<InvalidDataException>(() => store.DeleteCampaign(Path.Combine(_root, "x.kv1campaign")));
        store.DeleteCampaign(path);
        Assert.Empty(store.ListCampaigns());
    }

    [Fact]
    public void CampaignValidationFindsMissingLevelsAndUnlinkedEntries()
    {
        var first = Blank(); // its door leads to entry 2
        var lonely = Blank() with { Doors = [Blank().Doors[0] with { Destination = 1 }] };
        var issues = CampaignValidator.Validate(Campaign("a.kv1level", "b.kv1level", "c.kv1level", "d.kv1level"),
            [first, first with { Doors = [first.Doors[0] with { Destination = 1 }] }, null, lonely], Synthetic.Context);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Entry == 3);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message == "No door leads to level 4.");
        Assert.DoesNotContain(issues, i => i.Entry == 2 && i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void CampaignValidationRejectsTooManyLevelsAndForeignLevels()
    {
        var foreign = Blank() with { SourceSha1 = new string('f', 40) };
        var issues = CampaignValidator.Validate(Campaign("a.kv1level", "b.kv1level"), [Blank(), foreign],
            Synthetic.Context with { PyramidCount = 1 });
        Assert.Contains(issues, i => i.Message.StartsWith("This edition plays at most 1"));
        Assert.Contains(issues, i => i.Message == "Level 2 was made for another cartridge or disk.");
    }

    [Fact]
    public void OnlyTheLastLevelMayLeadPastTheCampaign()
    {
        var level = Blank(); // door leads to 2
        var single = CampaignValidator.Validate(Campaign("a.kv1level"), [level], Synthetic.Context);
        Assert.DoesNotContain(single, i => i.Severity == IssueSeverity.Error);
        var leadsPast = level with { Doors = [level.Doors[0] with { Destination = 5 }] };
        var pair = CampaignValidator.Validate(Campaign("a.kv1level", "b.kv1level"), [leadsPast, level], Synthetic.Context);
        Assert.Contains(pair, i => i.Severity == IssueSeverity.Error && i.Entry == 1 && i.Message.Contains("missing pyramid 5"));
    }

    [Fact]
    public void LastLevelDoorsFinishTheCampaignSoTheirTargetsDoNotCount()
    {
        var level = Blank() with { Doors = [Blank().Doors[0] with { Destination = 2 }] };
        // Entry 2 is last: its doors end the game, so nothing makes entry 1 unreachable or loops.
        Assert.Empty(CampaignValidator.UnreachableEntries([level, level]));
        Assert.DoesNotContain(CampaignValidator.Validate(Campaign("a.kv1level", "b.kv1level"), [level, level], Synthetic.Context),
            i => i.Severity == IssueSeverity.Error);
    }
}
