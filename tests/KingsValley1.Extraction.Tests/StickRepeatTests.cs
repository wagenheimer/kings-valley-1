using KingsValley1.Bootstrap;

namespace KingsValley1.Extraction.Tests;

public sealed class StickRepeatTests
{
    [Theory]
    [InlineData(0f, 1f, PadDirection.Up)]
    [InlineData(0f, -1f, PadDirection.Down)]
    [InlineData(-1f, 0f, PadDirection.Left)]
    // Up a little off-center is only up: a menu must not also change a left/right setting.
    [InlineData(0.4f, 0.8f, PadDirection.Up)]
    [InlineData(0.9f, -0.3f, PadDirection.Right)]
    // A resting thumb does nothing.
    [InlineData(0.3f, 0.3f, 0)]
    public void MenuReadsOnlyTheStrongerAxis(float x, float y, int expected)
    {
        Assert.Equal(expected, StickRepeat.MenuDirection(x, y));
    }

    [Fact]
    public void TiltStepsOnceThenRepeatsWhileHeld()
    {
        var stick = new StickRepeat();
        var steps = new List<int>();
        for (int frame = 0; frame < StickRepeat.FirstRepeat + StickRepeat.NextRepeat * 2 + 1; frame++)
        {
            stick.Step(PadDirection.Down);
            if (stick.Down) steps.Add(frame);
        }
        Assert.Equal([0, StickRepeat.FirstRepeat, StickRepeat.FirstRepeat + StickRepeat.NextRepeat, StickRepeat.FirstRepeat + StickRepeat.NextRepeat * 2], steps);
    }

    [Fact]
    public void ReleasingAndTiltingAgainStepsAtOnce()
    {
        var stick = new StickRepeat();
        stick.Step(PadDirection.Up);
        Assert.True(stick.Up);
        stick.Step(0);
        Assert.Equal(0, stick.Pressed);
        stick.Step(PadDirection.Up);
        Assert.True(stick.Up);
    }
}
