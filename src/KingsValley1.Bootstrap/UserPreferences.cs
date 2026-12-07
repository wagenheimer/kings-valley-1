using System.Text.Json;

namespace KingsValley1.Bootstrap;

public sealed record UserPreferences(
    bool MusicEnabled = true,
    bool SoundEffectsEnabled = true,
    string AudioProfile = "Original",
    bool Fullscreen = false,
    bool DevShortcuts = false)
{
    /// <summary>
    /// Keys that change the game in ways the original never allowed. They only work while <see cref="DevShortcuts"/>
    /// is on (Options in the pause menu); the help screen lists them from here.
    /// </summary>
    public static readonly (string Key, string Effect)[] DevShortcutKeys =
    [
        ("P", "ROOM VIEWER ON/OFF"),
        ("PGUP / PGDN", "SKIP PYRAMID"),
        ("R", "NEW GAME AT ONCE"),
        ("VIEWER < >", "CHANGE ROOM"),
        ("VIEWER G R A", "ITEMS / ACTORS")
    ];

    public static readonly string[] SupportedAudioProfiles = ["Original", "Stereo", "Remaster"];

    public string NormalizedAudioProfile => SupportedAudioProfiles.FirstOrDefault(
        p => p.Equals(AudioProfile, StringComparison.OrdinalIgnoreCase)) ?? "Original";

    public UserPreferences CycleAudioProfile(int delta = 1)
    {
        int index = Array.IndexOf(SupportedAudioProfiles, NormalizedAudioProfile);
        int next = (index + delta % SupportedAudioProfiles.Length + SupportedAudioProfiles.Length) % SupportedAudioProfiles.Length;
        return this with { AudioProfile = SupportedAudioProfiles[next] };
    }

    public static UserPreferences Load(string root)
    {
        string path = Path.Combine(Path.GetFullPath(root), "preferences.json");
        try
        {
            if (!File.Exists(path)) return new UserPreferences();
            var loaded = JsonSerializer.Deserialize<UserPreferences>(File.ReadAllBytes(path));
            return loaded is null ? new UserPreferences() : loaded with { AudioProfile = loaded.NormalizedAudioProfile };
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new UserPreferences();
        }
    }

    public void Save(string root)
    {
        string directory = Path.GetFullPath(root);
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "preferences.json");
        string temp = path + ".tmp." + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this with { AudioProfile = NormalizedAudioProfile }, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}
