namespace KingsValley1.Editor.Tests;

public class ValidatorAndStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kv1-editor-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void SyntheticLevelHasNoIssues() =>
        Assert.Empty(LevelValidator.Validate(Synthetic.Level(), Synthetic.Context));

    [Fact]
    public void MissingDoorIsAnError()
    {
        var issues = LevelValidator.Validate(Synthetic.Level() with { Doors = [] }, Synthetic.Context);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Message.Contains("No exit door"));
        Assert.True(LevelValidator.HasErrors(issues));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    public void DoorDestinationMustExist(int destination)
    {
        var level = Synthetic.Level();
        level = level with { Doors = [level.Doors[0] with { Destination = destination }] };
        Assert.Contains(LevelValidator.Validate(level, Synthetic.Context), i => i.Message.Contains("missing pyramid"));
    }

    [Fact]
    public void DoorThatLeavesItsRoomIsAnError()
    {
        var level = Synthetic.Level();
        level = level with { Doors = [level.Doors[0] with { X = 240 }] };
        Assert.Contains(LevelValidator.Validate(level, Synthetic.Context), i => i.Message.Contains("does not fit"));
    }

    [Fact]
    public void StairWithoutAFloorIsLocated()
    {
        var level = Synthetic.Level();
        // Remove the platform the stair climbs to.
        var terrain = level.Terrain;
        for (int x = 10; x < 32; x++) terrain = terrain.With(x, 12, 0);
        var issue = Assert.Single(LevelValidator.Validate(level with { Terrain = terrain }, Synthetic.Context),
            i => i.Severity == IssueSeverity.Error);
        Assert.Equal("A stair never reaches a floor.", issue.Message);
        Assert.Equal((0, 10, 19), (issue.Room, issue.CellX, issue.CellY));
    }

    [Fact]
    public void UndrawableTileIsAnError()
    {
        var level = Synthetic.Level();
        level = level with { Terrain = level.Terrain.With(33, 5, 0x77) };
        var issue = Assert.Single(LevelValidator.Validate(level, Synthetic.Context));
        Assert.Equal((IssueSeverity.Error, 1, 1, 5), (issue.Severity, issue.Room, issue.CellX, issue.CellY));
    }

    [Fact]
    public void GemlessCrowdedAndOverlappingLevelsOnlyWarn()
    {
        var level = Synthetic.Level();
        var mummy = level.Objects.Single(o => o.Kind == "mummy");
        level = level with { Objects = [.. Enumerable.Repeat(mummy, 7), level.Objects.Single(o => o.Kind == "stair")] };
        var issues = LevelValidator.Validate(level, Synthetic.Context);
        Assert.False(LevelValidator.HasErrors(issues));
        Assert.Contains(issues, i => i.Message.StartsWith("No gems"));
        Assert.Contains(issues, i => i.Message.StartsWith("Two objects"));
        Assert.Contains(issues, i => i.Message.StartsWith("7 mummies"));
    }

    [Fact]
    public void StairInADiskLevelIsAnError()
    {
        var level = Synthetic.Level() with { Edition = LevelEdition.Expanded };
        Assert.Contains(LevelValidator.Validate(level, Synthetic.Context), i => i.Message == "This edition has no stair.");
    }

    [Fact]
    public void CartridgeLevelsKeepRotatingDoorsAndTrapWalls()
    {
        // Cartridge pyramid 2 has rotating doors and seven pyramids have trap walls: a copy must stay valid.
        var level = Synthetic.Level();
        level = level with
        {
            Objects = level.Objects.Add(new LevelObject(ObjectKinds.RotatingDoor, 1, 80, 136, 0x02))
                .Add(new LevelObject(ObjectKinds.TrapWall, 0, 40, 40, 0))
        };
        Assert.DoesNotContain(LevelValidator.Validate(level, Synthetic.Context), i => i.Message.StartsWith("This edition has no"));
        var reloaded = CustomLevelFormat.Read(CustomLevelFormat.Write(level));
        Assert.Equal(level.Objects.Length, reloaded.Objects.Length);
        Assert.Contains(ObjectKinds.RotatingDoor, ObjectKinds.For(LevelEdition.Cartridge));
        Assert.Contains(ObjectKinds.TrapWall, ObjectKinds.For(LevelEdition.Cartridge));
    }

    [Fact]
    public void StoreSavesAtomicallyListsAndLoads()
    {
        var store = new CustomLevelStore(_root);
        var level = Synthetic.Level() with { Name = "My Tomb!" };
        string path = store.Save(level);

        Assert.Equal(Path.Combine(store.Directory, "my-tomb.kv1level"), path);
        Assert.Single(Directory.GetFiles(store.Directory));
        Assert.Equal("My Tomb!", store.Load(path).Name);
        Assert.Equal("My Tomb!", Assert.Single(store.List()).Name);
    }

    [Fact]
    public void StoreNeverOverwritesAnotherLevelWithTheSameName()
    {
        var store = new CustomLevelStore(_root);
        string first = store.Save(Synthetic.Level());
        string second = store.Save(Synthetic.Level());
        Assert.NotEqual(first, second);
        Assert.EndsWith("-2.kv1level", second);
        Assert.Equal(second, store.Save(Synthetic.Level() with { Name = "Renamed" }, second));
    }

    [Fact]
    public void StoreWillNotWriteOutsideItsFolder()
    {
        var store = new CustomLevelStore(_root);
        string outside = Path.Combine(_root, "elsewhere.kv1level");
        string saved = store.Save(Synthetic.Level(), outside);
        Assert.False(File.Exists(outside));
        Assert.StartsWith(store.Directory, saved);
    }

    [Fact]
    public void StoreSkipsDamagedFilesWhenListing()
    {
        var store = new CustomLevelStore(_root);
        store.Save(Synthetic.Level());
        File.WriteAllText(Path.Combine(store.Directory, "broken.kv1level"), "{");
        Assert.Single(store.List());
    }

    [Theory]
    [InlineData("  ", "level")]
    [InlineData("Pyramid 03 copy", "pyramid-03-copy")]
    [InlineData("../../etc", "etc")]
    public void FileNamesAreSafe(string name, string expected) =>
        Assert.Equal(expected, CustomLevelStore.SafeFileName(name));
}
