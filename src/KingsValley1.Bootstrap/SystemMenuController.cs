namespace KingsValley1.Bootstrap;

public enum SystemMenuPhase
{
    Closed,
    Main,
    SlotActions,
    Options,
    ConfirmRestartPyramid,
    ConfirmRestart,
    ConfirmSwitchEdition,
    ConfirmRomSetup,
    ConfirmQuit,
    ConfirmLevelEditor,
    ConfirmCustomLevels,
    ConfirmDeleteSlot
}

/// <summary>What the pause menu needs to know about the game when it lists its rows.</summary>
public sealed record SystemMenuContext(
    UserPreferences Preferences,
    SaveStateSummary[]? Slots = null,
    bool CanSave = true,
    string? SwitchEditionLabel = null,
    bool CanRestartPyramid = true)
{
    public bool SlotExists(int slot) => Slots != null && slot >= 1 && slot <= Slots.Length && Slots[slot - 1].Exists;
}

/// <summary>
/// The ESC pause menu. The save-state strip comes first, then two columns: the game itself (continue, restart,
/// options, help) and the ROM and application (edition, ROM and extraction, editor, quit), kept apart so a game
/// action never sits next to one that leaves the run.
/// </summary>
public sealed class SystemMenuController
{
    /// <summary>The row selected when the menu opens: CONTINUE, right under the save-state strip.</summary>
    public const int ContinueIndex = 1;

    public SystemMenuPhase Phase { get; private set; } = SystemMenuPhase.Closed;
    public int SelectedIndex { get; private set; }
    public int SelectedSaveSlot { get; private set; } = 1;
    public bool IsOpen => Phase != SystemMenuPhase.Closed;
    public bool IsConfirming => Phase is SystemMenuPhase.ConfirmRestartPyramid or SystemMenuPhase.ConfirmRestart
        or SystemMenuPhase.ConfirmSwitchEdition or SystemMenuPhase.ConfirmRomSetup or SystemMenuPhase.ConfirmQuit
        or SystemMenuPhase.ConfirmLevelEditor or SystemMenuPhase.ConfirmCustomLevels or SystemMenuPhase.ConfirmDeleteSlot;

    public IReadOnlyList<MenuItem> Items(SystemMenuContext context) => Phase switch
    {
        SystemMenuPhase.Main => MainItems(context),
        SystemMenuPhase.SlotActions => SlotActionItems(context),
        SystemMenuPhase.Options => OptionItems(context.Preferences),
        _ when IsConfirming => [new("CONFIRM", ConfirmedAction), new("CANCEL", MenuAction.None)],
        _ => []
    };

    public static MenuItem[] MainItems(SystemMenuContext context)
    {
        var list = new List<MenuItem>(10)
        {
            new("SAVE STATE", MenuAction.SaveSlotStrip, MenuSection.SaveState),
            new("CONTINUE", MenuAction.Resume),
        };
        if (context.CanRestartPyramid) list.Add(new("RESTART PYRAMID", MenuAction.RestartPyramid));
        list.Add(new("NEW GAME", MenuAction.RestartGame));
        list.Add(new("OPTIONS", MenuAction.OpenOptions));
        list.Add(new("HELP (F1)", MenuAction.OpenHelp));
        if (!string.IsNullOrEmpty(context.SwitchEditionLabel))
            list.Add(new(context.SwitchEditionLabel, MenuAction.SwitchEdition, MenuSection.App));
        list.Add(new("CHANGE ROM / DISK", MenuAction.OpenRomSetup, MenuSection.App));
        list.Add(new("LEVEL EDITOR", MenuAction.OpenLevelEditor, MenuSection.App));
        list.Add(new("CUSTOM LEVELS", MenuAction.PlayCustomLevels, MenuSection.App));
        list.Add(new("QUIT", MenuAction.Quit, MenuSection.App));
        return [.. list];
    }

    private MenuItem[] SlotActionItems(SystemMenuContext context)
    {
        bool exists = context.SlotExists(SelectedSaveSlot);
        var list = new List<MenuItem>(4);
        if (context.CanSave) list.Add(new(exists ? "OVERWRITE" : "SAVE HERE", MenuAction.SaveStateSlot, MenuSection.SaveState));
        if (exists)
        {
            list.Add(new("LOAD", MenuAction.LoadSaveStateSlot, MenuSection.SaveState));
            list.Add(new("DELETE", MenuAction.DeleteSaveStateSlot, MenuSection.SaveState));
        }
        list.Add(new("CANCEL", MenuAction.None, MenuSection.SaveState));
        return [.. list];
    }

