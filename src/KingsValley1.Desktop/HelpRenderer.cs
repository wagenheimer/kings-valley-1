using KingsValley1.Bootstrap;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static KingsValley1.Desktop.MenuRenderer;

namespace KingsValley1.Desktop;

/// <summary>Pictures for the help pages, all taken from the player's own ROM at session load. Any may be missing.</summary>
internal sealed record HelpArt(
    Texture2D? Vick,
    Texture2D? VickKnife,
    Texture2D? VickPickaxe,
    IReadOnlyList<Texture2D> Mummies,
    Texture2D? ExitDoor,
    IReadOnlyList<Texture2D> Gems,
    Texture2D? Knife,
    Texture2D? Pickaxe,
    Texture2D? RotatingDoor);

/// <summary>
/// The F1 help, in native pixels. Three game pages come first (goal and controls, items, dangers and doors), each
/// with the game's own sprites; the remake's pause menu, options, ROM handling and developer shortcuts follow on a
/// page of their own.
/// </summary>
internal static class HelpRenderer
{
    private static readonly Color Heading = new(245, 212, 92);
    private static readonly Color Body = new(226, 230, 240);
    private static readonly Color Dim = new(156, 166, 186);
    private static readonly Color KeyColor = new(130, 210, 255);
    private static readonly Color PadColor = new(150, 230, 140);
    private static readonly Color Danger = new(240, 120, 110);
    private static readonly Color AppTint = new(176, 188, 214);
    private static readonly Color IconBox = new(14, 17, 30);

    private const int TextX = 50;

    public static void Draw(SpriteBatch batch, PixelFont font, HelpBook book, HelpArt art, bool devShortcuts)
    {
        var px = font.Pixel;
        batch.Draw(px, new Rectangle(0, 0, 256, 192), Bg);
        DrawBox(batch, px, new Rectangle(2, 2, 252, 188), Panel, HelpBook.IsGamePage(book.Page) ? Border : AppTint * 0.7f);
        DrawTabs(batch, font, book);
        font.DrawString(batch, HelpBook.Title(book.Page), 10, 18, Heading);
        batch.Draw(px, new Rectangle(8, 27, 240, 1), Border * 0.4f);

        switch (book.Page)
        {
            case HelpPage.GoalAndControls: DrawGoalAndControls(batch, font, art); break;
            case HelpPage.Items: DrawItems(batch, font, art); break;
            case HelpPage.DangersAndDoors: DrawDangers(batch, font, art); break;
            default: DrawRemake(batch, font, devShortcuts); break;
        }

        batch.Draw(px, new Rectangle(8, 177, 240, 1), Border * 0.4f);
        font.DrawCentered(batch, "< > PAGE    F1 NEXT    ESC CLOSE", 128, 181, Dim);
    }

    private static void DrawTabs(SpriteBatch batch, PixelFont font, HelpBook book)
    {
        font.DrawString(batch, "HELP", 10, 7, Dim);
        int x = 88;
        font.DrawString(batch, "GAME", x, 7, Border); x += 30;
        foreach (var page in HelpBook.Pages)
        {
            if (page == HelpBook.FirstAppPage) { font.DrawString(batch, "| APP", x, 7, AppTint); x += 36; }
            int number = Array.IndexOf(HelpBook.Pages, page) + 1;
            bool current = page == book.Page;
            if (current) batch.Draw(font.Pixel, new Rectangle(x - 2, 5, 9, 11), SelectedBg);
            font.DrawString(batch, number.ToString(), x, 7, current ? Heading : Dim);
            x += 12;
        }
    }

    // ---------------------------------------------------------------- page 1

