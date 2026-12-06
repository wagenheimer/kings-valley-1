namespace KingsValley1.Extraction.Gameplay;

public sealed record PickaxeProfile(bool Revised, byte[] AnimationPatterns)
{
    public static PickaxeProfile FromCartridge(byte[] image)
    {
        string hash=CartridgeInspector.Inspect(image).Sha1;
        int address=hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x6593,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x657E,
            _ => throw new InvalidDataException("No measured pickaxe profile exists for this cartridge.")
        };
        return new(address==0x6593,image.AsSpan(address-0x4000,19).ToArray());
    }
}

/// <summary>Native digging state and name-table overlays; collision-map removal stays separate from crack artwork.</summary>
public sealed class PickaxeAction(int[][] map, PickaxeProfile profile)
{
    public event Action<int>? SoundRequested;
    public int X { get; private set; }
    public int Y { get; private set; }
    public int HoleX { get; private set; }
    public int HoleY { get; private set; }
    public int Remaining { get; private set; }
    public int Wait { get; private set; }
    public int Frame { get; private set; }
    public bool Complete { get; private set; }
    public int Version { get; private set; }
    private readonly Dictionary<(int X,int Y),byte> _visualTiles=[];
    public IReadOnlyDictionary<(int X,int Y),byte> VisualTiles => _visualTiles;
    public PickaxeSnapshot Capture() => new(X,Y,HoleX,HoleY,Remaining,Wait,Frame,Complete,Version,VisualTileCodec.Encode(_visualTiles));
    public void Restore(PickaxeSnapshot s)
    {
        X=s.X; Y=s.Y; HoleX=s.HoleX; HoleY=s.HoleY; Remaining=s.Remaining; Wait=s.Wait; Frame=s.Frame; Complete=s.Complete;
        Version=s.Version; VisualTileCodec.Decode(s.VisualTiles,_visualTiles);
    }
    private int Tile(int x,int y) => x<0 || x>=768 || y<0 || y>=192 ? 0x12 : map[y/8][x/8];
    private bool Solid(int x,int y) => (Tile(x,y)&0xF0) is 0x10 or 0x50;
    private bool SideBlocked(int x,int y,int facing)
    {
        int offset=x&7; if(offset is not (0 or 4)) return false;
        int family=offset==0?0x50:0x10, column=x/8;
        if((facing&1)==0) column+=offset==0?1:2;
        return (Tile(column*8,y)&0xF0)==family || (Tile(column*8,y+8)&0xF0)==family;
    }
    private bool Diggable(int tile) => (tile&0xF0)==0x10 && ((tile&15)<4 || (profile.Revised && (tile&15)==9));
    public bool TryStart(int x,int y,int facing,int wait,int frame)
    {
        if(!Solid(x+6,y+17) && !Solid(x+10,y+17)) return false;
        int holeX,holeY,remaining=21; bool lateral=false;
        if(SideBlocked(x,y,facing) && SideBlocked(x,y,facing^3))
        {
            lateral=true;
            holeX=x+((facing&1)!=0?0:16); holeY=y;
            if(((holeX&255)&248) is 0 or 248) return false;
            wait=2;
            if((Tile(holeX,holeY)&0xF0)!=0x10) { holeY+=8; remaining=9; }
        }
        else
        {
            int offset=(facing&1)!=0 ? ((x&7)>=5?8:0) : 16;
            holeX=(x&~255)|((x+offset)&255); holeY=(y+16)&255;
            if(((holeX&255)&248) is 0 or 248 || !Diggable(Tile(holeX,holeY))) return false;
            if((Tile(holeX,holeY+8)&0xF0)==0x50 || (Tile(holeX,holeY-8)&0xF0) is not (0 or 0x20)) return false;
            if((facing&1)!=0) { if((x&7)>=5) x=((x+4)&~7)+2; }
            else if(((x&7)-1 &255)>=3) x&=~3;
        }
        X=x; Y=y; HoleX=holeX; HoleY=holeY; Remaining=remaining; Wait=wait; Frame=frame; Complete=false;
        if(lateral) SoundRequested?.Invoke(5);
        return true;
    }
    public void Update()
    {
        Wait=(Wait-1)&255;
        if((Wait&15)!=0) { Frame=(Wait&16)!=0?8:9; return; }
        int duration=4;
        if((Wait&16)==0)
        {
            duration=8; Remaining-=3;
            if(Remaining!=0)
            {
                if(Remaining!=18) HoleY=(HoleY+3)&255;
                if(Remaining==9 && !((Tile(HoleX,HoleY)&0xF0)==0x10 && ((Tile(HoleX,HoleY)&15)<4 || (Tile(HoleX,HoleY)&15)==9))) Remaining=0;
                else
                {
                    if(Remaining is 12 or 3) map[HoleY/8][HoleX/8]=profile.Revised?1:0;
                    byte pattern=profile.AnimationPatterns[Remaining];
                    if(pattern==0) _visualTiles.Remove((HoleX/8,HoleY/8));
                    else _visualTiles[(HoleX/8,HoleY/8)]=pattern;
                    Version++;
                    SoundRequested?.Invoke(5);
                }
            }
        }
        Wait=((Wait&0xF0)|duration)^16;
        if(Remaining!=0) return;
        if(!ClearColumn(X+4)) X=(X+4)&~3;
        else if(!ClearColumn(X+11)) X&=~3;
        Frame=1; Complete=true;
    }
    private bool ClearColumn(int x)
    {
        if(!Solid(x,Y+12)) return !Solid(x,Y+4);
        return !Solid(x,Y+4) && !Solid(x,Y-4) && !Solid(X+8,Y-4);
    }
}
