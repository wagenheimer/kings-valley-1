using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>The ESC pause menu, the F1 help and what keeps the screen clear while the game is played.</summary>
internal sealed partial class RoomViewerGame
{
    /// <summary>Frames a pause-menu message stays on screen.</summary>
    private const int ToastFrames = 150;

    /// <summary>The mouse pointer hides during play and comes back this many frames after it last moved.</summary>
    private const int PointerIdleFrames = 120;

    private readonly HelpBook _help = new();
    private HelpArt? _helpArt;
    private readonly List<Texture2D> _helpTextures = [];
    private SessionSaveState? _entrySnapshot;
    private string? _toast;
    private int _toastFrames, _pointerIdle = PointerIdleFrames;

    private SystemMenuContext MenuContext => new(_preferences, _saveSlots, CanSaveState, SwitchEditionLabel, _entrySnapshot != null);

    /// <summary>
    /// True for the research viewer and the automated runs, where every key always worked; otherwise the
    /// developer shortcuts need Options > DEV SHORTCUTS.
    /// </summary>
    private bool DevShortcutsActive => _preferences.DevShortcuts || _startupMenu == null || _evidence != null || _motionSmoke;

    /// <summary>The run itself is on screen: no menu, help, title or editor in front of it.</summary>
    private bool InGameplay => _session != null && !_inStartup && (_editorScreen == null || Playing)
        && !_systemMenu.IsOpen && !_help.IsOpen && _titlePhase == TitlePhase.None && _lab && !_attractDemo;

    private void ShowToast(string message)
    {
        _toast = message;
        _toastFrames = ToastFrames;
    }

    /// <summary>A new run, a load or another edition: RESTART PYRAMID then waits for the next pyramid entry.</summary>
    private void ResetEntrySnapshot() => _entrySnapshot = null;

    /// <summary>Remembers the run as it was when Vick first took control in this pyramid, for RESTART PYRAMID.</summary>
    private void TrackPyramidEntry()
    {
        if (_session == null || Playing || _attractDemo || _itemSmoke != null) return;
        if (_entrySnapshot is { } entry && entry.Pyramid == _session.Pyramid) return;
        if (CanSaveState) _entrySnapshot = _session.CaptureSaveState();
    }

    /// <summary>Hides the pointer while the game is played and keeps the window title free of key lists.</summary>
    private void UpdateGameplayChrome(MouseState mouse)
    {
        bool moved = mouse.X != _prevMouse.X || mouse.Y != _prevMouse.Y || mouse.LeftButton != _prevMouse.LeftButton;
        _pointerIdle = moved ? 0 : Math.Min(_pointerIdle + 1, PointerIdleFrames);
        bool visible = !InGameplay || _pointerIdle < PointerIdleFrames;
        if (IsMouseVisible != visible) IsMouseVisible = visible;
        if (_toastFrames > 0 && --_toastFrames == 0) _toast = null;
    }

    private void OpenPauseMenu()
    {
        _pauseScreenshotBmp = CanSaveState ? CapturePauseScreenshot() : null;
        RefreshEditions();
        RefreshSaveSlots();
        _toast = null;
        _systemMenu.Open();
    }

    // ------------------------------------------------------------------ help

