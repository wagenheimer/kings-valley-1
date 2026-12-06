namespace KingsValley1.Extraction.Gameplay;

public sealed record KnifeProfile(bool Revised, int[] BounceDeltas, byte[] FlightPatterns)
{
    public static KnifeProfile FromCartridge(byte[] image)
    {
        string hash=CartridgeInspector.Inspect(image).Sha1;
        bool revised=hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => true,
            "bbbb29b2b4e627e874107faed8445843380b0414" => false,
            _ => throw new InvalidDataException("No measured knife profile exists for this cartridge.")
        };
        int bounce=revised?0x5A63:0x5A3F, patterns=revised?0x58B1:0x588F;
        return new(revised,image.AsSpan(bounce-0x4000,8).ToArray().Select(b=>(int)(sbyte)b).ToArray(),image.AsSpan(patterns-0x4000,5).ToArray());
    }
}

public sealed class KnifeThrowAction(int[][] map,KnifeProfile profile)
{
    public int Wait { get; private set; }
    public int Frame { get; private set; }
    public bool Released { get; private set; }
    public bool Complete { get; private set; }
    public bool FailedLaunch { get; private set; }
    public KnifeThrowSnapshot Capture() => new(Wait,Frame,Released,Complete,FailedLaunch);
    public void Restore(KnifeThrowSnapshot s) { Wait=s.Wait; Frame=s.Frame; Released=s.Released; Complete=s.Complete; FailedLaunch=s.FailedLaunch; }
    private int Tile(int x,int y) => x<0 || x>=768 || y<0 || y>=192 ? 0x14 : map[y/8][x/8];
    public bool TryStart(int x,int y,int facing,bool exitOpening=false)
    {
        if(profile.Revised && exitOpening) return false;
        int lead=x+((facing&1)!=0?-1:18), family=Tile(lead,y)&0xF0;
        bool blocked=family is 0x10 or 0x50 || (profile.Revised && family is 0x30 or 0x40 or 0x80);
        FailedLaunch=false;
        if(blocked)
        {
            if(profile.Revised && family!=0x10) return false;
            if((x&7)!=4 || (Tile(lead,(y-1)&255)&0xF0)!=0) return false;
            FailedLaunch=true;
        }
        Wait=21; Frame=8; Released=false; Complete=false; return true;
    }
    public void Update()
    {
        Released=false; Wait--;
        if(Wait==16) { Released=true; Frame=9; }
        if(Wait==0) Complete=true;
    }
}

