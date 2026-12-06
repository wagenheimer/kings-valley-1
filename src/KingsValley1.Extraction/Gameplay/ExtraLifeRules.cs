namespace KingsValley1.Extraction.Gameplay;

/// <summary>Native BCD ten-thousand-block reward counter; score restoration is not a reward event.</summary>
public sealed class ExtraLifeRules(int initialScore=0, byte nativeCounter=0)
{
    private int _score=initialScore;
    public byte NativeCounter { get; private set; }=nativeCounter;
    private static byte Bcd(int value)=>(byte)(((value/10)<<4)|(value%10));
    public bool ObserveScore(int score)
    {
        int previous=_score; _score=score;
        if(score<previous || score/10_000<=previous/10_000) return false;
        if(NativeCounter>=Bcd(score/10_000)) return false;
        int counter=(NativeCounter>>4)*10+(NativeCounter&15)+2;
        NativeCounter=counter>=100 ? (byte)255 : Bcd(counter);
        return true;
    }
    public void RestoreScore(int score) => _score=score;
    public ExtraLifeSnapshot Capture() => new(_score,NativeCounter);
    public void Restore(ExtraLifeSnapshot s) { _score=s.Score; NativeCounter=s.NativeCounter; }
    public void Reset() { _score=0; NativeCounter=0; }
}