    private void UpdateHelp(KeyboardState keys, GamePadState pad, MouseState mouse)
    {
        bool Pressed(Keys k) => keys.IsKeyDown(k) && !_previous.IsKeyDown(k);
        bool PadPressed(Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
        bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;
        if (Pressed(Keys.Escape) || PadPressed(Buttons.B) || PadPressed(Buttons.Start) || PadPressed(Buttons.Back)) { _help.Close(); return; }
        if (Pressed(Keys.F1) || clicked) { _help.Advance(); return; }
        if (Pressed(Keys.Right) || Pressed(Keys.D) || Pressed(Keys.PageDown) || PadPressed(Buttons.DPadRight) || PadPressed(Buttons.RightShoulder) || PadPressed(Buttons.A) || _stick.Right) _help.Turn(1);
        if (Pressed(Keys.Left) || Pressed(Keys.A) || Pressed(Keys.PageUp) || PadPressed(Buttons.DPadLeft) || PadPressed(Buttons.LeftShoulder) || _stick.Left) _help.Turn(-1);
    }

    private void BuildHelpArt(RoomViewerSession session)
    {
        DisposeHelpArt();
        Texture2D? Picture(byte[]? indices, int width, int height)
        {
            if (indices == null) return null;
            var texture = new Texture2D(GraphicsDevice, width, height);
            texture.SetData(Colors(indices, transparent: true));
            _helpTextures.Add(texture);
            return texture;
        }
        Texture2D? Pose(HeldTool held) => _poses.TryGetValue((held, 1, 2), out var t) ? t : null;

        // One picture per gem colour, as the ROM draws them.
        var gems = new List<Texture2D>();
        var seen = new HashSet<string>();
        for (int skip = 0; skip < 40 && gems.Count < 4; skip++)
        {
            byte[]? gem = session.ObjectPictureIndices("gem", 8, 8, 0, 0, skip);
            if (gem == null) break;
            if (gem.All(i => i == 0) || !seen.Add(Convert.ToHexString(gem))) continue;
            if (Picture(gem, 8, 8) is { } texture) gems.Add(texture);
        }
        var mummies = _mummyPoses.GroupBy(p => p.Key.Color).Select(g => g.OrderBy(p => p.Key.Pattern).First().Value).Take(4).ToList();
        _helpArt = new HelpArt(
            Pose(HeldTool.None), Pose(HeldTool.Knife), Pose(HeldTool.Pickaxe),
            mummies, _doorFront, gems,
            Picture(session.ObjectPictureIndices("knife", 8, 8), 8, 8),
            Picture(session.ObjectPictureIndices("pickaxe", 8, 8), 8, 8),
            Picture(session.ObjectPictureIndices("rotatingDoor", 16, 24), 16, 24));
    }

    private void DisposeHelpArt()
    {
        foreach (var texture in _helpTextures) texture.Dispose();
        _helpTextures.Clear();
        _helpArt = null;
    }

    // ------------------------------------------------------------------ pause menu

    private void UpdateSystemMenu(KeyboardState keys, GamePadState pad, MouseState mouse, NativeViewport viewport)
    {
        bool Pressed(Keys k) => keys.IsKeyDown(k) && !_previous.IsKeyDown(k);
        bool PadPressed(Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
        bool pointerMoved = mouse.X != _prevMouse.X || mouse.Y != _prevMouse.Y;
        bool clicked = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;
        var context = MenuContext;

        if (Pressed(Keys.Escape) || PadPressed(Buttons.Start) || PadPressed(Buttons.B)) { _systemMenu.Back(context); return; }
        if (Pressed(Keys.F1)) { _help.Open(); return; }
        if (Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp) || _stick.Up) _systemMenu.Move(-1, context);
        if (Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown) || _stick.Down) _systemMenu.Move(1, context);
        if (Pressed(Keys.Left) || Pressed(Keys.A) || PadPressed(Buttons.DPadLeft) || _stick.Left) ApplySystemAction(_systemMenu.AdjustHorizontal(-1, context), -1);
        if (Pressed(Keys.Right) || Pressed(Keys.D) || PadPressed(Buttons.DPadRight) || _stick.Right) ApplySystemAction(_systemMenu.AdjustHorizontal(1, context), 1);

        if (viewport.Width > 0 && viewport.Height > 0)
        {
            int nx = (mouse.X - viewport.X) * 256 / viewport.Width;
            int ny = (mouse.Y - viewport.Y) * 192 / viewport.Height;
            if (_systemMenu.Phase == SystemMenuPhase.Main)
                for (int slot = 1; slot <= SaveStateStore.SlotCount; slot++)
                {
                    var card = PauseMenuRenderer.CardRect(slot);
                    card.Inflate(2, 2);
                    card.Height += 20; // the caption under the card
                    if (!card.Contains(nx, ny)) continue;
                    if (pointerMoved || clicked) _systemMenu.SelectSlot(slot);
                    if (clicked) { ApplySystemAction(_systemMenu.Activate(MenuContext), 1); return; }
                }
            var bounds = PauseMenuRenderer.ItemBounds(_systemMenu, context);
            var items = _systemMenu.Items(context);
            for (int i = 0; i < bounds.Length; i++)
            {
                if (items[i].Section == MenuSection.SaveState && _systemMenu.Phase == SystemMenuPhase.Main) continue;
                if (!bounds[i].Contains(nx, ny)) continue;
                _systemMenu.Hover(i, pointerMoved, context);
                if (clicked) { ApplySystemAction(_systemMenu.Activate(context), 1); return; }
            }
        }
        if (Pressed(Keys.Enter) || Pressed(Keys.Space) || PadPressed(Buttons.A))
            ApplySystemAction(_systemMenu.Activate(context), 1);
    }

