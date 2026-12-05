using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// Level pictures drawn a second time at the window's own resolution. The editor is laid out at 480 x 300 and
/// scaled up, so a picture reduced to fit that layout loses most of its pixels. Each browser picture records its
/// logical box; after the scaled frame is on screen the full artwork is drawn into the same box in window pixels:
/// point-sampled enlargement (whole multiples from 2x) when it fits, otherwise a box-filtered reduction to exactly the
/// pixels available. The low-resolution picture stays underneath for the smoke captures.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private sealed record LevelArt(Color[] Pixels, int Width, int Height);

    private readonly Dictionary<CustomLevel, LevelArt?> _art = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(CustomLevel, int, int), Texture2D> _sharp = [];
    private readonly List<(CustomLevel Level, Rectangle Box)> _sharpQueue = [];

    /// <summary>Every room side by side, play area only (rows 8..176), with the game's own artwork.</summary>
    private LevelArt? Art(CustomLevel? level)
    {
        if (level == null || !Compatible(level)) return null;
        if (_art.TryGetValue(level, out var cached)) return cached;
        LevelArt? art = null;
        try
        {
            const int top = 8, rows = 168;
            var native = LevelConverter.ToNative(Drawable(level));
            int width = 256 * level.Rooms;
            var full = new Color[width * rows];
            for (int room = 0; room < level.Rooms; room++)
            {
                var pixels = Palette(_session.StagePreviewIndices(native, level.TemplatePyramid, room));
                for (int y = 0; y < rows; y++) Array.Copy(pixels, (y + top) * 256, full, y * width + room * 256, 256);
            }
            art = new LevelArt(full, width, rows);
        }
        catch (InvalidDataException) { }
        return _art[level] = art;
    }

    /// <summary>Asks for the level's full artwork to be drawn into this logical box once the frame is on screen.</summary>
    private void QueueSharp(CustomLevel? level, Rectangle box)
    {
        if (level != null && Art(level) != null) _sharpQueue.Add((level, box));
    }

    private void DrawSharpPictures(SpriteBatch batch)
    {
        if (_sharpQueue.Count == 0) return;
        float sx = _screen.Width / (float)LogicalWidth, sy = _screen.Height / (float)LogicalHeight;
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        foreach (var (level, box) in _sharpQueue)
        {
            var art = Art(level)!;
            var area = new Rectangle(_screen.X + (int)MathF.Round(box.X * sx), _screen.Y + (int)MathF.Round(box.Y * sy),
                (int)MathF.Round(box.Width * sx), (int)MathF.Round(box.Height * sy));
            batch.Draw(_font.Pixel, area, Color.Black);
            float fit = Math.Min(area.Width / (float)art.Width, area.Height / (float)art.Height);
            int w, h;
            Texture2D texture;
            if (fit >= 1)
            {
                // Whole multiples from 2x up keep every pixel square; between 1x and 2x, filling the box reads
                // better than leaving it half empty, at the cost of a few doubled pixel rows.
                float k = fit >= 2 ? MathF.Floor(fit) : fit;
                w = (int)(art.Width * k); h = (int)(art.Height * k);
                texture = SharpTexture(level, art, art.Width, art.Height);
            }
            else
            {
                w = Math.Max(1, (int)(art.Width * fit)); h = Math.Max(1, (int)(art.Height * fit));
                texture = SharpTexture(level, art, w, h);
            }
            batch.Draw(texture, new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h), Color.White);
        }
        batch.End();
        _sharpQueue.Clear();
    }

    private Texture2D SharpTexture(CustomLevel level, LevelArt art, int width, int height)
    {
        if (_sharp.TryGetValue((level, width, height), out var cached)) return cached;
        var texture = new Texture2D(_device, width, height);
        texture.SetData(width == art.Width && height == art.Height ? art.Pixels : Downscale(art.Pixels, art.Width, art.Height, width, height));
        return _sharp[(level, width, height)] = texture;
    }

    private void ClearSharpPictures()
    {
        foreach (var texture in _sharp.Values) texture.Dispose();
        _sharp.Clear();
        _art.Clear();
        _sharpQueue.Clear();
    }
}
