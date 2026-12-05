namespace KingsValley1.Bootstrap;

public enum StartupPhase { NeedsRom, Extracting, Error, Ready, Guide }

public enum SystemMenuPhase { Closed, Main, SaveSlots, LoadSlots, ConfirmRestart, ConfirmSwitchEdition, ConfirmRomSetup, ConfirmQuit, ConfirmLevelEditor, Guide }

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
    PlayCustomLevels
}

public sealed record MenuItem(string Label, MenuAction Action);

public sealed class StartupMenuController
{
    public StartupPhase Phase { get; private set; }
    public int SelectedIndex { get; private set; }
    public string StatusMessage { get; private set; } = "";
    public string ErrorMessage { get; private set; } = "";
    public string ReadyEdition { get; private set; } = "";
    public EditionEntry[] Editions { get; private set; } = [];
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
            new("SELECT ANOTHER ROM / DISK", MenuAction.SelectRom),
            new("ROM GUIDE", MenuAction.None),
            new("QUIT", MenuAction.Quit)
        ]),
        StartupPhase.Guide => [new("BACK", MenuAction.None)],
        _ => []
    };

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
        if (Phase is StartupPhase.NeedsRom or StartupPhase.Ready or StartupPhase.Error)
            return MenuAction.Quit;
        return MenuAction.None;
    }
}

public sealed class SystemMenuController
{
    public SystemMenuPhase Phase { get; private set; } = SystemMenuPhase.Closed;
    public int SelectedIndex { get; private set; }
    public int SelectedSaveSlot { get; private set; } = 1;
    public bool IsOpen => Phase != SystemMenuPhase.Closed;
    public bool IsConfirming => Phase is SystemMenuPhase.ConfirmRestart or SystemMenuPhase.ConfirmSwitchEdition
        or SystemMenuPhase.ConfirmRomSetup or SystemMenuPhase.ConfirmQuit or SystemMenuPhase.ConfirmLevelEditor;

    public IReadOnlyList<MenuItem> Items(UserPreferences prefs, SaveStateSummary[]? slots = null, bool canSave = true, string? switchEditionLabel = null) => Phase switch
    {
        SystemMenuPhase.Main => BuildMainItems(prefs, switchEditionLabel),
        SystemMenuPhase.SaveSlots or SystemMenuPhase.LoadSlots => BuildSaveStateItems(slots),
        SystemMenuPhase.ConfirmRestart or SystemMenuPhase.ConfirmSwitchEdition or SystemMenuPhase.ConfirmRomSetup or SystemMenuPhase.ConfirmQuit or SystemMenuPhase.ConfirmLevelEditor =>
        [
            new("CONFIRM", Phase switch
            {
                SystemMenuPhase.ConfirmRestart => MenuAction.RestartGame,
                SystemMenuPhase.ConfirmSwitchEdition => MenuAction.SwitchEdition,
                SystemMenuPhase.ConfirmRomSetup => MenuAction.OpenRomSetup,
                SystemMenuPhase.ConfirmLevelEditor => MenuAction.OpenLevelEditor,
                _ => MenuAction.Quit
            }),
            new("CANCEL", MenuAction.None)
        ],
        SystemMenuPhase.Guide => [new("BACK", MenuAction.None)],
        _ => []
    };

    private static MenuItem[] BuildMainItems(UserPreferences prefs, string? switchEditionLabel)
    {
        var list = new List<MenuItem>(12)
        {
            new("RESUME", MenuAction.Resume),
            new("RESTART GAME", MenuAction.RestartGame),
            new("SAVE STATE", MenuAction.None),
            new("LOAD STATE", MenuAction.None),
            new($"MUSIC: {(prefs.MusicEnabled ? "ON" : "OFF")}", MenuAction.ToggleMusic),
            new($"SOUND EFFECTS: {(prefs.SoundEffectsEnabled ? "ON" : "OFF")}", MenuAction.ToggleSoundEffects),
            new($"AUDIO PROFILE: {prefs.NormalizedAudioProfile.ToUpperInvariant()}", MenuAction.CycleAudioProfile),
            new($"DISPLAY: {(prefs.Fullscreen ? "FULLSCREEN" : "WINDOWED")}", MenuAction.ToggleFullscreen),
        };
        if (!string.IsNullOrEmpty(switchEditionLabel))
            list.Add(new(switchEditionLabel, MenuAction.SwitchEdition));
        list.Add(new("LEVEL EDITOR", MenuAction.OpenLevelEditor));
        list.Add(new("ROM SETUP", MenuAction.OpenRomSetup));
        list.Add(new("ROM GUIDE & CONTROLS", MenuAction.None));
        list.Add(new("QUIT", MenuAction.Quit));
        return list.ToArray();
    }

    private static MenuItem[] BuildSaveStateItems(SaveStateSummary[]? slots)
    {
        var items = new MenuItem[SaveStateStore.SlotCount + 1];
        for (int i = 0; i < SaveStateStore.SlotCount; i++)
        {
            string label = slots != null && i < slots.Length ? slots[i].Label : $"SLOT {i + 1}: EMPTY";
            items[i] = new(label, MenuAction.None);
        }
        items[SaveStateStore.SlotCount] = new("BACK", MenuAction.None);
        return items;
    }

    public string ConfirmPrompt => Phase switch
    {
        SystemMenuPhase.ConfirmRestart => "RESTART CURRENT RUN?",
        SystemMenuPhase.ConfirmSwitchEdition => "SWITCH EDITION & LEAVE RUN?",
        SystemMenuPhase.ConfirmRomSetup => "LEAVE RUN FOR ROM SETUP?",
        SystemMenuPhase.ConfirmQuit => "QUIT KING'S VALLEY I?",
        SystemMenuPhase.ConfirmLevelEditor => "LEAVE RUN FOR LEVEL EDITOR?",
        _ => ""
    };

