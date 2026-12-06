namespace KingsValley1.Extraction.Gameplay;

public sealed record PlayerContactRules(PickupRules Bounds)
{
    public bool Touches(int playerX,int playerY,int playerStatus,int mummyX,int mummyY,int mummyStatus)
    {
        if(mummyStatus is not (0 or 1 or 2 or 3 or 7) || playerX/256!=mummyX/256) return false;
        if((playerStatus==3 || mummyStatus==3) && playerStatus!=mummyStatus) return false;
        return Bounds.Touches(playerX&255,playerY,mummyX&255,mummyY);
    }
}

public sealed record DeathProfile(int InitialLives,PlayerContactRules Contact,int MusicTicks,byte[] GameOverTiles)
{
    public static DeathProfile FromCartridge(byte[] image)
    {
        bool revised=CartridgeInspector.Inspect(image).Sha1 switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81"=>true,
            "bbbb29b2b4e627e874107faed8445843380b0414"=>false,
            _=>throw new InvalidDataException("No measured death profile exists for this cartridge.")
        };
        var hit=image.AsSpan((revised?0x5CF6:0x5CD2)-0x4000,4);
        return new(image[0x4323-0x4000],new(new(hit[0],hit[1],hit[2],hit[3])),ReadToneDuration(image.AsSpan((revised?0x7DCE:0x7DCF)-0x4000)),image.AsSpan(0x47F4-0x4000,9).ToArray());
    }
    /// <summary>Timing-only decoder for the verified finite tonal death stream; this does not synthesize audio.</summary>
    public static int ReadToneDuration(ReadOnlySpan<byte> stream)
    {
        int cursor=0,duration=1,ticks=1;
        while(cursor<stream.Length)
        {
            int command=stream[cursor++];
            if(command==255) return ticks;
            if(command==254) throw new InvalidDataException("Loop commands are unsupported in the finite death timing stream.");
            if((command&240)==32)
            {
                duration=command&15;
                if(duration==0 || cursor>=stream.Length) throw new InvalidDataException("Invalid death note duration.");
                command=stream[cursor++];
            }
            if(command>=254 || (command&240)==16 || cursor>=stream.Length) throw new InvalidDataException("Invalid or truncated tonal death stream.");
            cursor++; ticks+=duration;
        }
        throw new InvalidDataException("Death timing stream has no terminator.");
    }
}

public enum PlayerLifeState { Alive,WaitingForDeathMusic,Wiping,GameOver }
public sealed class PlayerLifeCycle(DeathProfile profile)
{
    public PlayerLifeState State { get; private set; }
    public int Reserves { get; private set; }=profile.InitialLives-1;
    public int MusicRemaining { get; private set; }
    public int WipeColumns { get; private set; }
    public int Version { get; private set; }
    public bool ActorsVisible => State!=PlayerLifeState.Wiping || WipeColumns==0;
    public LifeSnapshot Capture() => new(State,Reserves,MusicRemaining,WipeColumns,Version);
    public void Restore(LifeSnapshot s) { State=s.State; Reserves=s.Reserves; MusicRemaining=s.MusicRemaining; WipeColumns=s.WipeColumns; Version=s.Version; }
    public void AwardExtraLife() { Reserves=(Reserves+1)&255; Version++; }
    public void RestoreReserves(int reserves) { Reserves=Math.Clamp(reserves,0,99); State=PlayerLifeState.Alive; WipeColumns=0; MusicRemaining=0; Version++; }
    /// <summary>
    /// Native stage clear after the ending: one more life, then InitStage's column wipe, which takes that life
    /// again when it ends (the original's Vidas go up by one and back down).
    /// </summary>
    public void BeginStageClearWipe() { Reserves=(Reserves+1)&255; State=PlayerLifeState.Wiping; WipeColumns=0; MusicRemaining=0; Version++; }
    public bool TryDie()
    {
        if(State!=PlayerLifeState.Alive) return false;
        State=PlayerLifeState.WaitingForDeathMusic; MusicRemaining=profile.MusicTicks; WipeColumns=0; Version++; return true;
    }
    /// <returns>True only on the update that requires a clean attempt rebuild.</returns>
    public bool Step()
    {
        if(State==PlayerLifeState.WaitingForDeathMusic)
        {
            if(--MusicRemaining==0) { State=Reserves==0?PlayerLifeState.GameOver:PlayerLifeState.Wiping; Version++; }
        }
        else if(State==PlayerLifeState.Wiping)
        {
            Version++;
            if(WipeColumns<32) WipeColumns++;
            else { Reserves--; WipeColumns=0; State=PlayerLifeState.Alive; return true; }
        }
        return false;
    }
}