    private void ApplySystemAction(MenuAction action, int delta)
    {
        if (action != MenuAction.None) Console.WriteLine($"[Pause] {action}");
        switch (action)
        {
            case MenuAction.OpenHelp:
                _help.Open();
                break;
            case MenuAction.RestartPyramid when _session != null && _entrySnapshot != null:
                RestoreRun(_entrySnapshot, "pyramid restart");
                break;
            case MenuAction.RestartGame when _session != null:
                _session.EndPlayerLab();
                ResetEntrySnapshot();
                BeginStartingFromMenu();
                break;
            case MenuAction.SaveStateSlot when _session != null && CanSaveState:
                _saveStates.Save(_systemMenu.SelectedSaveSlot, _session.CaptureSaveState(), _pauseScreenshotBmp);
                RefreshSaveSlots();
                ShowToast($"SAVED TO SLOT {_systemMenu.SelectedSaveSlot}");
                break;
            case MenuAction.LoadSaveStateSlot when _session != null:
                SessionSaveState state;
                try { state = _saveStates.Load(_session.SourceSha1, _systemMenu.SelectedSaveSlot); }
                catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException or IOException)
                {
                    Console.WriteLine($"[SaveState] slot {_systemMenu.SelectedSaveSlot} not loaded: {error.Message}");
                    break;
                }
                ResetEntrySnapshot();
                RestoreRun(state, $"slot {_systemMenu.SelectedSaveSlot}");
                break;
            case MenuAction.DeleteSaveStateSlot when _session != null:
                _saveStates.Delete(_session.SourceSha1, _systemMenu.SelectedSaveSlot);
                RefreshSaveSlots();
                ShowToast($"SLOT {_systemMenu.SelectedSaveSlot} DELETED");
                break;
            case MenuAction.ToggleMusic:
                SavePreferences(_preferences with { MusicEnabled = !_preferences.MusicEnabled });
                _audio?.SetMusicEnabled(_preferences.MusicEnabled);
                if (_preferences.MusicEnabled && StageMusicExpected) _audio?.Play(11);
                break;
            case MenuAction.ToggleSoundEffects:
                SavePreferences(_preferences with { SoundEffectsEnabled = !_preferences.SoundEffectsEnabled });
                _audio?.SetSoundEffectsEnabled(_preferences.SoundEffectsEnabled);
                break;
            case MenuAction.CycleAudioProfile:
                SavePreferences(_preferences.CycleAudioProfile(delta));
                if (_audioPath != null && _session != null)
                {
                    _audio?.Dispose();
                    _audio = new GameAudio(_audioPath, _session.SourceSha1, _preferences.NormalizedAudioProfile, _preferences.MusicEnabled, _preferences.SoundEffectsEnabled);
                    if (_preferences.MusicEnabled && StageMusicExpected) _audio.Play(11);
                }
                break;
            case MenuAction.ToggleFullscreen:
                SavePreferences(_preferences with { Fullscreen = !_preferences.Fullscreen });
                _graphics.IsFullScreen = _preferences.Fullscreen;
                _graphics.ApplyChanges();
                break;
            case MenuAction.ToggleDevShortcuts:
                SavePreferences(_preferences with { DevShortcuts = !_preferences.DevShortcuts });
                break;
            case MenuAction.SwitchEdition when OtherEdition is { IsAvailable: true } other:
                _audio?.Play(0);
                ResetEntrySnapshot();
                if (other.Availability != EditionAvailability.Ready) _inStartup = true;
                ActivateEdition(other);
                break;
            case MenuAction.OpenLevelEditor when _session != null:
                _audio?.Play(0);
                _inStartup = false;
                OpenEditor();
                break;
            case MenuAction.PlayCustomLevels when _session != null:
                _audio?.Play(0);
                _inStartup = false;
                OpenEditor();
                _editorScreen!.OpenPlayBrowser();
                break;
            case MenuAction.OpenRomSetup:
                _audio?.Play(0);
                ResetEntrySnapshot();
                RefreshEditions();
                _inStartup = true;
                _startupMenu?.ResetToNeedsRom();
                Window.Title = "King's Valley I - ROM Setup";
                break;
            case MenuAction.Quit:
                Exit();
                break;
        }
    }

    /// <summary>The stage music should be playing under the menu: a run is on, outside a door transition.</summary>
    private bool StageMusicExpected => _lab && !_attractDemo && _session != null && !_session.DoorTransitionActive;

    private void SavePreferences(UserPreferences next)
    {
        _preferences = next;
        _preferences.Save(_cacheRoot);
    }

    private void RestoreRun(SessionSaveState state, string what)
    {
        var session = _session!;
        try { session.RestoreSaveState(state); }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or ArgumentException)
        {
            Console.WriteLine($"[SaveState] {what} not restored: {error.Message}");
            return;
        }
        _systemMenu.Close();
        _titlePhase = TitlePhase.None;
        _lab = true;
        _stepHold = 0;
        DispatchAudio();
        Refresh();
    }

    /// <summary>Draws the save-state pictures over the pause menu at the window's own resolution.</summary>
    private void DrawSaveThumbnails(NativeViewport viewport)
    {
        if (_help.IsOpen || !PauseMenuRenderer.ShowsThumbnails(_systemMenu)) return;
        // Behind a modal box the pictures dim with the rest of the menu.
        var tint = _systemMenu.Phase == SystemMenuPhase.Main ? Color.White : new Color(110, 110, 110);
        for (int slot = 1; slot <= SaveStateStore.SlotCount; slot++)
        {
            if (_saveThumbnails[slot - 1] is not { } texture) continue;
            var rect = PauseMenuRenderer.ThumbnailRect(slot);
            _batch.Draw(texture, new Rectangle(viewport.X + rect.X * viewport.Scale, viewport.Y + rect.Y * viewport.Scale,
                rect.Width * viewport.Scale, rect.Height * viewport.Scale), tint);
        }
    }
}
