namespace KingsValley1.Desktop;

internal sealed partial class LevelEditorScreen
{
    /// <summary>Screen-level actions for the <c>--editor-smoke</c> script, which has no keyboard.</summary>
    internal void SmokeCommand(string command)
    {
        switch (command)
        {
            case "save": Save(); break;
            case "new-blank": Guard("start a new level", () => Replace(BlankLevel(), null)); break;
            case "browser": OpenBrowser(); break;
            case "browser-down": MoveBrowser(1); break;
            case "browser-view": ToggleBrowserView(); break;
            case "campaign": OpenCampaignPanel(); break;
            case "campaign-add": AddCurrentLevelToCampaign(); break;
            case "campaign-close": _modal = Modal.None; break;
            case "hints": RunReachabilityHints(); break;
            case "help": _help = !_help; break;
            case "map": OpenMap(); break;
            case "map-next": PageMap(1); break;
            case "map-close": CloseMap(); break;
            case "campaign-play": PlayCampaign(_campaign!); break;
            case "play-browser": OpenPlayBrowser(); break;
            case "close-browser": CloseBrowser(); break;
            case "leave": Guard("leave the editor", () => ExitRequested?.Invoke()); break;
            case "flush-recovery": FlushRecovery(); break;
            case "cancel": PromptCancel(); break;
            default: throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown smoke command.");
        }
    }
}
