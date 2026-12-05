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
    public void SystemMenuRequiresConfirmationAndIgnoresStaticMouseHover()
    {
        var menu = new SystemMenuController();
        var prefs = new UserPreferences();
        Assert.False(menu.IsOpen);
        menu.Open();
        Assert.True(menu.IsOpen);

        menu.Hover(4, pointerMoved: false, prefs);
        Assert.Equal(0, menu.SelectedIndex);
        menu.Hover(6, pointerMoved: true, prefs);
        Assert.Equal(6, menu.SelectedIndex);
        Assert.Equal(MenuAction.CycleAudioProfile, menu.Activate(prefs));

        menu.Hover(1, pointerMoved: true, prefs);
        Assert.Equal(MenuAction.None, menu.Activate(prefs));
        Assert.Equal(SystemMenuPhase.ConfirmRestart, menu.Phase);
        Assert.Equal(1, menu.SelectedIndex);
        Assert.Equal(MenuAction.None, menu.Activate(prefs));
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);

        menu.Hover(11, pointerMoved: true, prefs);
        Assert.Equal(MenuAction.None, menu.Activate(prefs));
        Assert.Equal(SystemMenuPhase.ConfirmQuit, menu.Phase);
        menu.Move(-1, prefs);
        Assert.Equal(MenuAction.Quit, menu.Activate(prefs));
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void SystemMenuOpensTheLevelEditorAfterConfirmation()
    {
        var menu = new SystemMenuController();
        var prefs = new UserPreferences();
        menu.Open();
        var items = menu.Items(prefs);
        int editor = items.ToList().FindIndex(i => i.Action == MenuAction.OpenLevelEditor);
        Assert.Equal("LEVEL EDITOR", items[editor].Label);
        Assert.Equal(MenuAction.Quit, items[^1].Action);

        menu.Hover(editor, pointerMoved: true, prefs);
        Assert.Equal(MenuAction.None, menu.Activate(prefs));
        Assert.Equal(SystemMenuPhase.ConfirmLevelEditor, menu.Phase);
        Assert.True(menu.IsConfirming);
        Assert.Equal("LEAVE RUN FOR LEVEL EDITOR?", menu.ConfirmPrompt);
        Assert.Equal(1, menu.SelectedIndex);
        Assert.Equal(MenuAction.None, menu.Activate(prefs));
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);

        menu.Hover(editor, pointerMoved: true, prefs);
        menu.Activate(prefs);
        menu.Move(-1, prefs);
        Assert.Equal(MenuAction.OpenLevelEditor, menu.Activate(prefs));
        Assert.False(menu.IsOpen);
    }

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
        var prefs = new UserPreferences();
        menu.Open();
        menu.Hover(2, pointerMoved: true, prefs, slots);
        Assert.Equal(MenuAction.None, menu.Activate(prefs, slots));
        Assert.Equal(SystemMenuPhase.SaveSlots, menu.Phase);
        menu.Hover(1, pointerMoved: true, prefs, slots);
        Assert.Equal(MenuAction.SaveStateSlot, menu.Activate(prefs, slots));
        Assert.Equal(2, menu.SelectedSaveSlot);
        menu.Back();
        Assert.Equal(SystemMenuPhase.Main, menu.Phase);

        menu.Hover(3, pointerMoved: true, prefs, slots);
        Assert.Equal(MenuAction.None, menu.Activate(prefs, slots));
        Assert.Equal(SystemMenuPhase.LoadSlots, menu.Phase);
        menu.Hover(0, pointerMoved: true, prefs, slots);
        Assert.Equal(MenuAction.None, menu.Activate(prefs, slots));
        menu.Hover(1, pointerMoved: true, prefs, slots);
        Assert.Equal(MenuAction.LoadSaveStateSlot, menu.Activate(prefs, slots));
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
        var prefs = new UserPreferences();
        sys.Open();
        Assert.DoesNotContain(sys.Items(prefs), i => i.Action == MenuAction.SwitchEdition);
        sys.Hover(8, pointerMoved: true, prefs, null, true, "SWITCH TO ORIGINAL (15)");
        Assert.Equal(MenuAction.None, sys.Activate(prefs, null, true, "SWITCH TO ORIGINAL (15)"));
        Assert.Equal(SystemMenuPhase.ConfirmSwitchEdition, sys.Phase);
        sys.Move(-1, prefs, null, true, "SWITCH TO ORIGINAL (15)");
        Assert.Equal(MenuAction.SwitchEdition, sys.Activate(prefs, null, true, "SWITCH TO ORIGINAL (15)"));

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