    public static MenuItem[] OptionItems(UserPreferences prefs) =>
    [
        new($"MUSIC: {(prefs.MusicEnabled ? "ON" : "OFF")}", MenuAction.ToggleMusic),
        new($"SOUND EFFECTS: {(prefs.SoundEffectsEnabled ? "ON" : "OFF")}", MenuAction.ToggleSoundEffects),
        new($"AUDIO PROFILE: {prefs.NormalizedAudioProfile.ToUpperInvariant()}", MenuAction.CycleAudioProfile),
        new($"DISPLAY: {(prefs.Fullscreen ? "FULLSCREEN" : "WINDOWED")}", MenuAction.ToggleFullscreen),
        new($"DEV SHORTCUTS: {(prefs.DevShortcuts ? "ON" : "OFF")}", MenuAction.ToggleDevShortcuts),
        new("CONTROLS & HELP", MenuAction.OpenHelp),
        new("BACK", MenuAction.None)
    ];

    private MenuAction ConfirmedAction => Phase switch
    {
        SystemMenuPhase.ConfirmRestartPyramid => MenuAction.RestartPyramid,
        SystemMenuPhase.ConfirmRestart => MenuAction.RestartGame,
        SystemMenuPhase.ConfirmSwitchEdition => MenuAction.SwitchEdition,
        SystemMenuPhase.ConfirmRomSetup => MenuAction.OpenRomSetup,
        SystemMenuPhase.ConfirmLevelEditor => MenuAction.OpenLevelEditor,
        SystemMenuPhase.ConfirmCustomLevels => MenuAction.PlayCustomLevels,
        SystemMenuPhase.ConfirmDeleteSlot => MenuAction.DeleteSaveStateSlot,
        _ => MenuAction.Quit
    };

    public string ConfirmPrompt => Phase switch
    {
        SystemMenuPhase.ConfirmRestartPyramid => "RESTART THIS PYRAMID?",
        SystemMenuPhase.ConfirmRestart => "START A NEW GAME?",
        SystemMenuPhase.ConfirmSwitchEdition => "SWITCH EDITION? RUN ENDS.",
        SystemMenuPhase.ConfirmRomSetup => "LEAVE RUN TO CHANGE ROM?",
        SystemMenuPhase.ConfirmQuit => "QUIT KING'S VALLEY I?",
        SystemMenuPhase.ConfirmLevelEditor => "LEAVE RUN FOR LEVEL EDITOR?",
        SystemMenuPhase.ConfirmCustomLevels => "LEAVE RUN FOR CUSTOM LEVELS?",
        SystemMenuPhase.ConfirmDeleteSlot => $"DELETE SLOT {SelectedSaveSlot}?",
        _ => ""
    };

    public void Open()
    {
        Phase = SystemMenuPhase.Main;
        SelectedIndex = ContinueIndex;
    }

    public void Close()
    {
        Phase = SystemMenuPhase.Closed;
        SelectedIndex = 0;
    }

    public void Move(int delta, SystemMenuContext context)
    {
        var items = Items(context);
        if (items.Count == 0) return;
        SelectedIndex = (SelectedIndex + delta % items.Count + items.Count) % items.Count;
    }

    public void Hover(int index, bool pointerMoved, SystemMenuContext context)
    {
        if (!pointerMoved) return;
        if (index >= 0 && index < Items(context).Count) SelectedIndex = index;
    }

    /// <summary>Points the save-state strip at a slot, for a click or hover on its card.</summary>
    public void SelectSlot(int slot)
    {
        if (Phase != SystemMenuPhase.Main || slot is < 1 or > SaveStateStore.SlotCount) return;
        SelectedSaveSlot = slot;
        SelectedIndex = 0;
    }

    /// <summary>
    /// Left/Right: on the strip it picks the slot, on a column row it jumps to the other column, and on an option
    /// it changes the value (the returned action applies it).
    /// </summary>
    public MenuAction AdjustHorizontal(int delta, SystemMenuContext context)
    {
        var items = Items(context);
        if (SelectedIndex < 0 || SelectedIndex >= items.Count) return MenuAction.None;
        var item = items[SelectedIndex];
        if (Phase == SystemMenuPhase.Options)
            return item.Action is MenuAction.ToggleMusic or MenuAction.ToggleSoundEffects or MenuAction.CycleAudioProfile
                or MenuAction.ToggleFullscreen or MenuAction.ToggleDevShortcuts ? item.Action : MenuAction.None;
        if (Phase != SystemMenuPhase.Main) return MenuAction.None;
        if (item.Section == MenuSection.SaveState)
        {
            SelectedSaveSlot = (SelectedSaveSlot - 1 + delta % SaveStateStore.SlotCount + SaveStateStore.SlotCount) % SaveStateStore.SlotCount + 1;
            return MenuAction.None;
        }
        var from = items.Select((it, i) => (it, i)).Where(p => p.it.Section == item.Section).Select(p => p.i).ToList();
        var to = items.Select((it, i) => (it, i)).Where(p => p.it.Section is MenuSection.Game or MenuSection.App && p.it.Section != item.Section).Select(p => p.i).ToList();
        if (to.Count > 0) SelectedIndex = to[Math.Min(from.IndexOf(SelectedIndex), to.Count - 1)];
        return MenuAction.None;
    }

