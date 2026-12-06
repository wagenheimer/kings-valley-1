using Microsoft.Xna.Framework;

namespace KingsValley1.Desktop;

internal sealed partial class LevelEditorScreen
{
    /// <summary>
    /// A scripted demo's target in window pixels: <c>button:LABEL</c>, <c>tile:HEX</c> or <c>row:N</c> as drawn in
    /// the last frame, or <c>cell:x,y</c> in the room being edited. Null while the target is not on screen.
    /// </summary>
    internal Point? ResolveDemoTarget(string target)
    {
        if (target.StartsWith("cell:", StringComparison.Ordinal))
        {
            var parts = target[5..].Split(',');
            int cx = int.Parse(parts[0]), cy = int.Parse(parts[1]);
            if (_editor.Room < FirstShownRoom || _editor.Room >= FirstShownRoom + ShownRooms) return null;
            var (origin, scale) = ScreenView();
            float x = ((_editor.Room - FirstShownRoom) * RoomWidth + cx * 8 + 4) * scale + origin.X;
            float y = (cy * 8 + 4) * scale + origin.Y;
            return new Point((int)MathF.Round(x), (int)MathF.Round(y));
        }
        if (!_demoTargets.TryGetValue(target, out var area)) return null;
        float unit = _screen.Width / (float)LogicalWidth;
        return new Point((int)MathF.Round(_screen.X + area.Center.X * unit), (int)MathF.Round(_screen.Y + area.Center.Y * unit));
    }
}
