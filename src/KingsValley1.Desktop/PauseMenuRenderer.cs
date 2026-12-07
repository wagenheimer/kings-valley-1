using KingsValley1.Bootstrap;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static KingsValley1.Desktop.MenuRenderer;

namespace KingsValley1.Desktop;

/// <summary>What the pause menu shows about the run besides its rows.</summary>
internal sealed record PauseInfo(string EditionName, int Pyramid, int Score, string? Toast);

/// <summary>
/// The ESC pause menu in native 256x192 pixels: the save-state cards on top, then the GAME column and the ROM / APP
/// column. The card pictures are not drawn here: the game draws them afterwards at screen resolution
/// (<see cref="ThumbnailRect"/>), so a 4x window shows them pixel for pixel instead of shrunk to 64x48.
/// </summary>
internal static class PauseMenuRenderer
{
    private static readonly Color AppColor = new(176, 188, 214);
    private static readonly Color AppHeader = new(120, 134, 162);
    private static readonly Color CardEmpty = new(14, 17, 30);

    private static readonly Rectangle PanelRect = new(8, 6, 240, 180);
    private const int CardTop = 33, CardWidth = 66, CardHeight = 50, CardStep = 79, CardLeft = 16;
    private const int CaptionY = 86, HintY = 105, DividerY = 114, ColumnHeaderY = 119, RowTop = 129, RowStep = 11;
    private const int GameColumnX = 14, AppColumnX = 130, ColumnWidth = 112;

    public static Rectangle CardRect(int slot) => new(CardLeft + (slot - 1) * CardStep, CardTop, CardWidth, CardHeight);

    /// <summary>Where a slot's picture goes, in native pixels: 64x48, a quarter of the screen.</summary>
    public static Rectangle ThumbnailRect(int slot)
    {
        var card = CardRect(slot);
        return new Rectangle(card.X + 1, card.Y + 1, card.Width - 2, card.Height - 2);
    }

    /// <summary>The cards show on every page but Options; modal boxes sit below them, so nothing covers a picture.</summary>
    public static bool ShowsThumbnails(SystemMenuController menu) => menu.IsOpen && menu.Phase != SystemMenuPhase.Options;

