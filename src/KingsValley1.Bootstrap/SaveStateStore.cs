using System.Text.Json;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Bootstrap;

public sealed record SaveStateRecord(int Slot, int Pyramid, int Score, DateTimeOffset SavedAtUtc, SessionSaveState State);

public sealed record SaveStateSummary(int Slot, bool Exists, int Pyramid, int Score, DateTimeOffset? SavedAtUtc, string ScreenshotPath)
{
    public string Label => Exists ? $"SLOT {Slot}: PYR {Pyramid + 1:00}  {Score:000000}" : $"SLOT {Slot}: EMPTY";
}

public sealed class SaveStateStore(string root)
{
    private readonly string _root = Path.GetFullPath(root);

    public const int SlotCount = 3;

    private string SlotDir(string sourceSha1)
    {
        if (sourceSha1.Length != 40 || !sourceSha1.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new InvalidDataException("Invalid source identity.");
        return Path.Combine(_root, "SaveStates", sourceSha1);
    }

    private static void ValidateSlot(int slot)
    {
        if (slot is < 1 or > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
    }

    public SaveStateSummary[] ListSlots(string sourceSha1)
    {
        string dir = SlotDir(sourceSha1);
        var result = new SaveStateSummary[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            int slot = i + 1;
            string jsonPath = Path.Combine(dir, $"slot-{slot}.json");
            string bmpPath = Path.Combine(dir, $"slot-{slot}.bmp");
            if (File.Exists(jsonPath))
            {
                try
                {
                    var rec = JsonSerializer.Deserialize<SaveStateRecord>(File.ReadAllBytes(jsonPath));
                    if (rec != null && rec.State.SourceSha1 == sourceSha1)
                    {
                        result[i] = new SaveStateSummary(slot, true, rec.Pyramid, rec.Score, rec.SavedAtUtc, File.Exists(bmpPath) ? bmpPath : "");
                        continue;
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
            }
            result[i] = new SaveStateSummary(slot, false, 0, 0, null, "");
        }
        return result;
    }

    public void Save(int slot, SessionSaveState state, byte[]? screenshotBmp)
    {
        ValidateSlot(slot);
        string dir = SlotDir(state.SourceSha1);
        Directory.CreateDirectory(dir);
        var record = new SaveStateRecord(slot, state.Pyramid, state.Score, DateTimeOffset.UtcNow, state);
        string jsonPath = Path.Combine(dir, $"slot-{slot}.json");
        string tempJson = jsonPath + ".tmp." + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(tempJson, JsonSerializer.SerializeToUtf8Bytes(record, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tempJson, jsonPath, overwrite: true);
        if (screenshotBmp is { Length: > 0 })
        {
            string bmpPath = Path.Combine(dir, $"slot-{slot}.bmp");
            string tempBmp = bmpPath + ".tmp." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tempBmp, screenshotBmp);
            File.Move(tempBmp, bmpPath, overwrite: true);
        }
    }

    public SessionSaveState Load(string sourceSha1, int slot)
    {
        ValidateSlot(slot);
        string jsonPath = Path.Combine(SlotDir(sourceSha1), $"slot-{slot}.json");
        var record = JsonSerializer.Deserialize<SaveStateRecord>(File.ReadAllBytes(jsonPath))
            ?? throw new InvalidDataException("Save state is empty.");
        if (record.State.SourceSha1 != sourceSha1)
            throw new InvalidDataException("Save state does not match this cartridge or disk.");
        return record.State;
    }

    public void Delete(string sourceSha1, int slot)
    {
        ValidateSlot(slot);
        string dir = SlotDir(sourceSha1);
        string jsonPath = Path.Combine(dir, $"slot-{slot}.json");
        string bmpPath = Path.Combine(dir, $"slot-{slot}.bmp");
        if (File.Exists(jsonPath)) File.Delete(jsonPath);
        if (File.Exists(bmpPath)) File.Delete(bmpPath);
    }
}
