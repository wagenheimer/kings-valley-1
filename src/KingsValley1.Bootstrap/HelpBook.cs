namespace KingsValley1.Bootstrap;

public enum HelpPage { GoalAndControls, Items, DangersAndDoors, RemakeAndRom }

/// <summary>
/// The F1 help: the game first (goal and controls, items, dangers and doors), then the remake itself (pause menu,
/// options, ROM and extraction, developer shortcuts) on its own page at the end.
/// </summary>
public sealed class HelpBook
{
    public static readonly HelpPage[] Pages = Enum.GetValues<HelpPage>();

    /// <summary>The first page about the application rather than the game.</summary>
    public const HelpPage FirstAppPage = HelpPage.RemakeAndRom;

    public bool IsOpen { get; private set; }
    public HelpPage Page { get; private set; }
    public int PageNumber => Array.IndexOf(Pages, Page) + 1;

    public static string Title(HelpPage page) => page switch
    {
        HelpPage.GoalAndControls => "GOAL & CONTROLS",
        HelpPage.Items => "ITEMS",
        HelpPage.DangersAndDoors => "DANGERS & DOORS",
        _ => "REMAKE, ROM & SHORTCUTS"
    };

    public static bool IsGamePage(HelpPage page) => page < FirstAppPage;

    public void Open(HelpPage page = HelpPage.GoalAndControls)
    {
        IsOpen = true;
        Page = page;
    }

    public void Close() => IsOpen = false;

    /// <summary>F1 while open turns the page; after the last page it closes.</summary>
    public void Advance()
    {
        if (!IsOpen) { Open(); return; }
        if (PageNumber == Pages.Length) Close();
        else Turn(1);
    }

    public void Turn(int delta)
    {
        int index = Math.Clamp(PageNumber - 1 + delta, 0, Pages.Length - 1);
        Page = Pages[index];
    }

    public void Show(HelpPage page) => Page = page;
}
