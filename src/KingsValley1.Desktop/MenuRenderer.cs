using KingsValley1.Bootstrap;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

internal static class MenuRenderer
{
    private static readonly Color Bg = new(10, 12, 22);
    private static readonly Color Panel = new(20, 24, 42);
    private static readonly Color Border = new(218, 178, 72);
    private static readonly Color TitleColor = new(245, 212, 92);
    private static readonly Color TextColor = new(226, 230, 240);
    private static readonly Color MutedColor = new(156, 166, 186);
    private static readonly Color SelectedBg = new(56, 48, 22);
    private static readonly Color ErrorColor = new(235, 96, 96);

    /// <summary>The startup panel's inner bottom edge and where the ready screen's menu starts.</summary>
    private const int PanelBottom = 181, ReadyItemsTop = 76;

    public static Rectangle[] StartupItemBounds(StartupMenuController menu)
    {
        var items = menu.Items;
        var bounds = new Rectangle[items.Count];
        int step = menu.Phase == StartupPhase.NeedsRom && menu.Editions.Length == 2 ? 13 : 14;
        int startY = menu.Phase switch
        {
            StartupPhase.Guide => 168,
            StartupPhase.Ready => ReadyItemsTop,
            StartupPhase.NeedsRom when menu.Editions.Length == 2 => 104,
            _ => 114
        };
        // Never let the last row leave the panel, whatever the number of items.
        startY = Math.Min(startY, PanelBottom - 2 - (items.Count - 1) * step - 12);
        for (int i = 0; i < items.Count; i++)
            bounds[i] = new Rectangle(24, startY + i * step, 208, 12);
        return bounds;
    }

    public static Rectangle[] SystemItemBounds(SystemMenuController menu, UserPreferences prefs, SaveStateSummary[]? slots = null, bool canSave = true, string? switchEditionLabel = null)
    {
        var items = menu.Items(prefs, slots, canSave, switchEditionLabel);
        var bounds = new Rectangle[items.Count];
        // The main list tightens to 10 px rows once it holds more than 12 items, so it stays inside the panel.
        int step = menu.Phase == SystemMenuPhase.Main ? (items.Count > 12 ? 10 : 11) : 12;
        int startY = menu.Phase switch
        {
            SystemMenuPhase.Main => 42,
            SystemMenuPhase.SaveSlots or SystemMenuPhase.LoadSlots => 48,
            SystemMenuPhase.Guide => 162,
            _ => 98
        };
        for (int i = 0; i < items.Count; i++)
            bounds[i] = new Rectangle(30, startY + i * step, 196, 10);
        return bounds;
    }

    public static void DrawStartup(SpriteBatch batch, PixelFont font, StartupMenuController menu)
    {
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
        else if (menu.Phase == StartupPhase.Ready)
        {
            font.DrawCentered(batch, "READY TO PLAY", 128, 48, TitleColor);
            if (!string.IsNullOrWhiteSpace(menu.ReadyEdition))
                font.DrawCentered(batch, menu.ReadyEdition, 128, 59, TextColor);
            // A thin rule between the status and the menu, and the reminder under the menu.
            batch.Draw(font.Pixel, new Rectangle(40, ReadyItemsTop - 7, 176, 1), Border * 0.5f);
            var last = StartupItemBounds(menu)[^1];
            font.DrawCentered(batch, "ESC DURING PLAY OPENS THE MENU", 128, Math.Max(last.Bottom + 6, PanelBottom - 12), MutedColor);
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

    public static void DrawSystemOverlay(SpriteBatch batch, PixelFont font, SystemMenuController menu, UserPreferences prefs, string editionName, SaveStateSummary[]? slots = null, bool canSave = true, Texture2D?[]? thumbnails = null, string? switchEditionLabel = null)
    {
        batch.Draw(font.Pixel, new Rectangle(0, 0, 256, 192), new Color(0, 0, 0, 176));
        DrawBox(batch, font.Pixel, new Rectangle(20, 14, 216, 166), Panel, Border);
        font.DrawCentered(batch, menu.Phase switch
        {
            SystemMenuPhase.SaveSlots => "SAVE STATE - SELECT SLOT",
            SystemMenuPhase.LoadSlots => "LOAD STATE - SELECT SLOT",
            _ => "SYSTEM MENU"
        }, 128, 22, TitleColor);
        font.DrawCentered(batch, editionName, 128, 33, MutedColor);

        if (menu.Phase == SystemMenuPhase.Guide)
        {
            DrawGuideLines(batch, font, 46);
        }
        else if (menu.IsConfirming)
        {
            font.DrawCentered(batch, menu.ConfirmPrompt, 128, 74, TextColor);
        }

        var bounds = SystemItemBounds(menu, prefs, slots, canSave, switchEditionLabel);
        var items = menu.Items(prefs, slots, canSave, switchEditionLabel);
        for (int i = 0; i < items.Count; i++)
            DrawMenuRow(batch, font, bounds[i], items[i].Label, i == menu.SelectedIndex);

        if (menu.Phase is SystemMenuPhase.SaveSlots or SystemMenuPhase.LoadSlots)
        {
            int slotIndex = menu.SelectedIndex < SaveStateStore.SlotCount ? menu.SelectedIndex : -1;
            var previewRect = new Rectangle(80, 102, 96, 72);
            DrawBox(batch, font.Pixel, previewRect, Bg, Border);
            if (slotIndex >= 0 && thumbnails != null && slotIndex < thumbnails.Length && thumbnails[slotIndex] is { } tex)
                batch.Draw(tex, new Rectangle(previewRect.X + 1, previewRect.Y + 1, previewRect.Width - 2, previewRect.Height - 2), Color.White);
            else if (slotIndex >= 0)
                font.DrawCentered(batch, "EMPTY SLOT", 128, 134, MutedColor);
        }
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
            "R: RESTART  ESC: MENU / SAVE",
            "PGUP/PGDN: SWITCH PYRAMID (LAB)"
        ];
        for (int i = 0; i < lines.Length; i++)
            font.DrawCentered(batch, lines[i], 128, y + i * 11, i is 0 or 2 ? TitleColor : TextColor);
    }

    private static void DrawMenuRow(SpriteBatch batch, PixelFont font, Rectangle rect, string label, bool selected)
    {
        if (selected)
        {
            batch.Draw(font.Pixel, rect, SelectedBg);
            font.DrawString(batch, ">", rect.X + 4, rect.Y + 2, TitleColor);
        }
        font.DrawCentered(batch, label, rect.X + rect.Width / 2, rect.Y + 2, selected ? TitleColor : TextColor);
    }

    private static void DrawBox(SpriteBatch batch, Texture2D pixel, Rectangle rect, Color fill, Color border)
    {
        batch.Draw(pixel, rect, fill);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), border);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), border);
        batch.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), border);
        batch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), border);
    }

    private static IEnumerable<string> Wrap(string text, int maxChars)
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
