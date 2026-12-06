namespace KingsValley1.Extraction.Gameplay;

public sealed record MummyProfile(byte[] Types,byte[] Doubts,byte[] StairMasks,byte[] Frames,int[] JumpDeltas,PickupRules KnifeBounds,bool Revised)
{
    public static MummyProfile FromCartridge(byte[] image)
    {
        var motion=MotionProfile.FromCartridge(image);
        bool revised=CartridgeInspector.Inspect(image).Sha1!="bbbb29b2b4e627e874107faed8445843380b0414";
        byte[] Read(int modern,int earlier,int count)=>image.AsSpan((revised?modern:earlier)-0x4000,count).ToArray();
        byte[] hit=Read(0x5BA9,0x5B84,4);
        return new(Read(0x6D44,0x6D3C,5),Read(0x7078,0x7070,5),Read(0x7179,0x716D,5),Read(0x70BE,0x70B6,11),motion.JumpDeltas,new(hit[0],hit[1],hit[2],hit[3]),revised);
    }
}

/// <summary>Managed native mummy states; cartridge tables define speed, decisions, stairs, jump and sprite poses.</summary>
public sealed class MummyActor
{
    private readonly int[][] _map;
    private readonly MummyProfile _profile;
    private readonly int _spawnX,_spawnY;
    private int _jumpIndex,_movement,_spriteY;
    private bool _descending;
    public int Type { get; }
    public int Color=>_profile.Types[Type]&15;
    public int Speed256=>_profile.Types[Type]&240;
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Fraction { get; private set; }
    public int Status { get; private set; }
    public int Timer { get; private set; }
    public int Control { get; private set; }
    public int Facing { get; private set; }
    public int Frame { get; private set; }
    public int Stress { get; private set; }
    public int RelativeHeight { get; private set; }
    public int StairDirection { get; private set; }
    public bool Visible { get; private set; }
    public int SpriteY=>_spriteY;
    public int Pattern=>(_profile.Frames[Frame]+((Facing&1)!=0?96:0))&255;
    public MummyActor(int[][] map,MummyProfile profile,int x,int y,int type,int status=4,int timer=16,int control=0,int frame=0,int fraction=0)
    {
        if(type<0 || type>=5 || map.Length!=24 || map.Any(row=>row.Length!=96)) throw new InvalidDataException("Invalid mummy state or native map.");
        _map=map; _profile=profile; _spawnX=X=x; _spawnY=Y=y; Type=type; Status=status; Timer=timer; Control=control; Frame=frame; Fraction=fraction; Visible=status!=4; _spriteY=Y-(Frame&1);
    }
    public MummySnapshot Capture()=>new(_jumpIndex,_movement,_spriteY,_descending,X,Y,Fraction,Status,Timer,Control,Facing,Frame,Stress,RelativeHeight,StairDirection,Visible);
    public void Restore(MummySnapshot s)
    {
        _jumpIndex=s.JumpIndex; _movement=s.Movement; _spriteY=s.SpriteY; _descending=s.Descending; X=s.X; Y=s.Y; Fraction=s.Fraction;
        Status=s.Status; Timer=s.Timer; Control=s.Control; Facing=s.Facing; Frame=s.Frame; Stress=s.Stress;
        RelativeHeight=s.RelativeHeight; StairDirection=s.StairDirection; Visible=s.Visible;
    }
    private int Tile(int x,int y)=>x<0 || x>=768 || y<0 || y>=192?0x14:_map[y/8][x/8];
    private int Cell(int index)=>index<0 || index>=24*96?0x14:_map[index/96][index%96];
    private bool Solid(int x,int y,bool falling=false)=>(Tile(x,y)&240)==16 || (!falling && (Tile(x,y)&240)==80);
    private bool Ground(bool falling=false)=>Solid(X+6,Y+17,falling) || Solid(X+10,Y+17,falling);
    private void SnapX() { if((X&7)<4) X+=4; X&=~3; }
    private void Fall() { Status=2; Y&=252; if(Ground(true)) { Status=0; return; } SnapX(); Y=(Y+4)&252; }
    private bool Blocked(int facing)
    {
        int offset=X&7; if(offset is not (0 or 4)) return false;
        int family=offset==0?80:16,column=X/8;
        if((facing&1)==0) column+=offset==0?1:2;
        return (Tile(column*8,Y)&240)==family || (Tile(column*8,Y+8)&240)==family;
    }
    private bool CanJump()
    {
        if(Y<8 || Solid(X+4,Y-2) || Solid(X+10,Y-2)) return false;
        int lead=(Facing&1)!=0?3:12;
        return !Solid(X+lead,Y-4) && (!Solid(X+lead,Y+4) || (!Solid(X+lead,Y-12) && !Solid(X+8,Y-12)));
    }
    private void StartJump() { Status=1; Control&=~16; Frame=2; _jumpIndex=0; _descending=false; }
    private void Animate() { _movement=(_movement+1)&255; Frame=(_movement>>2)&7; }
    private bool AcquireStair()
    {
        int offset=X&7,tile;
        if((Control&1)!=0)
        {
            if(offset==0) return false;
            int expected=offset<5?0x22:0x21; tile=Tile((X/8+1)*8,(Y/8+1)*8);
            if(tile!=expected && tile!=expected+16) return false;
            Y-=Math.Min(offset,8-offset); StairDirection=(tile&1)^1; Control=StairDirection==0?4:8;
        }
        else if((Control&2)!=0)
        {
            if(offset!=4) return false;
            tile=Tile((X/8+1)*8,(Y/8+2)*8); if(tile is not (0x16 or 0x17)) return false;
            Y+=4; StairDirection=tile&1; Control=StairDirection==0?8:4;
        }
        else return false;
        Status=3; return true;
    }
    public bool TryKnifeHit(int knifeX,int knifeY)
    {
        if(Status is not (0 or 1 or 2 or 3 or 7) || knifeX/256!=X/256 || !_profile.KnifeBounds.Touches(X&255,Y,knifeX&255,knifeY)) return false;
        Status=6; Control=4; Y&=248; Timer=34; return true;
    }
    public void Step(int tick,int playerX,int playerY,int playerStatus,int interruptPage=0,int playerJumpControl=0)
    {
        Facing=Control>>2;
        switch(Status)
        {
            case 4:
                if((tick&1)==0 && (Timer=(Timer-1)&255)==0) { Status=5; Timer=130; }
                return;
            case 5:
                Control=8; Timer=(Timer-1)&255;
                if(Timer==0) { Status=0; Frame=2; }
                else if(Timer<7) Frame=2;
                else if((Timer&31)==0) Frame=(Timer&32)!=0?9:8;
                break;
            case 6: case 8:
                bool reset=Status==8; Control=8; Timer=(Timer-1)&255;
                if(Timer==0)
                {
                    Status=4; Timer=reset?16:128; Frame=9; Visible=false;
                    if(reset) { X=_spawnX&~7; Y=_spawnY; }
                    return;
                }
                if((Timer&31)==0) Frame=10;
                break;
            case 7:
                if(Timer!=0)
                {
                    if(Timer==224)
                    {
                        Control^=12; Facing=(Control>>2)&3;
                        if((Tile(X+15,Y+12)&240)!=16 || (Tile(X+16,Y-4)&240)!=16) { if(CanJump()) StartJump(); }
                        else Vanish();
                        break;
                    }
                    Frame=2; Facing=Timer&3;
                    if((tick&31)!=0) break;
                    Timer=(Timer-1)&255; if(Timer!=0) break;
                }
                Decide(playerX,playerY,playerStatus,interruptPage); Status=0; break;
            case 0:
                if(Timer==0) { Status=7; Timer=_profile.Doubts[Type]; break; }
                if((tick&15)==0) Timer=(Timer-1)&255;
                AvoidSurprise(playerX);
                if((Control&16)!=0) { if(CanJump()) StartJump(); break; }
                if(!Ground())
                {
                    SnapX();
                    if(Type is not (0 or 3) && RelativeHeight!=1 && CanJump()) StartJump(); else Fall();
                    break;
                }
                if(AcquireStair()) break;
                if(Blocked(Facing))
                {
                    Stress=((Stress&240)+31)&255;
                    if(Stress==175) { Vanish(); break; }
                    if(Type==0 && Blocked(Facing^3)) { Timer=255; Status=7; break; }
                    if(CanJump()) StartJump(); else Control^=12;
                    break;
                }
                if(Stress!=240 && (tick&31)==0) Stress=(Stress-1)&255;
                int fixedX=X*256+Fraction+((Facing&1)!=0?-Speed256:Speed256); X=fixedX>>8; Fraction=fixedX&255; Animate(); break;
            case 1:
                if((Control&12)!=0) X+=(Control&4)!=0?-1:1;
                int delta=_jumpIndex<0?4:_profile.JumpDeltas[_jumpIndex]; Y=(Y+(_descending?delta:-delta))&255;
                if(_descending) _jumpIndex--; else if(++_jumpIndex==_profile.JumpDeltas.Length) { _jumpIndex--; _descending=true; }
                bool collision=false;
                if((_profile.Revised || playerJumpControl!=16) && (X&7)==4)
                {
                    int lead=(Facing&1)!=0?3:12;
                    collision=(Solid(X+lead,Y) && Solid(X+lead,Y+20)) || Solid(X+lead,Y+8) || Solid(X+lead,Y+14);
                }
                if(_descending) collision|=(Tile(X+((Facing&1)!=0?5:11),Y+15)&240)==16 || Ground();
                if(collision) { Y&=248; Fall(); }
                break;
            case 2: Fall(); break;
            case 3:
                if((Control&12)==0) break;
                if((tick&_profile.StairMasks[Type])==0)
                {
                    if((X&3)==0 && (Y&7)==0 && (Tile(X+8,Y+16)&240)==16) { Status=0; Timer=0; break; }
                    X+=(Facing&1)!=0?-1:1; Y+=((StairDirection+Facing)&1)!=0?-1:1; _movement=(_movement+1)&255;
                }
                Animate(); break;
            default: throw new InvalidDataException("Invalid native mummy status.");
        }
        Visible=true; _spriteY=Y-(Frame&1);
    }
    private void Vanish() { Status=8; Control=4; Timer=34; }
    private void AvoidSurprise(int playerX)
    {
        int room=X/256,local=X&255,playerRoom=playerX/256,playerLocal=playerX&255;
        if(room==playerRoom) return;
        if(local<80 && playerRoom==room-1 && playerLocal>=176) Control=8;
        else if(local>=176 && playerRoom==room+1 && playerLocal<80) Control=4;
    }
    private void Decide(int playerX,int playerY,int playerStatus,int interruptPage)
    {
        Timer=5; int up=0,down=0,upDistance=0,downDistance=0;
        foreach(int direction in new[] { Control,Control^12 })
        {
            int sign=(direction&4)!=0?-1:1;
            int index=(Y+8)/8*96+(X+8)/8+sign;
            for(int distance=0;distance<5;distance++)
            {
                index+=sign; int tile=Cell(index),family=tile&240;
                if(family==16) break;
                if((family==32 || (family==48 && tile!=48)) && distance>upDistance) { upDistance=distance; up=(direction&252)|1; }
                int below=Cell(index+96);
                if(((below&240)==0 || (below&15)>=5) && distance>downDistance) { downDistance=distance; down=(direction&252)|2; }
                // The native empty-drop branch tail-calls the order writer and ends this search direction.
                if((below&240)==0) break;
            }
        }
        int dy=playerY-Y;
        RelativeHeight=playerStatus!=3 && dy is >=-8 and <=9?0:playerY>=Y?1:2;
        if(RelativeHeight==1) { if(down!=0) Control=down; return; }
        if(RelativeHeight==2) { if(up!=0) Control=up; return; }
        Control=playerX>=X?8:4;
        int current=Y/8*96+X/8,target=playerY/8*96+playerX/8;
        for(int count=0;count<32 && current!=target;count++,current+=(Control&4)!=0?-1:1)
            if((Cell(current)&240)==16)
            {
                if((interruptPage&2)!=0 && up!=0) Control=up;
                if(down!=0) Control=down;
                break;
            }
    }
}
