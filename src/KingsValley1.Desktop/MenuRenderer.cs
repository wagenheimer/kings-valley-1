using KingsValley1.Bootstrap;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// What the main menu needs beyond the menu itself: the game's title art and where its logo is, the frame count for the pointer's sway,
/// and the updates since PLAY was chosen (PLAY flashes while the start tune plays; -1 otherwise).
/// </summary>
internal readonly record struct StartupArt(Texture2D? Logo, Rectangle LogoSource, int Frame, int StartFrames);

internal static class MenuRenderer
{
    internal static readonly Color Bg = new(10, 12, 22);
    internal static readonly Color Panel = new(20, 24, 42);
    internal static readonly Color Border = new(218, 178, 72);
    internal static readonly Color TitleColor = new(245, 212, 92);
    internal static readonly Color TextColor = new(226, 230, 240);
    internal static readonly Color MutedColor = new(156, 166, 186);
    internal static readonly Color SelectedBg = new(56, 48, 22);
    internal static readonly Color ErrorColor = new(235, 96, 96);

    /// <summary>The startup panel's inner bottom edge.</summary>
    private const int PanelBottom = 181;

    /// <summary>The ready menu: where its rows start and end, and the rows of the title art it shows above them.</summary>
    private const int ReadyItemsTop = 104, ReadyItemsBottom = 180, LogoHeight = 78, LogoTop = 6;

    public static Rectangle[] StartupItemBounds(StartupMenuController menu)
    {
        var items = menu.Items;
        var bounds = new Rectangle[items.Count];
        if (menu.Phase == StartupPhase.Ready)
        {
            int rowStep = items.Count <= 1 ? 11 : Math.Min(11, (ReadyItemsBottom - ReadyItemsTop - 10) / (items.Count - 1));
            for (int i = 0; i < items.Count; i++)
                bounds[i] = new Rectangle(44, ReadyItemsTop + i * rowStep, 168, 10);
            return bounds;
        }
        int step = menu.Phase == StartupPhase.NeedsRom && menu.Editions.Length == 2 ? 13 : 14;
        int startY = menu.Phase switch
        {
            StartupPhase.Guide => 168,
            StartupPhase.NeedsRom when menu.Editions.Length == 2 => 104,
            _ => 114
        };
        // Never let the last row leave the panel, whatever the number of items.
        startY = Math.Min(startY, PanelBottom - 2 - (items.Count - 1) * step - 12);
        for (int i = 0; i < items.Count; i++)
            bounds[i] = new Rectangle(24, startY + i * step, 208, 12);
        return bounds;
    }

