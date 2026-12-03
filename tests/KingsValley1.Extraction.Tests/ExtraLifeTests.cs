using KingsValley1.Extraction.Gameplay;
namespace KingsValley1.Extraction.Tests;
public class ExtraLifeTests
{
    [Fact]
    public void AwardsAtTenThousandThenEveryTwentyThousand()
    {
        var rules = new ExtraLifeRules();
        var awards = new List<int>();
        for (int score=500;score<1_000_000;score+=500) if(rules.ObserveScore(score)) awards.Add(score);
        Assert.Equal(Enumerable.Range(0,50).Select(i=>10_000+i*20_000),awards);
        Assert.Equal(255,rules.NativeCounter);
        Assert.False(rules.ObserveScore(0));
        Assert.False(rules.ObserveScore(10_000));
    }
    [Fact]
    public void RestoringScorePreservesAwardCounterWithoutAwardingAgain()
    {
        var rules=new ExtraLifeRules();
        Assert.True(rules.ObserveScore(10_000));
        rules.RestoreScore(0); rules.RestoreScore(10_000);
        Assert.False(rules.ObserveScore(10_000));
        Assert.False(rules.ObserveScore(20_000));
        Assert.True(rules.ObserveScore(30_000));
    }
    [Fact]
    public void ChecksOnlyWhenTheHighScoreByteIncreases()
    {
        var rules=new ExtraLifeRules(initialScore:15_000);
        Assert.False(rules.ObserveScore(15_500));
        Assert.False(rules.ObserveScore(9_500));
        Assert.True(rules.ObserveScore(10_000));
    }
}