    private static void DrawGoalAndControls(SpriteBatch batch, PixelFont font, HelpArt art)
    {
        DrawIcon(batch, font, new Rectangle(10, 32, 36, 36), art.Vick, 2);
        string[] goal =
        [
            "YOU ARE VICK, EXPLORER.",
            "TAKE EVERY SOUL GEM IN THE",
            "PYRAMID. THE EXIT DOOR THEN",
            "APPEARS: JUMP AT ITS LEVER AND",
            "WALK IN TO REACH THE NEXT ONE."
        ];
        for (int i = 0; i < goal.Length; i++) font.DrawString(batch, goal[i], TextX, 33 + i * 9, i == 0 ? Heading : Body);

        int y = 80;
        font.DrawString(batch, "ACTION", 10, y, Dim);
        font.DrawString(batch, "KEYBOARD", 96, y, KeyColor);
        font.DrawString(batch, "JOYSTICK", 172, y, PadColor);
        batch.Draw(font.Pixel, new Rectangle(8, y + 9, 240, 1), Dim * 0.3f);
        (string Action, string Keys, string Pad)[] rows =
        [
            ("WALK", "LEFT RIGHT", "D-PAD/STICK"),
            ("STAIRS", "UP / DOWN", "UP / DOWN"),
            ("JUMP / TOOL", "SPACE", "A"),
            ("PAUSE & SAVE", "ESC", "START"),
            ("HELP", "F1", "-"),
            ("GIVE UP LIFE", "F2", "-")
        ];
        for (int i = 0; i < rows.Length; i++)
        {
            int ry = y + 12 + i * 10;
            if (i % 2 == 0) batch.Draw(font.Pixel, new Rectangle(8, ry - 2, 240, 10), Color.White * 0.03f);
            font.DrawString(batch, rows[i].Action, 10, ry, Body);
            font.DrawString(batch, rows[i].Keys, 96, ry, KeyColor);
            font.DrawString(batch, rows[i].Pad, 172, ry, PadColor);
        }
        batch.Draw(font.Pixel, new Rectangle(8, 152, 240, 1), Dim * 0.3f);
        font.DrawString(batch, "TIP: HOLD A DIAGONAL (RIGHT+UP) TO", 10, 157, Heading);
        font.DrawString(batch, "KEEP WALKING AND TAKE THE NEXT STAIR.", 10, 166, Body);
    }

    // ---------------------------------------------------------------- page 2

    private static void DrawItems(SpriteBatch batch, PixelFont font, HelpArt art)
    {
        // Gems: every colour the ROM has, side by side.
        var gemBox = new Rectangle(10, 31, 36, 36);
        DrawBox(batch, font.Pixel, gemBox, IconBox, Dim * 0.4f);
        for (int i = 0; i < Math.Min(4, art.Gems.Count); i++)
            batch.Draw(art.Gems[i], new Rectangle(gemBox.X + 2 + (i % 2) * 16, gemBox.Y + 2 + (i / 2) * 16, 16, 16), Color.White);
        Entry(batch, font, 31, "SOUL GEMS", Heading, "TAKE THEM ALL TO OPEN THE EXIT.", "EACH ONE ADDS TO YOUR SCORE.");

        DrawPair(batch, font, 70, art.Knife, art.VickKnife);
        Entry(batch, font, 70, "KNIFE", Heading, "WALK OVER IT TO TAKE IT. SPACE", "THROWS IT AT A MUMMY (+100 PTS).", "IT LANDS AND CAN BE TAKEN AGAIN.");

        DrawPair(batch, font, 109, art.Pickaxe, art.VickPickaxe);
        Entry(batch, font, 109, "PICKAXE", Heading, "SPACE DIGS THE BRICKS BELOW YOU", "OR IN FRONT. ONE HOLE, THEN IT", "IS USED UP.");

        batch.Draw(font.Pixel, new Rectangle(8, 148, 240, 1), Dim * 0.3f);
        font.DrawString(batch, "HOLDING A TOOL, SPACE USES IT", 10, 151, Body);
        font.DrawString(batch, "INSTEAD OF JUMPING.", 10, 160, Body);
        font.DrawString(batch, "EXTRA LIFE AT 10,000, THEN +20,000.", 10, 169, KeyColor);
    }

    private static void DrawPair(SpriteBatch batch, PixelFont font, int y, Texture2D? item, Texture2D? vick)
    {
        var box = new Rectangle(10, y, 36, 36);
        DrawBox(batch, font.Pixel, box, IconBox, Dim * 0.4f);
        if (item != null) batch.Draw(item, new Rectangle(box.X + 2, box.Y + 10, 16, 16), Color.White);
        if (vick != null) batch.Draw(vick, new Rectangle(box.X + 18, box.Y + 10, 16, 16), Color.White);
    }

    // ---------------------------------------------------------------- page 3

