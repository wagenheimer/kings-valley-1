using System.Text.Json;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Desktop;

/// <summary>
/// <c>KV1_TRACE=&lt;file.jsonl&gt;</c> writes one line per gameplay tick (frame, pyramid, room, player position,
/// gems, tool, lives), which is how a scripted run is tuned without watching it.
/// </summary>
internal static class DemoTrace
{
    private static readonly string? TracePath = Environment.GetEnvironmentVariable("KV1_TRACE");
    private static StreamWriter? _writer;
    private static int _stagePyramid = -1;

    public static void Write(RoomViewerSession session, int input)
    {
        if (string.IsNullOrWhiteSpace(TracePath)) return;
        _writer ??= new StreamWriter(TracePath) { AutoFlush = true };
        if (session.Pyramid != _stagePyramid)
        {
            // The pyramid's layout once, so a route can be planned from the trace file alone.
            _stagePyramid = session.Pyramid;
            var stage = session.OriginalStage(session.Pyramid);
            _writer.WriteLine(JsonSerializer.Serialize(new
            {
                stage = session.Pyramid + 1,
                objects = stage.Objects.Select(o => new { o.Kind, o.Position.Room, o.Position.X, o.Position.Y }),
                doors = stage.Doors.Where(d => d.Exists).Select(d => new { d.Slot, d.Position?.Room, d.Position?.X, d.Position?.Y, d.DestinationPyramid }),
                terrain = stage.Terrain.Select(row => string.Concat(row.Select(t => t.ToString("X2"))))
            }));
        }
        var player = session.Player;
        var mummies = session.Mummies.Where(m => m.Visible).Select(m => new[] { m.X, m.Y }).ToArray();
        _writer.WriteLine(JsonSerializer.Serialize(new
        {
            f = DemoInput.Ticks, input, p = session.Pyramid + 1, r = session.Room, x = player?.X, y = player?.Y,
            st = player?.Status, gems = session.GemsCollected, of = session.TotalGems, held = session.Held.ToString(),
            life = session.LifeState.ToString(), spare = session.Reserves, score = session.Score,
            door = session.DoorTransitionActive, map = session.MapSequence != null, mum = mummies
        }));
    }
}