    public static Rectangle[] ItemBounds(SystemMenuController menu, SystemMenuContext context)
    {
        var items = menu.Items(context);
        var bounds = new Rectangle[items.Count];
        switch (menu.Phase)
        {
            case SystemMenuPhase.Main:
                int game = 0, app = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    bounds[i] = items[i].Section switch
                    {
                        MenuSection.SaveState => new Rectangle(CardLeft, CardTop, CardStep * 2 + CardWidth, CardHeight + 20),
                        MenuSection.Game => new Rectangle(GameColumnX, RowTop + game++ * RowStep, ColumnWidth, 10),
                        _ => new Rectangle(AppColumnX, RowTop + app++ * RowStep, ColumnWidth, 10)
                    };
                }
                break;
            case SystemMenuPhase.Options:
                for (int i = 0; i < items.Count; i++) bounds[i] = new Rectangle(28, 34 + i * 13, 200, 11);
                break;
            case SystemMenuPhase.SlotActions:
                var box = SlotActionBox(items.Count);
                for (int i = 0; i < items.Count; i++) bounds[i] = new Rectangle(box.X + 6, box.Y + 16 + i * 11, box.Width - 12, 10);
                break;
            default:
                for (int i = 0; i < items.Count; i++) bounds[i] = new Rectangle(78, ConfirmBox.Y + 16 + i * 12, 100, 10);
                break;
        }
        return bounds;
    }

    private static Rectangle SlotActionBox(int rows) => new(68, 86, 120, 20 + rows * 11);
    private static readonly Rectangle ConfirmBox = new(40, 86, 176, 50);

    public static void Draw(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context, PauseInfo info)
    {
        batch.Draw(font.Pixel, new Rectangle(0, 0, 256, 192), new Color(0, 0, 0, 190));
        DrawBox(batch, font.Pixel, PanelRect, Panel, Border);
        if (menu.Phase == SystemMenuPhase.Options) { DrawOptions(batch, font, menu, context); return; }

        font.DrawString(batch, "PAUSED", 16, 12, TitleColor);
        string run = $"PYRAMID {info.Pyramid + 1:00}  {info.Score:000000}";
        font.DrawString(batch, run, 240 - PixelFont.MeasureWidth(run), 12, TextColor);
        batch.Draw(font.Pixel, new Rectangle(14, 21, 228, 1), Border * 0.35f);

        DrawSaveStrip(batch, font, menu, context, info);
        DrawColumns(batch, font, menu, context);

        if (menu.Phase == SystemMenuPhase.SlotActions) DrawSlotActions(batch, font, menu, context);
        else if (menu.IsConfirming) DrawConfirm(batch, font, menu, context);
    }

    private static void DrawSaveStrip(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context, PauseInfo info)
    {
        bool stripFocused = (menu.Phase == SystemMenuPhase.Main && menu.SelectedIndex == 0)
            || menu.Phase is SystemMenuPhase.SlotActions or SystemMenuPhase.ConfirmDeleteSlot;
        font.DrawString(batch, "SAVE STATE", 16, 24, stripFocused ? TitleColor : Border);
        string edition = info.EditionName.Split('/')[0].Trim().ToUpperInvariant();
        font.DrawString(batch, edition, 240 - PixelFont.MeasureWidth(edition), 24, MutedColor);

        for (int slot = 1; slot <= SaveStateStore.SlotCount; slot++)
        {
            var card = CardRect(slot);
            bool current = slot == menu.SelectedSaveSlot;
            bool lit = current && stripFocused;
            var summary = context.Slots != null && slot <= context.Slots.Length ? context.Slots[slot - 1] : null;
            bool exists = summary?.Exists == true;
            if (lit) batch.Draw(font.Pixel, new Rectangle(card.X - 2, card.Y - 2, card.Width + 4, card.Height + 4), TitleColor);
            DrawBox(batch, font.Pixel, card, CardEmpty, current ? Border : MutedColor * 0.6f);
            if (!exists) font.DrawCentered(batch, "EMPTY", card.Center.X, card.Center.Y - 3, MutedColor * 0.8f);

            var captionColor = lit ? TitleColor : exists ? TextColor : MutedColor;
            font.DrawCentered(batch, exists ? $"{slot}  PYR {summary!.Pyramid + 1:00}" : $"SLOT {slot}", card.Center.X, CaptionY, captionColor);
            string detail = exists ? $"{summary!.Score:000000}" : "-";
            font.DrawCentered(batch, detail, card.Center.X, CaptionY + 9, exists ? MutedColor : MutedColor * 0.6f);
        }

        string hint = info.Toast
            ?? (stripFocused
                ? (context.CanSave ? "< > SLOT   ENTER: SAVE / LOAD" : "< > SLOT   ENTER: LOAD   (SAVE IN PLAY)")
                : "UP: SAVE STATE SLOTS");
        font.DrawCentered(batch, hint, 128, HintY, info.Toast != null ? TitleColor : MutedColor);
        batch.Draw(font.Pixel, new Rectangle(14, DividerY, 228, 1), Border * 0.5f);
    }

    private static void DrawColumns(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context)
    {
        font.DrawString(batch, "GAME", GameColumnX + 2, ColumnHeaderY, Border);
        font.DrawString(batch, "ROM / APP", AppColumnX + 2, ColumnHeaderY, AppHeader);
        batch.Draw(font.Pixel, new Rectangle(AppColumnX - 4, ColumnHeaderY - 1, 1, 186 - ColumnHeaderY - 4), MutedColor * 0.3f);

        var items = SystemMenuController.MainItems(context);
        var bounds = ItemBounds(menu.Phase == SystemMenuPhase.Main ? menu : MainView(), context);
        bool interactive = menu.Phase == SystemMenuPhase.Main;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].Section == MenuSection.SaveState) continue;
            bool selected = interactive && i == menu.SelectedIndex;
            var rect = bounds[i];
            var color = items[i].Section == MenuSection.App ? AppColor : TextColor;
            if (selected)
            {
                batch.Draw(font.Pixel, rect, SelectedBg);
                MenuRenderer.DrawPointer(batch, font.Pixel, rect.X + 2, rect.Y + 2, TitleColor);
                color = TitleColor;
            }
            else if (!interactive) color *= 0.45f;
            font.DrawString(batch, items[i].Label, rect.X + 10, rect.Y + 2, color);
        }
    }

    /// <summary>A closed controller in its main phase, for laying out the columns under a modal box.</summary>
    private static SystemMenuController MainView()
    {
        var view = new SystemMenuController();
        view.Open();
        return view;
    }

    private static void DrawSlotActions(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context)
    {
        var items = menu.Items(context);
        var box = SlotActionBox(items.Count);
        DrawBox(batch, font.Pixel, box, Bg, TitleColor);
        font.DrawCentered(batch, $"SLOT {menu.SelectedSaveSlot}", box.Center.X, box.Y + 5, TitleColor);
        var bounds = ItemBounds(menu, context);
        for (int i = 0; i < items.Count; i++) DrawMenuRow(batch, font, bounds[i], items[i].Label, i == menu.SelectedIndex);
    }

    private static void DrawConfirm(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context)
    {
        DrawBox(batch, font.Pixel, ConfirmBox, Bg, TitleColor);
        font.DrawCentered(batch, menu.ConfirmPrompt, 128, ConfirmBox.Y + 6, TextColor);
        var items = menu.Items(context);
        var bounds = ItemBounds(menu, context);
        for (int i = 0; i < items.Count; i++) DrawMenuRow(batch, font, bounds[i], items[i].Label, i == menu.SelectedIndex);
    }

    private static void DrawOptions(SpriteBatch batch, PixelFont font, SystemMenuController menu, SystemMenuContext context)
    {
        font.DrawCentered(batch, "OPTIONS", 128, 14, TitleColor);
        font.DrawCentered(batch, "VIDEO, SOUND & CONTROLS", 128, 23, MutedColor);
        var items = menu.Items(context);
        var bounds = ItemBounds(menu, context);
        for (int i = 0; i < items.Count; i++) DrawMenuRow(batch, font, bounds[i], items[i].Label, i == menu.SelectedIndex);

        var selected = menu.SelectedIndex >= 0 && menu.SelectedIndex < items.Count ? items[menu.SelectedIndex].Action : MenuAction.None;
        int y = 130;
        batch.Draw(font.Pixel, new Rectangle(20, y - 4, 216, 1), Border * 0.35f);
        string[] lines = selected switch
        {
            MenuAction.ToggleMusic => ["STAGE MUSIC FROM YOUR ROM."],
            MenuAction.ToggleSoundEffects => ["JUMPS, GEMS, DOORS AND THE REST."],
            MenuAction.CycleAudioProfile => ["HOW YOUR ROM'S SOUND IS MIXED:", "ORIGINAL, STEREO OR REMASTER."],
            MenuAction.ToggleFullscreen => ["WINDOWED OR FULLSCREEN."],
            MenuAction.ToggleDevShortcuts => DevShortcutLines(context.Preferences.DevShortcuts),
            MenuAction.OpenHelp => ["KEYBOARD AND JOYSTICK, ITEMS, ENEMIES.", "F1 OPENS IT DURING PLAY TOO."],
            _ => ["< >: CHANGE   ESC: BACK"]
        };
        foreach (string line in lines) { font.DrawCentered(batch, line, 128, y, line.StartsWith(' ') ? TextColor : MutedColor); y += 9; }
    }

    private static string[] DevShortcutLines(bool on)
    {
        var lines = new List<string> { on ? "ON: THESE KEYS WORK DURING PLAY" : "OFF: THESE KEYS DO NOTHING IN PLAY" };
        lines.AddRange(UserPreferences.DevShortcutKeys.Take(3).Select(k => $" {k.Key}: {k.Effect}"));
        return [.. lines];
    }
}