    public static void DrawStartup(SpriteBatch batch, PixelFont font, StartupMenuController menu, StartupArt art = default)
    {
        if (menu.Phase == StartupPhase.Ready) { DrawReady(batch, font, menu, art); return; }
        DrawBox(batch, font.Pixel, new Rectangle(0, 0, 256, 192), Bg, Bg);
        DrawBox(batch, font.Pixel, new Rectangle(12, 10, 232, 172), Panel, Border);
        font.DrawCentered(batch, "KING'S VALLEY I", 128, 20, TitleColor);
        font.DrawCentered(batch, "INDEPENDENT REMAKE", 128, 31, MutedColor);

        if (menu.Phase == StartupPhase.Guide)
        {
            DrawGuideLines(batch, font, 46);
        }
        else if (menu.Phase == StartupPhase.Extracting)
        {
            font.DrawCentered(batch, "PREPARING GAME DATA...", 128, 72, TitleColor);
            foreach (var (line, idx) in Wrap(menu.StatusMessage, 34).Take(4).Select((l, i) => (l, i)))
                font.DrawCentered(batch, line, 128, 92 + idx * 10, TextColor);
        }
        else if (menu.Phase == StartupPhase.Error)
        {
            font.DrawCentered(batch, "UNABLE TO PREPARE SOURCE", 128, 52, ErrorColor);
            foreach (var (line, idx) in Wrap(menu.ErrorMessage, 34).Take(4).Select((l, i) => (l, i)))
                font.DrawCentered(batch, line, 128, 66 + idx * 10, TextColor);
        }
        else
        {
            DrawBox(batch, font.Pixel, new Rectangle(18, 41, 220, 58), Bg, Border);
            if (menu.HoveredEdition is { } ed)
            {
                font.DrawCentered(batch, ed.ReleaseHint, 128, 46, TitleColor);
                font.DrawCentered(batch, ed.FormatHint, 128, 57, TextColor);
                font.DrawCentered(batch, ed.HashHint, 128, 68, MutedColor);
                string actionHint = ed.Availability switch
                {
                    EditionAvailability.Ready => "CACHED - READY TO PLAY",
                    EditionAvailability.FoundInFolder => "FOUND IN FOLDER - READY TO EXTRACT",
                    _ => "PUT IN GAME/ROMS FOLDER OR BROWSE"
                };
                font.DrawCentered(batch, actionHint, 128, 82, ed.IsAvailable ? TitleColor : ErrorColor);
            }
            else
            {
                font.DrawCentered(batch, "AUTO-SCANS GAME & ROMS\\ FOLDER", 128, 46, TitleColor);
                font.DrawCentered(batch, "ORIGINAL: 16 KB .ROM/.ZIP (15 LVL)", 128, 58, TextColor);
                font.DrawCentered(batch, "EXPANDED: 720 KB .DSK/.ZIP (60 LVL)", 128, 69, TextColor);
                font.DrawCentered(batch, "SAVE STATES ARE SEPARATE PER EDITION", 128, 82, MutedColor);
            }
        }

        var bounds = StartupItemBounds(menu);
        var items = menu.Items;
        for (int i = 0; i < items.Count; i++)
            DrawMenuRow(batch, font, bounds[i], items[i].Label, i == menu.SelectedIndex);
    }

