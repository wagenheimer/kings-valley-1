using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Tests;
public class WorldMapSequenceTests
{
    private static WorldMapProfile Profile()=>new("test",Enumerable.Range(1,15).Select(i=>new MapPoint((byte)(i*10),(byte)(i*10+20))).ToArray(),[1,2,3,4,5,6,7,8],Enumerable.Range(1,4).Select(i=>new MapArrowOffset((sbyte)i,(sbyte)(i+1))).ToArray(),[10,11,12,13],[20,21,22,23],5,88,224,0);
    private static WorldMapSequence Flow()=>new(Profile(),10,1,new NativeDoor(3,true,[72,120,36],new(72,120,0),2,4));
    private static void Open(WorldMapSequence flow)
    {
        flow.Step();Assert.Equal(11,flow.Timer);Assert.Equal(0,flow.Sound);
        for(int i=0;i<33;i++)flow.Step();
        Assert.Equal(WorldMapPhase.Setup,flow.Phase);Assert.Equal(11,flow.Timer);
        flow.Step();Assert.Equal(12,flow.Timer);Assert.Equal(17,flow.Sound);
        Assert.Equal(WorldMapPhase.Showing,flow.Phase);Assert.False(flow.ActorsVisible);
    }
    [Fact]
    public void GoalUsesItsOwnMarkerAndMusicGateInsteadOfTheRegular224CallLimit()
    {
        var profile=Profile() with { GoalPoint=new(151,123),GoalHiddenOutlineY=195,GoalPauseCalls=129 };
        var flow=new WorldMapSequence(profile,10,15,new NativeDoor(3,true,[72,120,20],new(72,120,0),1,4),100);
        Open(flow);
        for(int i=0;i<224;i++)flow.Step();
        Assert.False(flow.Complete);Assert.Equal((byte)195,flow.Outline.Y);
        Assert.Equal((byte)152,flow.Arrow.Y);Assert.Equal((byte)125,flow.Arrow.X);
        for(int i=0;i<4;i++)flow.Step();
        Assert.True(flow.Complete);Assert.True(flow.IsGoal);Assert.Equal(228,flow.Calls);
    }
    [Fact]
    public void WipeFreezesTimerAndDestinationBecomesVisibleAfterNativeRamUpdate()
    {
        var flow=Flow();Open(flow);
        for(int i=0;i<88;i++)flow.Step();
        Assert.Equal(88,flow.Calls);Assert.False(flow.DisplayDestination);
        Assert.Equal(new MapMarker(10,30,5,Profile().Colors[flow.Timer&7]),flow.Outline);
        flow.Step();Assert.True(flow.DisplayDestination);
        Assert.Equal(new MapMarker(20,40,5,Profile().Colors[flow.Timer&7]),flow.Outline);
        Assert.Equal(new MapMarker(23,44,22,Profile().Colors[flow.Timer&7]),flow.Arrow);
    }
    [Fact]
    public void NativeMapLasts224CallsThenWipesWithoutAdvancingTheWorldTimer()
    {
        var flow=Flow();Open(flow);
        for(int i=0;i<224;i++)flow.Step();
        Assert.Equal(WorldMapPhase.BeginArrival,flow.Phase);Assert.True(flow.MapVisible);
        flow.Step();int timer=flow.Timer;
        for(int i=0;i<32;i++)flow.Step();
        Assert.False(flow.Complete);Assert.Equal(32,flow.WipeColumns);
        flow.Step();Assert.True(flow.Complete);Assert.Equal(timer,flow.Timer);
    }
    [Fact]
    public void CustomCampaignMovesTheGoalToItsLastLevel()
    {
        var profile=new WorldMapProfile("test",Enumerable.Range(1,60).Select(i=>new MapPoint((byte)(i+10),(byte)(i+20))).ToArray(),[1,2,3,4,5,6,7,8],Enumerable.Range(1,4).Select(i=>new MapArrowOffset((sbyte)i,(sbyte)(i+1))).ToArray(),[10,11,12,13],[20,21,22,23],5,88,224,0);
        var toFirst=new NativeDoor(0,true,[72,120,20],new(72,120,0),1,1);
        Assert.True(new WorldMapSequence(profile,0,3,toFirst,0,goalPyramid:3).IsGoal);
        Assert.False(new WorldMapSequence(profile,0,3,toFirst).IsGoal);
        Assert.False(new WorldMapSequence(profile,0,60,toFirst,0,goalPyramid:3).IsGoal);
    }
    [Fact]
    public void SixtyNodeCampaignSwitchesBackgroundOnUpdateCallAndGoalOnlyAtSixty()
    {
        var profile=new WorldMapProfile("test",Enumerable.Range(1,60).Select(i=>new MapPoint((byte)(i+10),(byte)(i+20))).ToArray(),[1,2,3,4,5,6,7,8],Enumerable.Range(1,4).Select(i=>new MapArrowOffset((sbyte)i,(sbyte)(i+1))).ToArray(),[10,11,12,13],[20,21,22,23],5,88,224,0) with { GoalPoint=new(151,115),GoalHiddenOutlineY=195,GoalPauseCalls=129 };
        var boundary=new WorldMapSequence(profile,10,15,new NativeDoor(3,true,[72,120,36],new(72,120,0),16,4),167);
        Open(boundary);
        Assert.False(boundary.IsGoal);
        for(int i=0;i<87;i++)boundary.Step();
        Assert.Equal(0,boundary.BackgroundPage);Assert.False(boundary.DisplayDestination);
        boundary.Step();
        Assert.Equal(88,boundary.Calls);
        Assert.Equal(1,boundary.BackgroundPage);Assert.False(boundary.DisplayDestination);
        boundary.Step();
        Assert.True(boundary.DisplayDestination);

        var goal=new WorldMapSequence(profile,10,60,new NativeDoor(3,true,[72,120,20],new(72,120,0),1,1),167);
        Open(goal);
        Assert.True(goal.IsGoal);
        for(int i=0;i<224;i++)goal.Step();
        Assert.False(goal.Complete);
        Assert.Equal(3,goal.BackgroundPage);
        Assert.Equal((byte)195,goal.Outline.Y);
        for(int i=0;i<71;i++)goal.Step();
        Assert.True(goal.Complete);Assert.Equal(295,goal.Calls);
    }
    [Fact]
    public void FourPageWorldMapPresentationLoadsAndValidatesPageHashes()
    {
        string dir=Path.Combine(Path.GetTempPath(),"kv1-map-pres-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var pages=new List<object>();
            for(int i=1;i<=4;i++)
            {
                byte[] vram=new byte[16384];vram[0]=(byte)i;
                byte[] regs=new byte[8];regs[7]=0xE0;regs[0]=(byte)i;
                File.WriteAllBytes(Path.Combine(dir,$"world-map-page-{i:D2}.vram.bin"),vram);
                File.WriteAllBytes(Path.Combine(dir,$"world-map-page-{i:D2}.registers.bin"),regs);
                pages.Add(new { Page=i, VramSha256=Convert.ToHexString(SHA256.HashData(vram)).ToLowerInvariant(), RegistersSha256=Convert.ToHexString(SHA256.HashData(regs)).ToLowerInvariant() });
            }
            File.WriteAllText(Path.Combine(dir,"world-map-audit.json"),JsonSerializer.Serialize(new { SourceSha1=ExpandedDisk.Sha1, Passed=true, GoalMusicGateCall=167, GoalPositionPassed=true, Pages=pages }));
            var loaded=WorldMapPresentation.Load(dir,ExpandedDisk.Sha1);
            Assert.Equal(4,loaded.Pages.Length);Assert.Equal(167,loaded.GoalMusicGateCall);
            Assert.Equal(3,loaded.Page(2).Vram[0]);
            File.WriteAllBytes(Path.Combine(dir,"world-map-page-02.vram.bin"),new byte[16384]);
            Assert.Throws<InvalidDataException>(()=>WorldMapPresentation.Load(dir,ExpandedDisk.Sha1));
        }
        finally { Directory.Delete(dir,true); }
    }
}
