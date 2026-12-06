namespace KingsValley1.Extraction.Gameplay;
public enum TransitAction { None,Bonus,Depart,Arrived }
/// <param name="delay">Calls Vick waits at the top of the stairs first: native StartGame substate 1 counts 16 after
/// InitStage redraws the pyramid (new game, lost life).</param>
public sealed class ExitTransit(ExitDoor door,int x,int y,int fraction,bool incoming=false,int delay=0)
{
    public int X {get;private set;}=x;
    public int Y {get;private set;}=y;
    public int Fraction {get;private set;}=fraction;
    public int Frame {get;private set;}=1;
    public int Facing=>incoming?1:2;
    public bool Visible {get;private set;}=true;
    private int phase=delay>0?5:0,wait=delay;
    /// <summary>The door stays open: Vick is still on the stairs or waiting at their top.</summary>
    public bool Walking=>phase is 0 or 5;
    public bool Incoming=>incoming;
    public int? TimerReset {get;private set;}
    public ExitTransitSnapshot Capture()=>new(X,Y,Fraction,Frame,Visible,phase,wait,incoming);
    public static ExitTransit FromSnapshot(ExitDoor door,ExitTransitSnapshot s)=>
        new(door,s.X,s.Y,s.Fraction,s.Incoming) { Frame=s.Frame, Visible=s.Visible, phase=s.Phase, wait=s.Wait };
    public TransitAction Step(int tick,bool closed)
    {
        TimerReset=null;
        if(phase==5)
        {
            if(--wait==0) phase=0;
            return TransitAction.None;
        }
        if(phase==0)
        {
            if((tick&3)!=0) return TransitAction.None;
            int fixedX=X*256+Fraction+(incoming?-0x1E0:0x1E0);
            X=fixedX>>8; Fraction=fixedX&255; Y+=incoming?1:-1;
            if(incoming ? (Y&7)==0 : (X&255)+8>=door.Door.Position!.X+16)
            { phase=1; Visible=incoming; Frame=1; TimerReset=32; }
            else Frame=incoming?(Y&7):((X+8)&7);
        }
        else if(phase==1 && closed) { phase=incoming?4:2; wait=40; }
        else if(phase==2) { phase=3; wait=112; return TransitAction.Bonus; }
        else if(phase==3 && --wait==0) return TransitAction.Depart;
        else if(phase==4 && --wait==0) return TransitAction.Arrived;
        return TransitAction.None;
    }
}