    /// <summary>
    /// The main menu: the game's own title art on black, the edition under it, and the options with the title's
    /// pointing hand beside the chosen one.
    /// </summary>
    private static void DrawReady(SpriteBatch batch, PixelFont font, StartupMenuController menu, StartupArt art)
    {
        batch.Draw(font.Pixel, new Rectangle(0, 0, 256, 192), Color.Black);
        if (art.Logo != null)
        {
            // The logo at its own size, centered in the space above the edition line (cropped if ever taller).
            int height = Math.Min(LogoHeight, art.LogoSource.Height);
            int top = LogoTop + (LogoHeight - height) / 2;
            batch.Draw(art.Logo, new Rectangle(8, top, 240, height), new Rectangle(8, art.LogoSource.Y, 240, height), Color.White);
        }
        else
        {
            font.DrawCentered(batch, "KING'S VALLEY I", 128, 34, TitleColor);
            font.DrawCentered(batch, "INDEPENDENT REMAKE", 128, 46, MutedColor);
        }
        Outline(batch, font.Pixel, new Rectangle(3, 1, 250, 190), Border * 0.55f);

        // The edition between two short rules, then the options.
        string edition = string.IsNullOrWhiteSpace(menu.ReadyEdition) ? "READY TO PLAY" : menu.ReadyEdition.ToUpperInvariant();
        int editionWidth = PixelFont.MeasureWidth(edition);
        int ruleY = 92;
        batch.Draw(font.Pixel, new Rectangle(16, ruleY, 128 - editionWidth / 2 - 24, 1), Border * 0.5f);
        batch.Draw(font.Pixel, new Rectangle(128 + editionWidth / 2 + 8, ruleY, 128 - editionWidth / 2 - 24, 1), Border * 0.5f);
        font.DrawCentered(batch, edition, 128, ruleY - 3, TitleColor);

        var bounds = StartupItemBounds(menu);
        var items = menu.Items;
        bool flashOff = art.StartFrames >= 0 && (art.StartFrames / 4) % 2 == 1;
        for (int i = 0; i < items.Count; i++)
        {
            var rect = bounds[i];
            bool selected = i == menu.SelectedIndex;
            int textX = 128 - PixelFont.MeasureWidth(items[i].Label) / 2;
            if (selected)
            {
                batch.Draw(font.Pixel, rect, SelectedBg * 0.85f);
                batch.Draw(font.Pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), Border * 0.35f);
                batch.Draw(font.Pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), Border * 0.35f);
                // The pointer sways a pixel while it waits for a choice.
                int sway = art.StartFrames >= 0 ? 0 : (art.Frame / 16) % 2;
                DrawPointer(batch, font.Pixel, textX - 12 + sway, rect.Y + 1, TitleColor);
                if (flashOff) continue;
            }
            font.DrawString(batch, items[i].Label, textX, rect.Y + 2, selected ? TitleColor : TextColor);
        }

        font.DrawCentered(batch, "ENTER / A: SELECT    ESC IN GAME: MENU", 128, 180, MutedColor);
    }

    private static readonly string[] Pointer =
    [
        "#.....",
        "##....",
        "###...",
        "####..",
        "#####.",
        "####..",
        "###...",
        "##....",
        "#....."
    ];

    /// <summary>A solid right-pointing triangle, 6 x 9, with its top-left corner at (x, y) less one row.</summary>
    internal static void DrawPointer(SpriteBatch batch, Texture2D pixel, int x, int y, Color color)
    {
        for (int row = 0; row < Pointer.Length; row++)
        {
            int width = Pointer[row].IndexOf('.') is var dot and >= 0 ? dot : Pointer[row].Length;
            batch.Draw(pixel, new Rectangle(x, y - 1 + row, width, 1), color);
        }
    }

    private static void Outline(SpriteBatch batch, Texture2D pixel, Rectangle rect, Color color)
    {
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
        batch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
    }

    private static void DrawGuideLines(SpriteBatch batch, PixelFont font, int y)
    {
        string[] lines =
        [
            "ORIG: KING'S VALLEY 1985 RC-727",
            "  16384B .ROM/.ZIP SHA1 DDA0/BBBB",
            "EXP: KONAMI GAME COLL VOL.1 DISK2",
            "  737280B .DSK/.ZIP SHA1 906F91A8",
            "PUT FILES IN GAME OR ROMS\\ FOLDER",
            "",
            "ARROWS: MOVE/STAIRS  SPACE: JUMP",
            "ESC: PAUSE / SAVE STATES",
            "F1 IN GAME: FULL HELP"
        ];
        for (int i = 0; i < lines.Length; i++)
            font.DrawCentered(batch, lines[i], 128, y + i * 11, i is 0 or 2 ? TitleColor : TextColor);
    }

    internal static void DrawMenuRow(SpriteBatch batch, PixelFont font, Rectangle rect, string label, bool selected)
    {
        if (selected)
        {
            batch.Draw(font.Pixel, rect, SelectedBg);
            DrawPointer(batch, font.Pixel, rect.X + 4, rect.Y + 2, TitleColor);
        }
        font.DrawCentered(batch, label, rect.X + rect.Width / 2, rect.Y + 2, selected ? TitleColor : TextColor);
    }

    internal static void DrawBox(SpriteBatch batch, Texture2D pixel, Rectangle rect, Color fill, Color border)
    {
        batch.Draw(pixel, rect, fill);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), border);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), border);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), border);
        batch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), border);
    }

    internal static IEnumerable<string> Wrap(string text, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = "";
        foreach (string word in words)
        {
            if (line.Length == 0) line = word;
            else if (line.Length + 1 + word.Length <= maxChars) line += " " + word;
            else { yield return line; line = word; }
        }
        if (line.Length > 0) yield return line;
    }
}
