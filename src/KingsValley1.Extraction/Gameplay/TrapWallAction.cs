using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Gameplay;

/// <summary>Which program's falling-wall routine a <see cref="TrapWallAction"/> follows.</summary>
public enum TrapWallRules
{
    /// <summary>The 1988 expanded disk, measured at <c>$AEBD..$AF8C</c>.</summary>
    ExpandedDisk,
    /// <summary>
    /// The first cartridge program (revision <c>bbbb</c>): the wall starts 4 pixels lower, activation clears the
    /// timer, and because <c>trampaChoca</c> lowers the wrong byte an object does not stop the wall.
    /// </summary>
    CartridgeFirst,
    /// <summary>The corrected cartridge program (<c>VERSION2</c>): objects stop the wall and map ID 1 ends it.</summary>
    CartridgeRevised,
}

/// <summary>
/// A falling wall (<c>MurosTrampa</c>). Vick standing on its trigger point starts it; it searches up for a
/// ceiling, then drops 4 pixels every 32 timer counts, drawing map IDs <c>19h</c>/<c>1Ah</c>, until it meets a
/// platform. A grounded Vick under it is crushed.
/// </summary>
public sealed class TrapWallAction(NativeObject source, TrapWallRules rules = TrapWallRules.ExpandedDisk)
{
    public int State { get; private set; }
    public int Y { get; private set; } = source.Position.Y;
    public bool ResetTimer { get; private set; }
    public bool KilledPlayer { get; private set; }
    public TrapWallSnapshot Capture() => new(State, Y);
    public void Restore(TrapWallSnapshot s) { State = s.State; Y = s.Y; ResetTimer = false; KilledPlayer = false; }
    private int Column => source.Position.Room * 32 + source.Position.X / 8;

    public bool Step(int tick, int[][] map, int playerX, int playerY, int playerStatus)
    {
        ResetTimer = false; KilledPlayer = false;
        if (State == 0) return Activate(map, playerX, playerY);
        if (State != 1 || (tick & 31) != 0) return false;
        Y = (Y + 4) & 255;
        int cell = map[Y / 8][Column];
        if ((Y & 7) == 0 && cell != 0)
        {
            bool closes = (cell & 0xF0) == 0x10 || (rules == TrapWallRules.CartridgeRevised && cell == 1);
            if (!closes)
            {
                // The first cartridge program lowers the X fraction instead of Y: the wall keeps its new Y.
                if (rules != TrapWallRules.CartridgeFirst) Y = (Y - 4) & 255;
                return false;
            }
            State = 2; map[Y / 8][Column] = cell == 0x14 ? 0x14 : 0x13; return true;
        }
        map[Y / 8][Column] = (Y & 7) == 0 ? 0x1A : 0x19;
        if (playerStatus == 0)
            foreach (int offset in new[] { 5, 11 })
            {
                int x = playerX + offset;
                if (x >= 0 && x < 768 && playerY >= 0 && playerY < 192 && map[playerY / 8][x / 8] is 0x19 or 0x1A) KilledPlayer = true;
            }
        return true;
    }

    private bool Activate(int[][] map, int playerX, int playerY)
    {
        if (playerX != source.Position.Room * 256 + source.Position.X || playerY != Y) return false;
        int row = Y / 8, empty = 0;
        if (rules == TrapWallRules.ExpandedDisk)
        {
            while (row >= 1 && map[row][Column] == 0) { empty++; row--; }
            if (row == 0) map[row][Column] = 0x12;
        }
        else
        {
            // trampaTecho counts empty cells up to a ceiling. Reaching above the top row, the original writes
            // its brick outside the map (RAM before MapaRAM), which the managed map does not hold.
            while (row >= 0 && map[row][Column] == 0) { empty++; row--; }
        }
        bool first = rules != TrapWallRules.CartridgeRevised;
        Y = (Y - (empty * 8 - (first ? 4 : 0))) & 255;
        State = 1; ResetTimer = first;
        return true;
    }
}
