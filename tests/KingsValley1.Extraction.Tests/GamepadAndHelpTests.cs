using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Tests;

public sealed class GamepadAndHelpTests
{
    [Theory]
    [InlineData(1f, 0f, PadDirection.Right)]
    [InlineData(0.707f, 0.707f, PadDirection.Right | PadDirection.Up)]
    // A diagonal pushed mostly upward (about 65 degrees) used to lose its horizontal part.
    [InlineData(0.42f, 0.9f, PadDirection.Right | PadDirection.Up)]
    [InlineData(-0.42f, 0.9f, PadDirection.Left | PadDirection.Up)]
    // Mostly sideways with a little lift stays a plain walk.
    [InlineData(0.95f, 0.3f, PadDirection.Right)]
    [InlineData(0.05f, -1f, PadDirection.Down)]
    [InlineData(0.2f, 0.2f, 0)]
    public void StickKeepsTheHorizontalPartOfADiagonal(float x, float y, int expected)
    {
        Assert.Equal(expected, PadDirection.Read(x, y, false, false, false, false));
    }

    [Fact]
    public void DpadDiagonalSendsBothDirectionsAndOppositesCancel()
    {
        Assert.Equal(PadDirection.Up | PadDirection.Right, PadDirection.Read(0, 0, true, false, false, true));
        Assert.Equal(PadDirection.Up | PadDirection.Left, PadDirection.Read(0, 0, true, true, true, true));
    }

    [Fact]
    public void HoldingRightAndUpWalksToTheStairAndClimbsIt()
    {
        int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[32]).ToArray();
        Array.Fill(terrain[15], 0x12);
        for (int x = 11; x < 22; x++) terrain[7][x] = 0x12;
        var stage = new NativeStage(0, 0, 32, [0, 0x30], terrain, [], [new("stair", [112, 33], new(112, 32, 0))]);
        var player = new PlayerMotion(NativeRoomAssembler.Assemble(stage).Compose(), new MotionProfile(168, [4, 2, 0], [0, 0, 0]), 4, 104);
        int input = PadDirection.Read(0.42f, 0.9f, false, false, false, false);

        for (int i = 0; i < 400 && player.Status != 3; i++) player.Step(input);
        Assert.Equal(3, player.Status);
        Assert.True(player.X > 4);
        for (int i = 0; i < 400 && player.Status == 3; i++) player.Step(input);
        Assert.Equal(0, player.Status);
        Assert.Equal(40, player.Y);
    }

    [Fact]
    public void HelpShowsTheGamePagesFirstAndTheAppPageLast()
    {
        Assert.All(HelpBook.Pages.TakeWhile(p => p != HelpBook.FirstAppPage), p => Assert.True(HelpBook.IsGamePage(p)));
        Assert.Equal(HelpBook.FirstAppPage, HelpBook.Pages[^1]);

        var book = new HelpBook();
        book.Advance();
        Assert.True(book.IsOpen);
        Assert.Equal(HelpPage.GoalAndControls, book.Page);
        book.Turn(-1);
        Assert.Equal(1, book.PageNumber);
        for (int i = 1; i < HelpBook.Pages.Length; i++) book.Advance();
        Assert.Equal(HelpBook.Pages.Length, book.PageNumber);
        book.Advance();
        Assert.False(book.IsOpen);
    }
}
