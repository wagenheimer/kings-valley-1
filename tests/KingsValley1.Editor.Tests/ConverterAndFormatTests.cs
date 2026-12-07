using System.Text;
using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Editor.Tests;

public class ConverterAndFormatTests
{
    [Fact]
    public void CartridgeStageRoundTripsToTheSameNativeRecords()
    {
        var original = Synthetic.CartridgeStage();
        var back = LevelConverter.ToNative(Synthetic.Level());

        Assert.Equal(original.Width, back.Width);
        Assert.Equal(original.Objects.Select(o => (o.Kind, string.Join(",", o.RawBytes), o.Position)),
            back.Objects.Select(o => (o.Kind, string.Join(",", o.RawBytes), o.Position)));
        Assert.Equal(original.Doors.Select(d => (d.Exists, string.Join(",", d.RawBytes), d.Position)),
            back.Doors.Select(d => (d.Exists, string.Join(",", d.RawBytes), d.Position)));
    }

    [Fact]
    public void RoundTrippedStageAssemblesToTheSameMap()
    {
        var expected = NativeRoomAssembler.Assemble(Synthetic.CartridgeStage(), initializeKnives: true).Compose();
        var actual = NativeRoomAssembler.Assemble(LevelConverter.ToNative(Synthetic.Level()), initializeKnives: true).Compose();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ObjectsAreWrittenInNativeKindOrder()
    {
        var level = Synthetic.EmptyLevel() with
        {
            Objects = [new("stair", 0, 8, 8, 1), new("gem", 0, 16, 16, 0x50), new("mummy", 0, 24, 24, 0)]
        };
        Assert.Equal(["mummy", "gem", "stair"], LevelConverter.ToNative(level).Objects.Select(o => o.Kind));
    }

    [Fact]
    public void DocumentRoundTripsEveryField()
    {
        var level = Synthetic.Level() with { Name = "Round trip", Author = "Tester" };
        var read = CustomLevelFormat.Read(CustomLevelFormat.Write(level));

        Assert.Equal(level.Name, read.Name);
        Assert.Equal(level.Author, read.Author);
        Assert.Equal(level.Edition, read.Edition);
        Assert.Equal(level.SourceSha1, read.SourceSha1);
        Assert.Equal(level.TemplatePyramid, read.TemplatePyramid);
        Assert.Equal(level.DerivedFrom, read.DerivedFrom);
        Assert.True(level.Terrain.SameAs(read.Terrain));
        Assert.Equal(level.Doors, read.Doors);
        Assert.Equal(level.Objects, read.Objects);
    }

    [Fact]
    public void DocumentUsesHexRowsAndOneBasedTemplate()
    {
        string json = Encoding.UTF8.GetString(CustomLevelFormat.Write(Synthetic.Level()));
        Assert.Contains("\"format\": \"kingsvalley1.level\"", json);
        Assert.Contains("\"templatePyramid\": 1", json);
        Assert.Contains("\"" + string.Concat(Enumerable.Repeat("12", 64)) + "\"", json);
    }

    [Theory]
    [InlineData("\"format\": \"kingsvalley1.level\"", "\"format\": \"kingsvalley.level\"")]
    [InlineData("\"version\": 1", "\"version\": 2")]
    [InlineData("\"rooms\": 2", "\"rooms\": 4")]
    [InlineData("\"edition\": \"cartridge\"", "\"edition\": \"msx2\"")]
    [InlineData("\"kind\": \"gem\"", "\"kind\": \"coffin\"")]
    [InlineData("\"name\": \"Pyramid 01 copy\"", "\"name\": \"\"")]
    [InlineData("\"version\": 1", "\"version\": 1, \"extra\": true")]
    [InlineData("\"x\": 64", "\"x\": 400")]
    public void RejectsMalformedDocuments(string find, string replace)
    {
        string json = Encoding.UTF8.GetString(CustomLevelFormat.Write(Synthetic.Level()));
        Assert.Contains(find, json);
        byte[] broken = Encoding.UTF8.GetBytes(json.Replace(find, replace));
        Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(broken));
    }

    [Fact]
    public void RejectsNonHexTerrainAndWrongRowLength()
    {
        string json = Encoding.UTF8.GetString(CustomLevelFormat.Write(Synthetic.EmptyLevel()));
        string row = string.Concat(Enumerable.Repeat("00", 32));
        Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(Encoding.UTF8.GetBytes(json.Replace(row, "zz" + row[2..]))));
        Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(Encoding.UTF8.GetBytes(json.Replace(row, row[2..]))));
    }

    [Fact]
    public void RejectsOversizedAndNonJsonFiles()
    {
        Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(new byte[CustomLevelFormat.MaxBytes + 1]));
        Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(Encoding.UTF8.GetBytes("not json")));
    }

    [Fact]
    public void StairRecordsAreRefusedInDiskLevels()
    {
        // The disk draws its stairs into the terrain; a stair record there is not something the game can load.
        string json = Encoding.UTF8.GetString(CustomLevelFormat.Write(Synthetic.Level() with { Objects = [new LevelObject(ObjectKinds.Gem, 0, 96, 64, 0x50)] }));
        byte[] broken = Encoding.UTF8.GetBytes(json.Replace("\"kind\": \"gem\"", "\"kind\": \"stair\"").Replace("\"cartridge\"", "\"disk\""));
        Assert.Contains("stair", Assert.Throws<InvalidDataException>(() => CustomLevelFormat.Read(broken)).Message);
    }
}
