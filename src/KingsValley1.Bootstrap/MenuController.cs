namespace KingsValley1.Bootstrap;

public enum StartupPhase { NeedsRom, Extracting, Error, Ready, Guide }

public enum MenuAction
{
    None,
    SelectRom,
    ActivateEdition1,
    ActivateEdition2,
    RetryExtraction,
    Play,
    Resume,
    RestartGame,
    SaveStateSlot,
    LoadSaveStateSlot,
    DeleteSaveStateSlot,
    SwitchEdition,
    OpenRomSetup,
    Quit,
    ToggleMusic,
    ToggleSoundEffects,
    CycleAudioProfile,
    ToggleFullscreen,
    OpenReport,
    OpenLevelEditor,
    PlayCustomLevels,
    SaveSlotStrip,
    RestartPyramid,
    OpenOptions,
    OpenHelp,
    ToggleDevShortcuts
}

/// <summary>Where a pause-menu row belongs: the save-state strip, the game itself, or the ROM and the application.</summary>
public enum MenuSection { SaveState, Game, App }

public sealed record MenuItem(string Label, MenuAction Action, MenuSection Section = MenuSection.Game);

public sealed class StartupMenuController
{
    public StartupPhase Phase { get; private set; }
    public int SelectedIndex { get; private set; }
    public string StatusMessage { get; private set; } = "";
    public string ErrorMessage { get; private set; } = "";
    public string ReadyEdition { get; private set; } = "";
    public EditionEntry[] Editions { get; private set; } = [];
    /// <summary>The edition being played, so the ready menu offers the other one instead of a file dialog.</summary>
    public EditionKind? ActiveEdition { get; set; }
    /// <summary>True when the last extraction attempt wrote an offline report the menu can offer.</summary>
    public bool ReportAvailable { get; set; }
    private StartupPhase _beforeGuide = StartupPhase.NeedsRom;

    public StartupMenuController(bool hasReadyContent = false, string readyEdition = "", EditionEntry[]? editions = null)
    {
        if (editions != null) Editions = editions;
        if (hasReadyContent)
        {
            Phase = StartupPhase.Ready;
            ReadyEdition = readyEdition;
        }
        else
        {
            Phase = StartupPhase.NeedsRom;
        }
    }

    public void SetEditions(EditionEntry[] editions) => Editions = editions;

    public EditionEntry? HoveredEdition => Phase == StartupPhase.NeedsRom && SelectedIndex >= 0 && SelectedIndex < Editions.Length
        ? Editions[SelectedIndex]
        : null;

    public IReadOnlyList<MenuItem> Items => Phase switch
    {
        StartupPhase.NeedsRom => BuildNeedsRomItems(),
        StartupPhase.Extracting => [],
        StartupPhase.Error => WithReport(
        [
            new("RETRY", MenuAction.RetryExtraction),
            new("SELECT ROM / DISK", MenuAction.SelectRom),
            new("QUIT", MenuAction.Quit)
        ]),
        StartupPhase.Ready => WithReport(
        [
            new("PLAY", MenuAction.Play),
            new("LEVEL EDITOR", MenuAction.OpenLevelEditor),
            new("CUSTOM LEVELS", MenuAction.PlayCustomLevels),
            .. OtherEditionItems(),
            new("ADD ROM / DISK...", MenuAction.SelectRom),
            new("QUIT", MenuAction.Quit)
        ]),
        StartupPhase.Guide => [new("BACK", MenuAction.None)],
        _ => []
    };

    /// <summary>
    /// The editions already extracted (or waiting in the game folder) other than the one being played: switching
    /// needs no file dialog, and a new file is only asked for by ADD ROM / DISK.
    /// </summary>
    private IEnumerable<MenuItem> OtherEditionItems()
    {
        for (int i = 0; i < Math.Min(2, Editions.Length); i++)
        {
            var edition = Editions[i];
            if (edition.Kind == ActiveEdition || !edition.IsAvailable) continue;
            string verb = edition.Availability == EditionAvailability.Ready ? "SWITCH TO" : "EXTRACT";
            yield return new($"{verb} {edition.ShortTitle}", i == 0 ? MenuAction.ActivateEdition1 : MenuAction.ActivateEdition2);
        }
    }

    private MenuItem[] WithReport(MenuItem[] items) =>
        ReportAvailable ? [.. items[..^1], new("EXTRACTION REPORT", MenuAction.OpenReport), items[^1]] : items;

    private MenuItem[] BuildNeedsRomItems()
    {
        if (Editions.Length == 2)
        {
            return
            [
                new($"1. {Editions[0].ShortTitle} [{Editions[0].StatusTag}]", MenuAction.ActivateEdition1),
                new($"2. {Editions[1].ShortTitle} [{Editions[1].StatusTag}]", MenuAction.ActivateEdition2),
                new("BROWSE FILE...", MenuAction.SelectRom),
                new("ROM GUIDE", MenuAction.None),
                new("QUIT", MenuAction.Quit)
            ];
        }
        return
        [
            new("SELECT ROM / DISK", MenuAction.SelectRom),
            new("ROM GUIDE", MenuAction.None),
            new("QUIT", MenuAction.Quit)
        ];
    }

    public void BeginExtraction(string status = "Preparing content...")
    {
        if (Phase == StartupPhase.Extracting) return;
        Phase = StartupPhase.Extracting;
        StatusMessage = status;
        ErrorMessage = "";
        SelectedIndex = 0;
    }

    public void UpdateProgress(string status)
    {
        if (Phase == StartupPhase.Extracting) StatusMessage = status;
    }

    public void CompleteExtraction(string editionName)
    {
        Phase = StartupPhase.Ready;
        ReadyEdition = editionName;
        StatusMessage = "";
        ErrorMessage = "";
        SelectedIndex = 0;
    }

    public void FailExtraction(string error)
    {
        Phase = StartupPhase.Error;
        ErrorMessage = error;
        StatusMessage = "";
        SelectedIndex = 0;
    }

    public void ResetToNeedsRom()
    {
        Phase = StartupPhase.NeedsRom;
        StatusMessage = "";
        ErrorMessage = "";
        SelectedIndex = 0;
    }

    public void Move(int delta)
    {
        var items = Items;
        if (items.Count == 0) return;
        SelectedIndex = (SelectedIndex + delta % items.Count + items.Count) % items.Count;
    }

    public void Hover(int index, bool pointerMoved)
    {
        if (!pointerMoved) return;
        var items = Items;
        if (index >= 0 && index < items.Count) SelectedIndex = index;
    }

    public MenuAction Activate()
    {
        if (Phase == StartupPhase.Extracting) return MenuAction.None;
        if (Phase == StartupPhase.Guide)
        {
            Phase = _beforeGuide;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        var items = Items;
        if (SelectedIndex < 0 || SelectedIndex >= items.Count) return MenuAction.None;
        var item = items[SelectedIndex];
        if (item.Label == "ROM GUIDE")
        {
            _beforeGuide = Phase;
            Phase = StartupPhase.Guide;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        return item.Action;
    }

    public MenuAction Back()
    {
        if (Phase == StartupPhase.Guide)
        {
            Phase = _beforeGuide;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        // ESC never closes the game: only QUIT (or closing the window) does.
        return MenuAction.None;
    }
}