    private static void DrawDangers(SpriteBatch batch, PixelFont font, HelpArt art)
    {
        var mummyBox = new Rectangle(10, 31, 36, 36);
        DrawBox(batch, font.Pixel, mummyBox, IconBox, Danger * 0.5f);
        for (int i = 0; i < Math.Min(4, art.Mummies.Count); i++)
            batch.Draw(art.Mummies[i], new Rectangle(mummyBox.X + 2 + (i % 2) * 16, mummyBox.Y + 2 + (i / 2) * 16, 16, 16), Color.White);
        Entry(batch, font, 31, "MUMMIES", Danger, "A TOUCH COSTS A LIFE. EACH COLOR", "HAS ITS OWN SPEED AND CUNNING.", "A KNIFE STOPS ONE FOR A WHILE.");

        var doorBox = new Rectangle(10, 70, 36, 36);
        DrawBox(batch, font.Pixel, doorBox, IconBox, Dim * 0.4f);
        if (art.ExitDoor != null) batch.Draw(art.ExitDoor, new Rectangle(doorBox.X + 10, doorBox.Y + 2, 16, 32), Color.White);
        Entry(batch, font, 70, "EXIT DOOR", Heading, "APPEARS ONCE EVERY GEM IS TAKEN.", "JUMP AT THE LEVER ON ITS LEFT,", "WAIT FOR IT TO OPEN, WALK IN.");

        var turnBox = new Rectangle(10, 109, 36, 36);
        DrawBox(batch, font.Pixel, turnBox, IconBox, Dim * 0.4f);
        if (art.RotatingDoor != null) batch.Draw(art.RotatingDoor, new Rectangle(turnBox.X + 2, turnBox.Y + 6, 32, 24), Color.White);
        Entry(batch, font, 109, "ROTATING DOORS", Heading, "PUSH INTO ONE TO TURN IT.", "THEY TURN ONE WAY ONLY.");

        batch.Draw(font.Pixel, new Rectangle(8, 148, 240, 1), Dim * 0.3f);
        font.DrawString(batch, "TRAP WALLS", 10, 152, Danger);
        font.DrawString(batch, "SOME PYRAMIDS DROP A WALL", 76, 152, Body);
        font.DrawString(batch, "WHEN YOU PASS. DON'T WAIT UNDER IT.", 10, 162, Body);
    }

    // ---------------------------------------------------------------- page 4

    private static void DrawRemake(SpriteBatch batch, PixelFont font, bool devShortcuts)
    {
        int y = 33;
        void Head(string text, Color color) { font.DrawString(batch, text, 10, y, color); y += 10; }
        void Line(string text, Color? color = null) { font.DrawString(batch, text, 16, y, color ?? Body); y += 9; }

        Head("PAUSE MENU  (ESC / START)", Heading);
        Line("SAVE STATE: 3 SLOTS PER EDITION.");
        Line("RESTART PYRAMID, NEW GAME, OPTIONS.", Dim);
        y += 3;
        Head("ROM & EXTRACTION", AppTint);
        Line("ORIGINAL 16 KB ROM: 15 PYRAMIDS.");
        Line("EXPANDED 720 KB DISK: 60 PYRAMIDS.");
        Line("PUT FILES IN THE GAME OR ROMS FOLDER;", Dim);
        Line("ESC > CHANGE ROM / DISK PICKS AGAIN.", Dim);
        y += 3;
        Head(devShortcuts ? "DEV SHORTCUTS: ON" : "DEV SHORTCUTS: OFF (OPTIONS)", devShortcuts ? Danger : AppTint);
        foreach (var (key, effect) in UserPreferences.DevShortcutKeys)
        {
            font.DrawString(batch, key, 16, y, devShortcuts ? KeyColor : Dim);
            font.DrawString(batch, effect, 100, y, devShortcuts ? Body : Dim * 0.8f);
            y += 9;
        }
    }

    // ---------------------------------------------------------------- shared

    private static void Entry(SpriteBatch batch, PixelFont font, int y, string title, Color titleColor, params string[] lines)
    {
        font.DrawString(batch, title, TextX, y + 1, titleColor);
        for (int i = 0; i < lines.Length; i++) font.DrawString(batch, lines[i], TextX, y + 10 + i * 9, i < 2 ? Body : Dim);
    }

    private static void DrawIcon(SpriteBatch batch, PixelFont font, Rectangle box, Texture2D? texture, int scale)
    {
        DrawBox(batch, font.Pixel, box, IconBox, Dim * 0.4f);
        if (texture == null) return;
        int w = texture.Width * scale, h = texture.Height * scale;
        batch.Draw(texture, new Rectangle(box.Center.X - w / 2, box.Center.Y - h / 2, w, h), Color.White);
    }
}
