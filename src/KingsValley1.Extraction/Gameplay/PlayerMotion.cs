namespace KingsValley1.Extraction.Gameplay;

/// <summary>Initial managed motion slice: walking, platform/door blocking, jumping and falling. Stair actions and tools are separate work.</summary>
public sealed class PlayerMotion
{
    private readonly int[][] _map;
    private readonly MotionProfile _profile;
    private int _previous, _control, _jumpIndex, _movement;
    private bool _descending, _verticalJump;
    public int X { get; private set; }
    public int Fraction { get; private set; }
    public int Y { get; private set; }
    public int Facing { get; private set; } = 1;
    public int Status { get; private set; }
    public int Frame { get; private set; } = 1;

    public PlayerMotion(int[][] map, MotionProfile profile, int x, int y)
    {
        if (map.Length != 24 || map.Any(row => row.Length != 96) || profile.JumpDeltas.Length == 0)
            throw new InvalidDataException("Invalid player motion data.");
        _map = map; _profile = profile; X = x; Y = y;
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
        if (Ground(true)) { Status = 0; return; }
        SnapX(); Y = (Y + 4) & 0xFC;
    }
    private bool WalkingBlocked()
    {
        int offset = X & 7;
        if (offset != 0 && offset != 4) return false;
        int family = offset == 0 ? 0x50 : 0x10;
        int column = X/8;
        if ((Facing & 1) == 0) column += offset == 0 ? 1 : 2;
        return (Tile(column*8, Y)&0xF0) == family || (Tile(column*8, Y+8)&0xF0) == family;
    }
    private bool CanJump(int input)
    {
        if (Y == 0 || Solid(X+4, Y-2) || Solid(X+10, Y-2)) return false;
        if ((input & 12) == 0) return true;
        int lead = (Facing & 1) != 0 ? 3 : 12;
        if (!Solid(X+lead, Y+4)) return !Solid(X+lead, Y-4);
        return !Solid(X+lead, Y-4) && !Solid(X+lead, Y-12) && !Solid(X+8, Y-12);
    }
    public void Step(int input)
    {
        int trigger = input & ~_previous; _previous = input;
        if (Status == 0)
        {
            _control = input;
            if ((input & 12) != 0) Facing = (input >> 2) & 3;
            if ((trigger & 16) != 0)
            {
                if (CanJump(input))
                {
                    Status = 1; _control &= ~16; Frame = 2; _jumpIndex = 0;
                    _descending = false; _verticalJump = (input & 12) == 0;
                }
                return;
            }
            if (!Ground()) { SnapX(); Fall(); return; }
            if ((input & 12) == 0) { Frame = 1; return; }
            _movement = (_movement+1)&255;
            if (!WalkingBlocked())
            {
                int fixedX = X*256+Fraction + ((Facing&1) != 0 ? -_profile.WalkingSpeed256 : _profile.WalkingSpeed256);
                X = fixedX >> 8; Fraction = fixedX & 255;
            }
            Frame = (_movement >> 2)&7;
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
