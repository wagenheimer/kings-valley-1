using System.Diagnostics;

namespace KingsValley1.Desktop;

/// <summary>Opens the offline extraction report in the user's default browser.</summary>
internal static class ReportLauncher
{
    public static void Open(string? path)
    {
        if (path == null || !File.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        // Opening is a convenience: without a browser the path is still printed and offered in the menu.
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        { Console.WriteLine("Could not open the extraction report: " + ex.Message); }
    }
}
