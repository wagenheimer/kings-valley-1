using System.Text;

namespace KingsValley1.Desktop;

/// <summary>Writes everything to the console and to the log file, so a player can send the log of a crash.</summary>
internal sealed class TeeWriter(TextWriter console, TextWriter file) : TextWriter
{
    private readonly object _lock = new();

    public override Encoding Encoding => console.Encoding;

    public override void Write(char value)
    {
        lock (_lock) { console.Write(value); TryWrite(() => file.Write(value)); }
    }

    public override void Write(string? value)
    {
        lock (_lock) { console.Write(value); TryWrite(() => file.Write(value)); }
    }

    public override void WriteLine(string? value)
    {
        lock (_lock) { console.WriteLine(value); TryWrite(() => file.WriteLine(value)); }
    }

    public override void Flush()
    {
        lock (_lock) { console.Flush(); TryWrite(file.Flush); }
    }

    // A full disk or a removed drive must not stop the game: the console still gets the text.
    private static void TryWrite(Action write)
    {
        try { write(); }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }
}
