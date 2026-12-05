using KingsValley1.Bootstrap;

namespace KingsValley1.Extraction.Tests;

public sealed class WindowSizingTests
{
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void InitialSize_KeepsTheDefaultWindow_WhenItFits(int screenWidth, int screenHeight)
    {
        Assert.Equal((1024, 848), WindowSizing.InitialSize(screenWidth, screenHeight));
    }

    [Theory]
    [InlineData(1366, 768, 512, 424)]   // common notebook panel
    [InlineData(1280, 720, 512, 424)]   // 1920x1080 at 150% scaling
    [InlineData(1536, 864, 768, 636)]   // 1920x1080 at 125% scaling
    public void InitialSize_UsesTheLargestWholeScale_WithinEightyPercent(
        int screenWidth, int screenHeight, int expectedWidth, int expectedHeight)
    {
        var (width, height) = WindowSizing.InitialSize(screenWidth, screenHeight);

        Assert.Equal((expectedWidth, expectedHeight), (width, height));
        Assert.True(width <= screenWidth * WindowSizing.MaxScreenFraction);
        Assert.True(height <= screenHeight * WindowSizing.MaxScreenFraction);
    }

    [Fact]
    public void InitialSize_ScalesBelowOne_OnATinyScreen()
    {
        Assert.Equal((193, 160), WindowSizing.InitialSize(300, 200));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 900)]
    public void InitialSize_KeepsTheDefault_WhenTheScreenIsUnknown(int screenWidth, int screenHeight)
    {
        Assert.Equal((1024, 848), WindowSizing.InitialSize(screenWidth, screenHeight));
    }
}

public sealed class ShellLauncherTests
{
    [Theory]
    [InlineData(ShellLauncher.HostOs.Windows, "explorer.exe")]
    [InlineData(ShellLauncher.HostOs.MacOs, "open")]
    [InlineData(ShellLauncher.HostOs.Linux, "xdg-open")]
    public void CreateStartInfo_OpensOutsideTheGameProcess(ShellLauncher.HostOs os, string program)
    {
        const string report = @"C:\Users\Some One\AppData\Local\KingsValley1\Reports\abc\index.html";

        var info = ShellLauncher.CreateStartInfo(report, os);

        Assert.Equal(program, info.FileName);
        Assert.False(info.UseShellExecute);
        Assert.Equal(new[] { report }, info.ArgumentList.ToArray());
    }

    [Fact]
    public void CreateStartInfo_RejectsAnEmptyPath()
    {
        Assert.Throws<ArgumentException>(() => ShellLauncher.CreateStartInfo(" ", ShellLauncher.HostOs.Windows));
    }
}
