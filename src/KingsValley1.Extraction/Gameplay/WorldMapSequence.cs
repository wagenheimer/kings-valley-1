using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Gameplay;
public enum WorldMapPhase { Begin,WipeDeparture,Setup,Showing,BeginArrival,WipeMap,Complete }
public readonly record struct MapMarker(byte Y,byte X,byte Pattern,byte Color);
/// <param name="goalPyramid">The pyramid whose door to pyramid 1 ends the game; the profile's last node unless a custom level ends the game sooner.</param>
public sealed class WorldMapSequence(WorldMapProfile profile,int timer,int sourcePyramid,NativeDoor door,int goalMusicGateCall=0,int? goalPyramid=null)
{
    public WorldMapPhase Phase {get;private set;}
    public int Timer {get;private set;}=timer;
    public int Calls {get;private set;}
    public int WipeColumns {get;private set;}
    public int? Sound {get;private set;}
    public bool DisplayDestination {get;private set;}
    public bool BackgroundDestination {get;private set;}
    public int BackgroundPyramid=>!IsGoal && BackgroundDestination?door.DestinationPyramid!.Value:sourcePyramid;
    public int BackgroundPage=>(BackgroundPyramid-1)/15;
    public bool ActorsVisible=>Calls>0;
    public bool IsGoal=>sourcePyramid==(goalPyramid??profile.Nodes.Length) && door.DestinationPyramid==1;
    public bool MapVisible=>Phase>=WorldMapPhase.Showing;
    public bool Complete=>Phase==WorldMapPhase.Complete;
    public NativeDoor Door=>door;
    public int SourcePyramid=>sourcePyramid;
    private byte color;
    private int goalWait;
    private readonly int initialTimer=timer;
    public WorldMapSnapshot Capture()=>new(initialTimer,sourcePyramid,Phase,Timer,Calls,WipeColumns,DisplayDestination,BackgroundDestination,color,goalWait);
    public void Restore(WorldMapSnapshot s)
    {
        Phase=s.Phase;Timer=s.Timer;Calls=s.Calls;WipeColumns=s.WipeColumns;DisplayDestination=s.DisplayDestination;
        BackgroundDestination=s.BackgroundDestination;color=s.Color;goalWait=s.GoalWait;Sound=null;
    }
    private MapPoint Point=>DisplayDestination ? (IsGoal?profile.GoalPoint:profile.Nodes[door.DestinationPyramid!.Value-1]) : profile.Nodes[sourcePyramid-1];
    public MapMarker Outline=>new(DisplayDestination && IsGoal?profile.GoalHiddenOutlineY:Point.Y,Point.X,profile.OutlinePattern,color);
    public MapMarker? PageMarker=>profile.PageMarkers is { } markers?markers[((!IsGoal && DisplayDestination?door.DestinationPyramid!.Value:sourcePyramid)-1)/15]:null;
    public MapMarker Arrow
    {
        get
        {
            int direction=DisplayDestination?(IsGoal?1:door.Direction!.Value):door.Slot switch {0=>1,1=>2,2=>4,3=>8,_=>throw new InvalidDataException("Invalid exit slot.")};
            int index=profile.ArrowIndex(direction);var offset=profile.ArrowOffsets[index];
            return new(unchecked((byte)(Point.Y+offset.Y)),unchecked((byte)(Point.X+offset.X)),
                (DisplayDestination?profile.IncomingPatterns:profile.OutgoingPatterns)[index],color);
        }
    }
    public void Step()
    {
        Sound=null;
        switch(Phase)
        {
            case WorldMapPhase.Begin:
                Timer=(Timer+1)&255;Sound=0;Phase=WorldMapPhase.WipeDeparture;break;
            case WorldMapPhase.WipeDeparture:
                if(WipeColumns<32)WipeColumns++;else Phase=WorldMapPhase.Setup;
                break;
            case WorldMapPhase.Setup:
                Timer=(Timer+1)&255;WipeColumns=0;Sound=17;Phase=WorldMapPhase.Showing;break;
            case WorldMapPhase.Showing:
                Timer=(Timer+1)&255;
                DisplayDestination=Calls>=profile.DestinationUpdateCall;
                color=profile.Colors[Timer&7];Calls++;
                BackgroundDestination=Calls>=profile.DestinationUpdateCall;
                if(IsGoal)
                {
                    if(goalMusicGateCall<=0)throw new InvalidDataException("The native GOAL music gate is missing; prepare the cartridge map data.");
                    if(Calls>=goalMusicGateCall && ++goalWait==profile.GoalPauseCalls)Phase=WorldMapPhase.Complete;
                }
                else if(Calls==profile.CompletionCall)Phase=WorldMapPhase.BeginArrival;
                break;
            case WorldMapPhase.BeginArrival:
                Timer=(Timer+1)&255;Sound=0;Phase=WorldMapPhase.WipeMap;break;
            case WorldMapPhase.WipeMap:
                if(WipeColumns<32)WipeColumns++;else Phase=WorldMapPhase.Complete;
                break;
        }
    }
}