/// <summary>Native knife motion with an optional world-owned mummy-contact callback. Map changes and native name-table patterns remain separate.</summary>
public sealed class KnifeFlight
{
    private readonly int[][] _map;
    private readonly KnifeProfile _profile;
    private readonly int _launchX,_launchY,_launchFraction;
    public int Status { get; private set; }=4;
    public int Facing { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Fraction { get; private set; }
    public int Counter { get; private set; }
    public int Backing { get; private set; }
    public int BackingRight { get; private set; }
    public bool SpriteVisible { get; private set; }
    public int SpriteX { get; private set; }
    public int SpriteY { get; private set; }
    public int SpritePattern { get; private set; }
    public int Version { get; private set; }
    private readonly Dictionary<(int X,int Y),byte> _visualTiles=[];
    public IReadOnlyDictionary<(int X,int Y),byte> VisualTiles=>_visualTiles;
    public KnifeFlight(int[][] map,KnifeProfile profile,int x,int y,int fraction,int facing,bool failedLaunch=false)
    {
        _map=map; _profile=profile; _launchX=x; _launchY=y; _launchFraction=fraction; Facing=facing;
        if(failedLaunch) { Status=7; X=x+4; Y=(y-8)&255; }
    }
    public KnifeFlightSnapshot Capture() => new(_launchX,_launchY,_launchFraction,Status,Facing,X,Y,Fraction,Counter,Backing,
        BackingRight,SpriteVisible,SpriteX,SpriteY,SpritePattern,Version,VisualTileCodec.Encode(_visualTiles));
    public static KnifeFlight FromSnapshot(int[][] map,KnifeProfile profile,KnifeFlightSnapshot s)
    {
        var flight=new KnifeFlight(map,profile,s.LaunchX,s.LaunchY,s.LaunchFraction,s.Facing)
        {
            Status=s.Status, X=s.X, Y=s.Y, Fraction=s.Fraction, Counter=s.Counter, Backing=s.Backing, BackingRight=s.BackingRight,
            SpriteVisible=s.SpriteVisible, SpriteX=s.SpriteX, SpriteY=s.SpriteY, SpritePattern=s.SpritePattern, Version=s.Version
        };
        VisualTileCodec.Decode(s.VisualTiles,flight._visualTiles);
        return flight;
    }
    private int Tile(int x,int y) => x<0 || x>=768 || y<0 || y>=192 ? 0x14 : _map[y/8][x/8];
    private static bool Obstacle(int tile) => (tile&0xF0) is 0x10 or 0x30 or 0x40 or 0x80;
    private void ClearFlight() { if(_visualTiles.Count>0) { _visualTiles.Clear(); Version++; } }
    private void Sprite(int tick) { SpriteVisible=true; SpriteX=X; SpriteY=Y+1; SpritePattern=0xF0+(tick&12); }
    private void Land() { Status=0; SpriteVisible=false; ClearFlight(); }
    public void Step(int tick, Func<int,int,bool>? hitMummy = null)
    {
        bool left=(Facing&1)!=0;
        if(Status==1) return;
        if(Status==0)
        {
            int tile=Tile(X,Y);
            if((tile&0xF0)!=0x30) Backing=tile;
            int grounded=_profile.Revised ? (tile is 0x21 or 0x22?tile+16:tile is 0x31 or 0x32?tile:0x30) : (tile==0x31?0x31:tile is 0x21 or 0x22?tile+16:0x30);
            _map[Y/8][X/8]=grounded; Status=1; Version++; return;
        }
        if(Status==4)
        {
            X=((_launchX+(left?0:8))&~7)|4; Y=_launchY; Fraction=_launchFraction;
            Backing=Tile(X,Y); BackingRight=Tile(X+8,Y); Counter=0; Status=5; return;
        }
        if(Status==5)
        {
            // Native initialization supplies 0x0200; the differential audit checks every resulting position.
            int fixedX=X*256+Fraction+(left?-512:512); X=fixedX>>8; Fraction=fixedX&255;
            if((X&3)!=0) return;
            int localX=X&255;
            if((localX&7)!=0 && (localX<8 || localX>=252)) return;
            ClearFlight();
            byte pattern=_profile.FlightPatterns[(localX>>2)&3]; _visualTiles[(X/8,Y/8)]=pattern;
            if((localX&7)!=0)
            {
                _visualTiles[(X/8+1,Y/8)]=(byte)(pattern+1); Version++;
                if((Tile(X+(left?0:8),Y)&0xF0)==0x50) { Status=6; ClearFlight(); }
                return;
            }
            if(left) { BackingRight=Backing; Backing=Tile(X-8,Y); }
            else { Backing=BackingRight; BackingRight=Tile(X+8,Y); }
            if(hitMummy?.Invoke(X,Y)==true) { Status=6; ClearFlight(); Version++; return; }
            int tileAhead=Tile(X+(left?-8:8),Y);
            if(Obstacle(tileAhead) && tileAhead!=0x40) { Status=6; ClearFlight(); }
            else if(localX is 0 or 248) ClearFlight();
            Version++; return;
        }
        if(Status==6)
        {
            Status=7; Facing^=3; X=(X+((Facing&1)==0?4:0))&~7; Counter=0; ClearFlight(); return;
        }
        if((tick&3)!=0) { Sprite(tick); return; }
        if(Status==7)
        {
            X+=left?-1:1; Y=(Y+_profile.BounceDeltas[Counter])&255;
            int tile=Tile(X+4,Y+8);
            if(Obstacle(tile) && tile is not (0x41 or 0x42))
            {
                if((tile&0xF0)==0x10) Land(); else { Counter=0; Status=7; }
                return;
            }
            if(++Counter==8) { Status=8; return; }
            Sprite(tick); return;
        }
        if(Status==8)
        {
            Y&=~3;
            int tile=Tile(X,(Y/8+1)*8);
            if(Obstacle(tile) && tile is not (0x41 or 0x42))
            {
                if((tile&0xF0)==0x10) Land(); else { Counter=0; Status=7; }
                return;
            }
            Y=(Y+4)&252; Sprite(tick);
        }
    }
}
