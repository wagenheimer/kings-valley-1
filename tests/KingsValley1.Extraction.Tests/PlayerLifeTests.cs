using KingsValley1.Extraction.Gameplay;
namespace KingsValley1.Extraction.Tests;
public class PlayerLifeTests
{
    private static PlayerContactRules Contact()=>new(new PickupRules(5,10,8,16));
    private static DeathProfile Profile()=>new(5,Contact(),49,new byte[9]);
    [Fact]
    public void SpritesRemainFrozenForTheDeathSoundThenDisappearOnTheFirstWipeColumn()
    {
        var life=new PlayerLifeCycle(Profile());life.TryDie();
        for(int tick=0;tick<49;tick++){Assert.True(life.ActorsVisible);life.Step();}
        Assert.Equal(PlayerLifeState.Wiping,life.State);Assert.Equal(0,life.WipeColumns);Assert.True(life.ActorsVisible);
        life.Step();Assert.Equal(1,life.WipeColumns);Assert.False(life.ActorsVisible);
        while(life.State==PlayerLifeState.Wiping){Assert.False(life.ActorsVisible);life.Step();}
        Assert.True(life.ActorsVisible);
    }
    [Fact]
    public void PlayerStairsUseTheWorldClockAfterAnAttemptIsRebuilt()
    {
        var map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[11],0x12); map[10][4]=0x22;
        var player=new PlayerMotion(map,new MotionProfile(168,[4,2,0],new byte[10]),28,72);
        player.Step(9); Assert.Equal(3,player.Status);
        player.Step(8,HeldTool.None,2); Assert.Equal(29,player.X);
    }
    [Theory]
    [InlineData(-6,0,false)] [InlineData(-5,0,true)] [InlineData(4,0,true)] [InlineData(5,0,false)]
    [InlineData(0,-9,false)] [InlineData(0,-8,true)] [InlineData(0,7,true)] [InlineData(0,8,false)]
    public void ContactUsesTheNativePlayerBounds(int dx,int dy,bool hit)=>Assert.Equal(hit,Contact().Touches(80+dx,80+dy,0,80,80,0));
    [Fact]
    public void StairContactRequiresBothActorsToBeOnStairsAndInTheSameRoom()
    {
        Assert.False(Contact().Touches(80,80,0,80,80,3)); Assert.False(Contact().Touches(80,80,3,80,80,0));
        Assert.True(Contact().Touches(80,80,3,80,80,3)); Assert.False(Contact().Touches(80,80,3,336,80,3));
        foreach(int state in new[] {4,5,6,8}) Assert.False(Contact().Touches(80,80,0,80,80,state));
    }
    [Fact]
    public void DeathWaitsForMusicAndTheFullWipeBeforeConsumingAReserve()
    {
        var life=new PlayerLifeCycle(Profile()); Assert.Equal(4,life.Reserves); Assert.True(life.TryDie()); Assert.False(life.TryDie());
        for(int tick=1;tick<49;tick++) { Assert.False(life.Step()); Assert.Equal(PlayerLifeState.WaitingForDeathMusic,life.State); }
        life.Step(); Assert.Equal(PlayerLifeState.Wiping,life.State); Assert.Equal(4,life.Reserves);
        for(int column=1;column<=32;column++) { Assert.False(life.Step()); Assert.Equal(column,life.WipeColumns); }
        Assert.True(life.Step()); Assert.Equal(3,life.Reserves); Assert.Equal(PlayerLifeState.Alive,life.State);
    }
    [Fact]
    public void FiveAttemptsEndInGameOverWithNoNegativeReserve()
    {
        var life=new PlayerLifeCycle(Profile());
        for(int attempt=0;attempt<5;attempt++)
        {
            Assert.True(life.TryDie()); for(int tick=0;tick<49;tick++) life.Step();
            if(attempt<4) for(int tick=0;tick<33;tick++) life.Step();
        }
        Assert.Equal(PlayerLifeState.GameOver,life.State); Assert.Equal(0,life.Reserves);
        for(int tick=0;tick<100;tick++) Assert.False(life.Step()); Assert.False(life.TryDie());
    }
    [Fact]
    public void DeathWaitComesFromTheNativeToneSequence()
    {
        Assert.Equal(13,DeathProfile.ReadToneDuration([0x26,0xE1,0x80,0xD1,0,0xFF]));
        Assert.Throws<InvalidDataException>(()=>DeathProfile.ReadToneDuration([0x26,0xE1]));
        Assert.Throws<InvalidDataException>(()=>DeathProfile.ReadToneDuration([0xFE,0xFF]));
    }

    [Fact]
    public void StageClearWipeShowsOneMoreLifeAndTakesItBackLikeNativeInitStage()
    {
        // After the ending native stage clear raises Vidas and InitStage lowers it again when the wipe ends.
        var life=new PlayerLifeCycle(Profile());
        life.BeginStageClearWipe();
        Assert.Equal((PlayerLifeState.Wiping,5),(life.State,life.Reserves));
        int steps=1;
        while(!life.Step()) steps++;
        Assert.Equal(33,steps);
        Assert.Equal((PlayerLifeState.Alive,4),(life.State,life.Reserves));
    }
}