    public void Open()
    {
        Phase = SystemMenuPhase.Main;
        SelectedIndex = 0;
    }

    public void Close()
    {
        Phase = SystemMenuPhase.Closed;
        SelectedIndex = 0;
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Move(int delta, UserPreferences prefs, SaveStateSummary[]? slots = null, bool canSave = true, string? switchEditionLabel = null)
    {
        var items = Items(prefs, slots, canSave, switchEditionLabel);
        if (items.Count == 0) return;
        SelectedIndex = (SelectedIndex + delta % items.Count + items.Count) % items.Count;
    }

    public void Hover(int index, bool pointerMoved, UserPreferences prefs, SaveStateSummary[]? slots = null, bool canSave = true, string? switchEditionLabel = null)
    {
        if (!pointerMoved) return;
        var items = Items(prefs, slots, canSave, switchEditionLabel);
        if (index >= 0 && index < items.Count) SelectedIndex = index;
    }

    public MenuAction AdjustHorizontal(int delta, UserPreferences prefs, string? switchEditionLabel = null)
    {
        if (Phase != SystemMenuPhase.Main) return MenuAction.None;
        var items = Items(prefs, null, true, switchEditionLabel);
        if (SelectedIndex < 0 || SelectedIndex >= items.Count) return MenuAction.None;
        return items[SelectedIndex].Action switch
        {
            MenuAction.ToggleMusic => MenuAction.ToggleMusic,
            MenuAction.ToggleSoundEffects => MenuAction.ToggleSoundEffects,
            MenuAction.CycleAudioProfile => MenuAction.CycleAudioProfile,
            MenuAction.ToggleFullscreen => MenuAction.ToggleFullscreen,
            _ => MenuAction.None
        };
    }

    public MenuAction Activate(UserPreferences prefs, SaveStateSummary[]? slots = null, bool canSave = true, string? switchEditionLabel = null)
    {
        var items = Items(prefs, slots, canSave, switchEditionLabel);
        if (SelectedIndex < 0 || SelectedIndex >= items.Count) return MenuAction.None;
        var item = items[SelectedIndex];
        if (Phase == SystemMenuPhase.Main)
        {
            switch (item.Action)
            {
                case MenuAction.Resume:
                    Close();
                    return MenuAction.Resume;
                case MenuAction.RestartGame:
                    Phase = SystemMenuPhase.ConfirmRestart;
                    SelectedIndex = 1;
                    return MenuAction.None;
                case MenuAction.SwitchEdition:
                    Phase = SystemMenuPhase.ConfirmSwitchEdition;
                    SelectedIndex = 1;
                    return MenuAction.None;
                case MenuAction.OpenRomSetup:
                    Phase = SystemMenuPhase.ConfirmRomSetup;
                    SelectedIndex = 1;
                    return MenuAction.None;
                case MenuAction.OpenLevelEditor:
                    Phase = SystemMenuPhase.ConfirmLevelEditor;
                    SelectedIndex = 1;
                    return MenuAction.None;
                case MenuAction.Quit:
                    Phase = SystemMenuPhase.ConfirmQuit;
                    SelectedIndex = 1;
                    return MenuAction.None;
                case MenuAction.None when item.Label == "SAVE STATE" && canSave:
                    Phase = SystemMenuPhase.SaveSlots;
                    SelectedIndex = 0;
                    return MenuAction.None;
                case MenuAction.None when item.Label == "LOAD STATE":
                    Phase = SystemMenuPhase.LoadSlots;
                    SelectedIndex = 0;
                    return MenuAction.None;
                case MenuAction.None when item.Label == "ROM GUIDE & CONTROLS":
                    Phase = SystemMenuPhase.Guide;
                    SelectedIndex = 0;
                    return MenuAction.None;
                default:
                    return item.Action;
            }
        }
        if (Phase == SystemMenuPhase.SaveSlots)
        {
            if (SelectedIndex >= 0 && SelectedIndex < SaveStateStore.SlotCount)
            {
                SelectedSaveSlot = SelectedIndex + 1;
                return MenuAction.SaveStateSlot;
            }
            Phase = SystemMenuPhase.Main;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        if (Phase == SystemMenuPhase.LoadSlots)
        {
            if (SelectedIndex >= 0 && SelectedIndex < SaveStateStore.SlotCount)
            {
                bool exists = slots != null && SelectedIndex < slots.Length && slots[SelectedIndex].Exists;
                if (!exists) return MenuAction.None;
                SelectedSaveSlot = SelectedIndex + 1;
                Close();
                return MenuAction.LoadSaveStateSlot;
            }
            Phase = SystemMenuPhase.Main;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        if (IsConfirming)
        {
            if (item.Label == "CANCEL")
            {
                Phase = SystemMenuPhase.Main;
                SelectedIndex = 0;
                return MenuAction.None;
            }
            var action = item.Action;
            Close();
            return action;
        }
        if (Phase == SystemMenuPhase.Guide)
        {
            Phase = SystemMenuPhase.Main;
            SelectedIndex = 0;
            return MenuAction.None;
        }
        return MenuAction.None;
    }

    public void Back()
    {
        if (Phase == SystemMenuPhase.Main) Close();
        else if (Phase != SystemMenuPhase.Closed)
        {
            Phase = SystemMenuPhase.Main;
            SelectedIndex = 0;
        }
    }
}
