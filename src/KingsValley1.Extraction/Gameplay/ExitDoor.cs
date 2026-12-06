using System.Buffers.Binary;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Gameplay;

public sealed record ExitDoorProfile(byte[][] Frames,PickupRules Lever,PickupRules Entrance)
{
    public static ExitDoorProfile FromCartridge(byte[] image)
    {
        NativeStageExtractor.Extract(image);
        ReadOnlySpan<byte> signature=[8,16,3,5,1,2,4,6];
        int offset=image.AsSpan().IndexOf(signature);
        if(offset<0 || image.AsSpan(offset+1).IndexOf(signature)>=0)
            throw new InvalidDataException("The native exit contact/table profile is not unique.");
        var frames=new byte[3][];
        for(int i=0;i<3;i++)
        {
            int address=BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(offset+8+i*2,2))-0x4000;
            if(address<0 || address+15>image.Length) throw new InvalidDataException("Exit art points outside the cartridge.");
            frames[i]=image.AsSpan(address,15).ToArray();
        }
        return new(frames,new(image[offset],image[offset+1],image[offset+2],image[offset+3]),
            new(image[offset+4],image[offset+5],image[offset+6],image[offset+7]));
    }
}

/// <summary>Native exit status nibbles and map-tile animation; geometry is cartridge data.</summary>
public sealed class ExitDoor(NativeDoor door,ExitDoorProfile profile,bool completed=false)
{
    public NativeDoor Door=>door;
    public int Status { get; private set; }=completed?0x80:0;
    public int Frame { get; private set; }=-1;
    public bool Entered { get; private set; }
    public int? TimerReset { get; private set; }
    public int? Sound { get; private set; }
    public bool Closed=>Status>>4 is 6 or 7;
    private bool entering;
    public ExitDoorSnapshot Capture()=>new(Status,Frame,Entered,entering);
    public void Restore(ExitDoorSnapshot s) { Status=s.Status; Frame=s.Frame; Entered=s.Entered; entering=s.Entering; TimerReset=null; Sound=null; }
    public void StartEntry() { entering=true; Status=0x50; Frame=2; }
    public void FinishEntry(bool keepDoor)
    {
        entering=false; Status=keepDoor?0x20:0; Frame=keepDoor?0:-1; Entered=false;
    }
    public bool Step(int timer,bool cleared,int playerX,int playerY,int room,int playerStatus)
    {
        TimerReset=null; Sound=null;
        if(!door.Exists || door.Position is not { } p) return false;
        int previous=Status,frame=Frame;
        switch(Status>>4)
        {
            case 0: if(cleared) Status=0x10; break;
            case 1: case 8: Frame=0; Status=0x20; break;
            case 2:
                if(playerStatus==1 && room==p.Room && profile.Lever.Touches(playerX,playerY,p.X-16,p.Y-8))
                { Status=0x31; Frame=0; TimerReset=0x14; }
                break;
            case 3: case 5:
                if((timer&31)!=0) break;
                Status++;
                int phase=Status&15;
                if(phase==4) { Status=entering?0x70:Status+0x10; break; }
                Frame=(Status>>4)==5 ? 3-phase : phase-1;
                if(Frame==1) Sound=13;
                break;
            case 4:
                if(room==p.Room && profile.Entrance.Touches(playerX,playerY,p.X,p.Y))
                { Status=0x50; Entered=true; Sound=0; }
                break;
        }
        return previous!=Status || frame!=Frame;
    }
    public void ApplyMap(int[][] map,bool erase=false)
    {
        if(!door.Exists || door.Position is not { } p || (Frame<0 && !erase)) return;
        int left=p.Room*32+(p.X-16)/8,top=(p.Y-8)/8;
        if(left<0 || left+5>96 || top<1 || top+3>23)
            throw new InvalidDataException("The native exit extends outside the playable map.");
        for(int y=0;y<3;y++) for(int x=0;x<5;x++) map[top+y][left+x]=erase?0:profile.Frames[Frame][y*5+x];
    }
}
