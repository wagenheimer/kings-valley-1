namespace KingsValley1.Extraction.Gameplay;

/// <summary>Initial managed motion slice: walking, platform/door blocking, jumping and falling. Stair traversal and measured pickaxe actions are included; knife actions retain separate native state machines.</summary>
public sealed class PlayerMotion
{
    public event Action<int>? SoundRequested;
    public event Action<int,int,int>? RotatingDoorRequested;
    private readonly bool _allowRotatingDoors;
    private int _doorPush,_blockingTile;
    private readonly int[][] _map;
    private readonly MotionProfile _profile;
    private int _previous, _control, _jumpIndex, _movement, _tick = -1;
    public PickaxeAction? Digging { get; }
    public KnifeThrowAction? Throwing { get; }
    public bool KnifeReleased { get; private set; }
    public int Tick => _tick;
    public bool ToolConsumed { get; private set; }
    private int _actionWait;
    public int StairDirection { get; private set; }
    private bool _descending, _verticalJump;
    public int X { get; private set; }
    public int Fraction { get; private set; }
    public int Y { get; private set; }
    public int Facing { get; private set; } = 1;
    public int Status { get; private set; }
    public int Frame { get; private set; } = 1;

    public PlayerMotion(int[][] map, MotionProfile profile, int x, int y, PickaxeProfile? pickaxe = null, KnifeProfile? knife = null,bool allowRotatingDoors=false)
    {
        if (map.Length != 24 || map.Any(row => row.Length != 96) || profile.JumpDeltas.Length == 0)
            throw new InvalidDataException("Invalid player motion data.");
        _map = map; _profile = profile; X = x; Y = y; _allowRotatingDoors=allowRotatingDoors;
        if (pickaxe != null) { Digging = new PickaxeAction(map, pickaxe); Digging.SoundRequested += id=>SoundRequested?.Invoke(id); }
        if (knife != null) Throwing = new KnifeThrowAction(map, knife);
    }
    public void SetDoorPose(int x,int y,int fraction,int frame,int facing)
    {
        X=x; Y=y; Fraction=fraction; Frame=frame; Facing=facing; Status=0;
    }
    /// <summary>Native <c>ScrollPantalla</c> end: only the X coordinate changes; the pose and the motion state are kept.</summary>
    public void ScrollTo(int x) => X = x;
    public void RestorePose(int x,int y,int fraction,int status,int facing,int frame)
    {
        X=x; Y=y; Fraction=fraction; Status=status; Facing=facing; Frame=frame;
    }
    public PlayerSnapshot Capture() => new(_doorPush, _blockingTile, _previous, _control, _jumpIndex, _movement, _tick,
        _actionWait, _descending, _verticalJump, StairDirection, KnifeReleased, ToolConsumed, X, Y, Fraction, Facing, Status,
        Frame, Digging?.Capture(), Throwing?.Capture());
    public void Restore(PlayerSnapshot s)
    {
        _doorPush = s.DoorPush; _blockingTile = s.BlockingTile; _previous = s.Previous; _control = s.Control;
        _jumpIndex = s.JumpIndex; _movement = s.Movement; _tick = s.Tick; _actionWait = s.ActionWait;
        _descending = s.Descending; _verticalJump = s.VerticalJump; StairDirection = s.StairDirection;
        KnifeReleased = s.KnifeReleased; ToolConsumed = s.ToolConsumed;
        X = s.X; Y = s.Y; Fraction = s.Fraction; Facing = s.Facing; Status = s.Status; Frame = s.Frame;
        if (s.Digging != null) Digging?.Restore(s.Digging);
        if (s.Throwing != null) Throwing?.Restore(s.Throwing);
    }
    private int Tile(int x, int y) => y < 0 || y >= 192 || x < 0 || x >= 768 ? 0x12 : _map[y/8][x/8];
    private bool Solid(int x, int y, bool falling = false)
    {
        int family = Tile(x, y) & 0xF0;
        return family == 0x10 || (!falling && family == 0x50);
    }
    private bool Ground(bool falling = false) => Solid(X+6, Y+17, falling) || Solid(X+10, Y+17, falling);
    private void SnapX() { if ((X & 7) < 4) X += 4; X &= ~3; }
    private void Fall()
    {
        Status = 2; Y &= ~3;
        if (Ground(true)) { SoundRequested?.Invoke(2); Status = 0; return; }
        SnapX(); Y = (Y + 4) & 0xFC;
    }
    private bool WalkingBlocked()
    {
        int offset = X & 7;
        if (offset != 0 && offset != 4) return false;
        int family = offset == 0 ? 0x50 : 0x10;
        int column = X/8;
        if ((Facing & 1) == 0) column += offset == 0 ? 1 : 2;
        _blockingTile=Tile(column*8,Y);
        if((_blockingTile&0xF0)==family)return true;
        _blockingTile=Tile(column*8,Y+8);
        return (_blockingTile&0xF0)==family;
    }
    private bool CanJump(int input)
    {
        if (Y == 0 || Solid(X+4, Y-2) || Solid(X+10, Y-2)) return false;
        if (input == 0x10) return true;
        int lead = (Facing & 1) != 0 ? 3 : 12;
        if (!Solid(X+lead, Y+4)) return !Solid(X+lead, Y-4);
        return !Solid(X+lead, Y-4) && !Solid(X+lead, Y-12) && !Solid(X+8, Y-12);
    }
    private bool TryAcquireStair(int input)
    {
        int offset = X & 7;
        if ((input & 1) != 0)
        {
            if (offset == 0) return false;
            int expected = offset < 5 ? 0x22 : 0x21;
            int tile = Tile((X/8+1)*8, (Y/8+1)*8);
            if (tile != expected && tile != expected+0x10) return false;
            StairDirection = (tile & 1) ^ 1;
            Y -= Math.Min(offset, 8-offset);
            Status = 3; return true;
        }
        if ((input & 2) != 0 && offset == 4)
        {
            int tile = Tile((X/8+1)*8, (Y/8+2)*8);
            if (tile is not (0x16 or 0x17)) return false;
            StairDirection = tile & 1; Y += 4;
            Status = 3; return true;
        }
        return false;
    }
    public void Step(int input, HeldTool held = HeldTool.None, int? worldTick = null)
    {
        ToolConsumed = false; KnifeReleased = false;
        int trigger = input & ~_previous; _previous = input;
        _tick = (worldTick ?? (_tick + 1)) & 255;
        if (Status is 0 or 3)
        {
            _control = input;
            if ((input & 12) != 0) Facing = (input >> 2) & 3;
        }
        if (Status == 4)
        {
            Throwing!.Update(); Frame = Throwing.Frame; _actionWait = Throwing.Wait; KnifeReleased = Throwing.Released;
            if (Throwing.Complete) { Status = 0; ToolConsumed = true; }
            return;
        }
        if (Status == 5)
        {
            Digging!.Update(); X = Digging.X; Y = Digging.Y; Frame = Digging.Frame; _actionWait = Digging.Wait;
            if (Digging.Complete) { Status = 0; ToolConsumed = true; }
            return;
        }
        if(Status==6)
        {
            if((_tick&1)==0)
            {
                if(--_actionWait==0)Status=0;
                else {_movement=(_movement+1)&255;int fixedX=X*256+Fraction+((Facing&1)!=0?-_profile.WalkingSpeed256:_profile.WalkingSpeed256);X=fixedX>>8;Fraction=fixedX&255;Frame=(_movement>>2)&7;}
            }
            return;
        }
        if (Status == 0)
        {
            if ((trigger & 16) != 0)
            {
                if (held != HeldTool.None)
                {
                    if (held == HeldTool.Pickaxe && Digging?.TryStart(X, Y, Facing, _actionWait, Frame) == true)
                    { Status = 5; X = Digging.X; }
                    if (held == HeldTool.Knife && Throwing?.TryStart(X, Y, Facing) == true)
                    { Status = 4; Frame = Throwing.Frame; _actionWait = Throwing.Wait; }
                    return;
                }
                if (CanJump(input))
                {
                    Status = 1; _control &= ~16; Frame = 2; _jumpIndex = 0;
                    _descending = false; _verticalJump = input == 0x10;
                }
                return;
            }
            if (!Ground()) { SoundRequested?.Invoke(1); SnapX(); Fall(); return; }
            if (TryAcquireStair(input)) return;
            if ((input & 12) == 0) { Frame = 1; _actionWait = 0; return; }
            _movement = (_movement+1)&255;
            if (!WalkingBlocked())
            {
                _doorPush=0;
                int fixedX = X*256+Fraction + ((Facing&1) != 0 ? -_profile.WalkingSpeed256 : _profile.WalkingSpeed256);
                X = fixedX >> 8; Fraction = fixedX & 255;
            }
            else if(_allowRotatingDoors && (_blockingTile&0xF0)==0x50 && (_blockingTile&15) is 0 or 3 && ++_doorPush==16)
            // Native $4CED/$98CC jumps to the door activation and returns there, skipping the frame update below.
            {Status=6;_actionWait=32;SoundRequested?.Invoke(3);RotatingDoorRequested?.Invoke(X,Y,Facing);return;}
            Frame = (_movement >> 2)&7;
            return;
        }
        if (Status == 3)
        {
            if ((_control & 12) == 0) return;
            if ((_tick & 1) == 0)
            {
                if ((X & 3) == 0 && (Y & 7) == 0 && (Tile(X+8, Y+16) & 0xF0) == 0x10)
                { Status = 0; return; }
                X += (Facing & 1) != 0 ? -1 : 1;
                Y += ((StairDirection + Facing) & 1) != 0 ? -1 : 1;
                _movement = (_movement+1) & 255;
            }
            Frame = (_movement >> 2) & 7;
            return;
        }
        if (Status == 2) { Fall(); return; }
        if ((_control & 12) != 0) X += (_control & 4) != 0 ? -1 : 1;
        int delta = _jumpIndex < 0 ? 4 : _profile.JumpDeltas[_jumpIndex];
        Y += _descending ? delta : -delta;
        if (_descending) _jumpIndex--;
        else if (++_jumpIndex == _profile.JumpDeltas.Length) { _jumpIndex--; _descending = true; }
        bool collision = false;
        if (!_verticalJump && (X & 7) == 4)
        {
            int lead = (Facing&1) != 0 ? 3 : 12;
            collision = (Solid(X+lead, Y) && Solid(X+lead, Y+20)) || Solid(X+lead, Y+8) || Solid(X+lead, Y+14);
        }
        if (_descending) collision |= (Tile(X+((Facing&1)!=0?5:11), Y+15)&0xF0)==0x10 || Ground();
        if (collision) { Y &= ~7; Fall(); }
    }
}
