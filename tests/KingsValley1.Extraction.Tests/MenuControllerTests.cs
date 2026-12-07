using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Extraction.Tests;

public sealed class MenuControllerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kv1-prefs-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void StartupMenuHandlesGuideExtractionErrorAndReadyTransitions()
    {
        var menu = new StartupMenuController();
        Assert.Equal(StartupPhase.NeedsRom, menu.Phase);
        menu.Move(1);
        Assert.Equal(MenuAction.None, menu.Activate());
        Assert.Equal(StartupPhase.Guide, menu.Phase);
        Assert.Equal(MenuAction.None, menu.Back());
        Assert.Equal(StartupPhase.NeedsRom, menu.Phase);

        menu.BeginExtraction("Step 1");
        Assert.Equal(StartupPhase.Extracting, menu.Phase);
        menu.BeginExtraction("Duplicate");
        Assert.Equal("Step 1", menu.StatusMessage);
        Assert.Equal(MenuAction.None, menu.Activate());

        menu.FailExtraction("Bad ROM");
        Assert.Equal(StartupPhase.Error, menu.Phase);
        Assert.Equal(MenuAction.RetryExtraction, menu.Activate());

        menu.CompleteExtraction("Expanded disk / 60 pyramids");
        Assert.Equal(StartupPhase.Ready, menu.Phase);
        Assert.Equal(MenuAction.Play, menu.Activate());
        menu.Move(1);
        Assert.Equal(MenuAction.OpenLevelEditor, menu.Activate());
        Assert.Equal(MenuAction.None, menu.Back());
        Assert.Equal(StartupPhase.Ready, menu.Phase);
        Assert.Equal(MenuAction.None, new StartupMenuController().Back());
    }

    [Fact]
    public void ReadyMenuOffersTheOtherExtractedEditionAndAddsNewFilesSeparately()
    {
        static EditionEntry Edition(EditionKind kind, string title, EditionAvailability availability) =>
            new(kind, title, title, availability, null, null, "", "", "");
        var editions = new[]
        {
            Edition(EditionKind.OriginalCartridge, "ORIGINAL (15)", EditionAvailability.Ready),
            Edition(EditionKind.ExpandedDisk, "EXPANDED (60)", EditionAvailability.Ready)
        };
        var menu = new StartupMenuController(true, "EXPANDED", editions) { ActiveEdition = EditionKind.ExpandedDisk };
        var labels = menu.Items.Select(i => i.Label).ToArray();
        Assert.Contains("SWITCH TO ORIGINAL (15)", labels);
        Assert.DoesNotContain("SWITCH TO EXPANDED (60)", labels);
        Assert.Equal(MenuAction.ActivateEdition1, menu.Items.Single(i => i.Label.StartsWith("SWITCH")).Action);
        Assert.Equal(MenuAction.SelectRom, menu.Items.Single(i => i.Label == "ADD ROM / DISK...").Action);

        // An edition only found in the game folder still needs its extraction; one never seen is not offered.
        menu.SetEditions([Edition(EditionKind.OriginalCartridge, "ORIGINAL (15)", EditionAvailability.FoundInFolder), editions[1]]);
        Assert.Contains("EXTRACT ORIGINAL (15)", menu.Items.Select(i => i.Label));
        menu.SetEditions([Edition(EditionKind.OriginalCartridge, "ORIGINAL (15)", EditionAvailability.NotFound), editions[1]]);
        Assert.DoesNotContain(menu.Items, i => i.Action == MenuAction.ActivateEdition1);
    }

    [Fact]
    public void PauseMenuOpensOnContinueAndRequiresConfirmationToLeave()
    {
        var menu = new SystemMenuController();
        var context = new SystemMenuContext(new UserPreferences());
        Assert.False(menu.IsOpen);
        menu.Open();
        Assert.True(menu.IsOpen);
        Assert.Equal(SystemMenuController.ContinueIndex, menu.SelectedIndex);
        Assert.Equal(MenuAction.Resume, menu.Items(context)[menu.SelectedIndex].Action);

        menu.Hover(5, pointerMoved: false, context);
        Assert.Equal(SystemMenuController.ContinueIndex, menu.SelectedIndex);

        int restart = Index(menu, context, MenuAction.RestartPyramid);
        menu.Hover(restart, pointerMoved: true, context);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.ConfirmRestartPyramid, menu.Phase);
        Assert.Equal(1, menu.SelectedIndex);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);

        menu.Hover(Index(menu, context, MenuAction.Quit), pointerMoved: true, context);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.ConfirmQuit, menu.Phase);
        menu.Move(-1, context);
        Assert.Equal(MenuAction.Quit, menu.Activate(context));
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void PauseMenuKeepsGameAndRomActionsInSeparateSections()
    {
        var context = new SystemMenuContext(new UserPreferences(), SwitchEditionLabel: "SWITCH EDITION");
        var items = SystemMenuController.MainItems(context);
        Assert.Equal(MenuSection.SaveState, items[0].Section);
        Assert.Equal(
            [MenuAction.Resume, MenuAction.RestartPyramid, MenuAction.RestartGame, MenuAction.OpenOptions, MenuAction.OpenHelp],
            items.Where(i => i.Section == MenuSection.Game).Select(i => i.Action));
        Assert.Equal(
            [MenuAction.SwitchEdition, MenuAction.OpenRomSetup, MenuAction.OpenLevelEditor, MenuAction.PlayCustomLevels, MenuAction.Quit],
            items.Where(i => i.Section == MenuSection.App).Select(i => i.Action));
        // Without an entry snapshot there is nothing to restart the pyramid from.
        Assert.DoesNotContain(SystemMenuController.MainItems(context with { CanRestartPyramid = false }), i => i.Action == MenuAction.RestartPyramid);

        var menu = new SystemMenuController();
        menu.Open();
        menu.AdjustHorizontal(1, context);
        Assert.Equal(MenuAction.SwitchEdition, menu.Items(context)[menu.SelectedIndex].Action);
        menu.Move(1, context);
        menu.AdjustHorizontal(-1, context);
        Assert.Equal(MenuAction.RestartPyramid, menu.Items(context)[menu.SelectedIndex].Action);

        menu.Hover(0, pointerMoved: true, context);
        Assert.Equal(1, menu.SelectedSaveSlot);
        menu.AdjustHorizontal(-1, context);
        Assert.Equal(3, menu.SelectedSaveSlot);
        menu.AdjustHorizontal(1, context);
        Assert.Equal(1, menu.SelectedSaveSlot);
    }

    [Fact]
    public void PauseMenuOpensTheLevelEditorAfterConfirmation()
    {
        var menu = new SystemMenuController();
        var context = new SystemMenuContext(new UserPreferences());
        menu.Open();
        int editor = Index(menu, context, MenuAction.OpenLevelEditor);
        Assert.Equal("LEVEL EDITOR", menu.Items(context)[editor].Label);

        menu.Hover(editor, pointerMoved: true, context);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.ConfirmLevelEditor, menu.Phase);
        Assert.True(menu.IsConfirming);
        Assert.Equal("LEAVE RUN FOR LEVEL EDITOR?", menu.ConfirmPrompt);
        menu.Move(-1, context);
        Assert.Equal(MenuAction.OpenLevelEditor, menu.Activate(context));
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void OptionsHoldSoundVideoAndDevShortcutsWhichStartOff()
    {
        var prefs = UserPreferences.Load(_root);
        Assert.False(prefs.DevShortcuts);
        var context = new SystemMenuContext(prefs);
        var menu = new SystemMenuController();
        menu.Open();
        menu.Hover(Index(menu, context, MenuAction.OpenOptions), pointerMoved: true, context);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.Options, menu.Phase);

        int dev = Index(menu, context, MenuAction.ToggleDevShortcuts);
        Assert.Equal("DEV SHORTCUTS: OFF", menu.Items(context)[dev].Label);
        menu.Hover(dev, pointerMoved: true, context);
        Assert.Equal(MenuAction.ToggleDevShortcuts, menu.AdjustHorizontal(1, context));
        Assert.Equal(MenuAction.ToggleDevShortcuts, menu.Activate(context));

        (prefs with { DevShortcuts = true }).Save(_root);
        Assert.True(UserPreferences.Load(_root).DevShortcuts);
        Assert.Contains(UserPreferences.DevShortcutKeys, k => k.Key.Contains("PGUP"));

        menu.Back(context);
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);
        Assert.Equal(MenuAction.OpenOptions, menu.Items(context)[menu.SelectedIndex].Action);
    }

    private static int Index(SystemMenuController menu, SystemMenuContext context, MenuAction action) =>
        menu.Items(context).ToList().FindIndex(i => i.Action == action);

    [Fact]
    public void SaveStateStoreSavesLoadsAndDeletesWithScreenshot()
    {
        var store = new SaveStateStore(_root);
        string sha1 = new string('a', 40);
        var state = new SessionSaveState(sha1, 2, 1, 4500, 5000, 4, 12, 34, 100, 72, [0, 1], 120, 72, 1, 0, 1, 2, HeldTool.Pickaxe, 2, [0, 1], [[0, 1]]);
        byte[] bmp = [0x42, 0x4D, 1, 2, 3];
        store.Save(2, state, bmp);

        var slots = store.ListSlots(sha1);
        Assert.False(slots[0].Exists);
        Assert.True(slots[1].Exists);
        Assert.Equal(2, slots[1].Pyramid);
        Assert.Equal(4500, slots[1].Score);
        Assert.True(File.Exists(slots[1].ScreenshotPath));

        var loaded = store.Load(sha1, 2);
        Assert.Equal(state.Score, loaded.Score);
        Assert.Equal(state.Held, loaded.Held);

        var menu = new SystemMenuController();
        var context = new SystemMenuContext(new UserPreferences(), slots);
        menu.Open();
        menu.Move(-1, context);
        menu.AdjustHorizontal(1, context);
        Assert.Equal(2, menu.SelectedSaveSlot);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.SlotActions, menu.Phase);
        Assert.Equal(["OVERWRITE", "LOAD", "DELETE", "CANCEL"], menu.Items(context).Select(i => i.Label));
        Assert.Equal(MenuAction.SaveStateSlot, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);
        Assert.Equal(0, menu.SelectedIndex);

        // An empty slot offers only saving, and nothing but CANCEL outside play.
        menu.SelectSlot(1);
        menu.Activate(context);
        Assert.Equal(["SAVE HERE", "CANCEL"], menu.Items(context).Select(i => i.Label));
        menu.Back(context);
        menu.Activate(context with { CanSave = false });
        Assert.Equal(["CANCEL"], menu.Items(context with { CanSave = false }).Select(i => i.Label));
        menu.Back(context);

        menu.SelectSlot(2);
        menu.Activate(context);
        menu.Hover(2, pointerMoved: true, context);
        Assert.Equal(MenuAction.None, menu.Activate(context));
        Assert.Equal(SystemMenuPhase.ConfirmDeleteSlot, menu.Phase);
        Assert.Equal("DELETE SLOT 2?", menu.ConfirmPrompt);
        menu.Back(context);
        Assert.Equal(SystemMenuPhase.SlotActions, menu.Phase);
        menu.Hover(1, pointerMoved: true, context);
        Assert.Equal(MenuAction.LoadSaveStateSlot, menu.Activate(context));
        Assert.False(menu.IsOpen);

        store.Delete(sha1, 2);
        Assert.False(store.ListSlots(sha1)[1].Exists);
    }

    [Fact]
    public void UserPreferencesPersistAcrossSaveAndLoad()
    {
        var defaults = UserPreferences.Load(_root);
        Assert.True(defaults.MusicEnabled);
        Assert.True(defaults.SoundEffectsEnabled);
        Assert.Equal("Original", defaults.NormalizedAudioProfile);
        Assert.False(defaults.Fullscreen);

        var updated = defaults.CycleAudioProfile() with { MusicEnabled = false, Fullscreen = true };
        updated.Save(_root);
        var reloaded = UserPreferences.Load(_root);
        Assert.False(reloaded.MusicEnabled);
        Assert.Equal("Stereo", reloaded.NormalizedAudioProfile);
        Assert.True(reloaded.Fullscreen);

        File.WriteAllText(Path.Combine(_root, "preferences.json"), "{not-valid-json");
        Assert.Equal(new UserPreferences(), UserPreferences.Load(_root));
    }

    [Fact]
    public void EditionCatalogAndSwitchEditionKeepSaveStatesIndependent()
    {
        string cacheRoot = Path.Combine(_root, "cache");
        string scanDir = Path.Combine(_root, "scan");
        Directory.CreateDirectory(scanDir);
        File.WriteAllBytes(Path.Combine(scanDir, "invalid.rom"), [1, 2, 3]);

        var cache = new FirstRunCache(cacheRoot, (_, _, _) => { }, (_, _) => { });
        var editions = EditionCatalog.Discover(cache, [scanDir]);
        Assert.Equal(2, editions.Length);
        Assert.All(editions, e => Assert.Equal(EditionAvailability.NotFound, e.Availability));

        var startup = new StartupMenuController(false, "", editions);
        Assert.Equal(5, startup.Items.Count);
        Assert.Equal(EditionKind.OriginalCartridge, startup.HoveredEdition?.Kind);
        Assert.Equal(MenuAction.ActivateEdition1, startup.Activate());
        startup.Move(1);
        Assert.Equal(EditionKind.ExpandedDisk, startup.HoveredEdition?.Kind);
        Assert.Equal(MenuAction.ActivateEdition2, startup.Activate());

        var sys = new SystemMenuController();
        var plain = new SystemMenuContext(new UserPreferences());
        var switching = plain with { SwitchEditionLabel = "SWITCH TO ORIGINAL (15)" };
        sys.Open();
        Assert.DoesNotContain(sys.Items(plain), i => i.Action == MenuAction.SwitchEdition);
        sys.Hover(Index(sys, switching, MenuAction.SwitchEdition), pointerMoved: true, switching);
        Assert.Equal(MenuAction.None, sys.Activate(switching));
        Assert.Equal(SystemMenuPhase.ConfirmSwitchEdition, sys.Phase);
        sys.Move(-1, switching);
        Assert.Equal(MenuAction.SwitchEdition, sys.Activate(switching));

        var store = new SaveStateStore(_root);
        string shaOrig = new string('a', 40), shaExp = new string('b', 40);
        store.Save(1, new SessionSaveState(shaOrig, 0, 0, 1000, 1000, 4, 0, 0, 0, 0, [], 10, 20, 0, 0, 1, 1, HeldTool.None, 0, [], [[0]]), null);
        store.Save(1, new SessionSaveState(shaExp, 5, 0, 9000, 9000, 4, 0, 0, 0, 0, [], 10, 20, 0, 0, 1, 1, HeldTool.None, 0, [], [[0]]), null);
        Assert.Equal(0, store.Load(shaOrig, 1).Pyramid);
        Assert.Equal(5, store.Load(shaExp, 1).Pyramid);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
