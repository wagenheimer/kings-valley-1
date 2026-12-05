using KingsValley1.Bootstrap;

namespace KingsValley1.Desktop;

/// <summary>Opens the offline extraction report in the user's default browser, outside the game process.</summary>
internal static class ReportLauncher
{
    // Opening is a convenience: without a browser the path is still printed and offered in the menu.
    public static void Open(string? path)
    {
        if (path == null || !File.Exists(path)) return;
        if (!ShellLauncher.Open(path)) Console.WriteLine("Could not open the extraction report: " + path);
    }
}