    public MenuAction Activate(SystemMenuContext context)
    {
        var items = Items(context);
        if (SelectedIndex < 0 || SelectedIndex >= items.Count) return MenuAction.None;
        var item = items[SelectedIndex];
        return Phase switch
        {
            SystemMenuPhase.Main => ActivateMain(item),
            SystemMenuPhase.SlotActions => ActivateSlotAction(item),
            SystemMenuPhase.Options => ActivateOption(item, context),
            _ when IsConfirming => ActivateConfirm(item),
            _ => MenuAction.None
        };
    }

    private MenuAction ActivateMain(MenuItem item)
    {
        switch (item.Action)
        {
            case MenuAction.SaveSlotStrip:
                Phase = SystemMenuPhase.SlotActions;
                SelectedIndex = 0;
                return MenuAction.None;
            case MenuAction.Resume:
                Close();
                return MenuAction.Resume;
            case MenuAction.OpenOptions:
                Phase = SystemMenuPhase.Options;
                SelectedIndex = 0;
                return MenuAction.None;
            case MenuAction.OpenHelp:
                return MenuAction.OpenHelp;
            case MenuAction.RestartPyramid: return Confirm(SystemMenuPhase.ConfirmRestartPyramid);
            case MenuAction.RestartGame: return Confirm(SystemMenuPhase.ConfirmRestart);
            case MenuAction.SwitchEdition: return Confirm(SystemMenuPhase.ConfirmSwitchEdition);
            case MenuAction.OpenRomSetup: return Confirm(SystemMenuPhase.ConfirmRomSetup);
            case MenuAction.OpenLevelEditor: return Confirm(SystemMenuPhase.ConfirmLevelEditor);
            case MenuAction.PlayCustomLevels: return Confirm(SystemMenuPhase.ConfirmCustomLevels);
            case MenuAction.Quit: return Confirm(SystemMenuPhase.ConfirmQuit);
            default: return item.Action;
        }
    }

    private MenuAction Confirm(SystemMenuPhase phase)
    {
        Phase = phase;
        SelectedIndex = 1; // CANCEL: a stray Enter never leaves the run.
        return MenuAction.None;
    }

    private MenuAction ActivateSlotAction(MenuItem item)
    {
        switch (item.Action)
        {
            case MenuAction.SaveStateSlot:
                ReturnToMain(0);
                return MenuAction.SaveStateSlot;
            case MenuAction.LoadSaveStateSlot:
                Close();
                return MenuAction.LoadSaveStateSlot;
            case MenuAction.DeleteSaveStateSlot:
                return Confirm(SystemMenuPhase.ConfirmDeleteSlot);
            default:
                ReturnToMain(0);
                return MenuAction.None;
        }
    }

    private MenuAction ActivateOption(MenuItem item, SystemMenuContext context)
    {
        if (item.Action == MenuAction.None) { ReturnToMain(OptionsIndex(context)); return MenuAction.None; }
        return item.Action;
    }

    private MenuAction ActivateConfirm(MenuItem item)
    {
        bool deleting = Phase == SystemMenuPhase.ConfirmDeleteSlot;
        if (item.Label == "CANCEL")
        {
            if (deleting) { Phase = SystemMenuPhase.SlotActions; SelectedIndex = 0; }
            else ReturnToMain(ContinueIndex);
            return MenuAction.None;
        }
        var action = item.Action;
        if (deleting) ReturnToMain(0);
        else Close();
        return action;
    }

    /// <summary>Index of OPTIONS in the main list; RESTART PYRAMID may be missing above it.</summary>
    private static int OptionsIndex(SystemMenuContext context) => Array.FindIndex(MainItems(context), i => i.Action == MenuAction.OpenOptions);

    private void ReturnToMain(int index)
    {
        Phase = SystemMenuPhase.Main;
        SelectedIndex = index;
    }

    public void Back(SystemMenuContext context)
    {
        switch (Phase)
        {
            case SystemMenuPhase.Main: Close(); break;
            case SystemMenuPhase.Closed: break;
            case SystemMenuPhase.Options: ReturnToMain(OptionsIndex(context)); break;
            case SystemMenuPhase.SlotActions: ReturnToMain(0); break;
            case SystemMenuPhase.ConfirmDeleteSlot: Phase = SystemMenuPhase.SlotActions; SelectedIndex = 0; break;
            default: ReturnToMain(ContinueIndex); break;
        }
    }
}
