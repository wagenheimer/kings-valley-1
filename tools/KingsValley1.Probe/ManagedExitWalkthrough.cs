using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Presentation;
using KingsValley1.Extraction.Stages;
internal static class ManagedExitWalkthrough
{
    public static int Run(byte[] image,string output)
    {
        string rooms=Path.Combine(output,"Rooms");RoomCaptureExtractor.Extract(image,rooms);
        var session=new RoomViewerSession(image,rooms);session.StartPlayerLab();
        var trace=new List<object>();var sounds=new Dictionary<int,int>();
        int ticks=0;
        for(;ticks<4000;ticks++)
        {
            int input=0;
            if(!session.DoorTransitionActive)
            {
                if(session.CompletedPyramidCount==2 && session.Pyramid==0) break;
                if(session.GemsCollected<session.TotalGems) session.PrepareNextExitGem();
                else if(session.Exits.Any(d=>d.Status==0x20) && session.PrepareExitLever()) input=16;
                else if(session.Exits.Any(d=>(d.Status>>4)==4)) session.PrepareExitContact();
            }
            session.StepPlayer(input);
            foreach(int sound in session.DrainSounds())sounds[sound]=sounds.GetValueOrDefault(sound)+1;
            trace.Add(new {Tick=ticks,session.Pyramid,session.Room,session.Score,session.Reserves,session.GemsCollected,session.TotalGems,session.DoorTransitionActive});
        }
        var stages=NativeStageExtractor.Extract(image).Stages;
        int expectedScore=4000+500*(stages[0].Objects.Count(o=>o.Kind=="gem")+stages[1].Objects.Count(o=>o.Kind=="gem"));
        bool passed=ticks<4000 && session.Pyramid==0 && session.CompletedPyramidCount==2 && session.Score==expectedScore && session.GemsCollected==session.TotalGems;
        File.WriteAllText(Path.Combine(output,"managed-exit-walkthrough.json"),JsonSerializer.Serialize(new {Passed=passed,Ticks=ticks,ExpectedScore=expectedScore,session.Score,session.Reserves,session.CompletedPyramidCount,Sounds=sounds,Trace=trace},new JsonSerializerOptions {WriteIndented=true}));
        return passed?0:1;
    }
}
