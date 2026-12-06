namespace KingsValley1.Extraction.Gameplay;

/// <summary>
/// The attract demo, read from the user's cartridge or disk program. Native <c>SetDemo</c> starts pyramid
/// <see cref="Pyramid"/> through the door of <see cref="EntryDirection"/> and plays the recorded controls at
/// <c>DemoKeyData</c> instead of the keyboard.
/// </summary>
/// <param name="Keys">The recorded stream: key bits followed by the duration of the next key, ending with duration <c>FF</c>.</param>
/// <param name="InitialHold">Calls the first key is held (<c>KeyHoldCntDemo</c>).</param>
public sealed record AttractDemoProfile(byte[] Keys, int InitialHold, int Pyramid, int EntryDirection)
{
    // ld hl,DDPP ; ld (piramideDest),hl ; ld hl,DemoKeyData ; ld (keyPressDemo),hl ; ld a,n ; ld (KeyHoldCntDemo),a
    private static readonly int?[] Signature = [0x21, null, null, 0x22, null, null, 0x21, null, null, 0x22, null, null, 0x3E, null, 0x32];
    private const int MaxKeys = 512;

    public static AttractDemoProfile FromCartridge(byte[] rom) => Find(rom, 0x4000, maxPyramid: 15, disk: false);

    /// <summary>
    /// The 1988 disk's own demo: its state 2 ($8230) uses the same <c>SetDemo</c> code and its <c>ControlProtaDemo</c>
    /// ($8817) the same stream format. The disk's stream also holds a duration of 0, which the hold counter reads as 256.
    /// </summary>
    public static AttractDemoProfile FromDisk(byte[] program) => Find(program, 0, maxPyramid: 60, disk: true);

    private static AttractDemoProfile Find(byte[] image, int baseAddress, int maxPyramid, bool disk)
    {
        for (int i = 0; i + Signature.Length <= image.Length; i++)
        {
            if (!Signature.Select((b, k) => b == null || image[i + k] == b).All(x => x)) continue;
            int pyramid = image[i + 1], direction = image[i + 2];
            int data = image[i + 7] | image[i + 8] << 8;
            int hold = image[i + 13];
            if (pyramid < 1 || pyramid > maxPyramid || direction is not (1 or 2 or 4 or 8) || hold == 0) continue;
            int offset = data - baseAddress;
            if (offset < 0 || offset >= image.Length) continue;
            // Pairs of (key, duration of the next key); duration FF ends the demo.
            var keys = new List<byte>();
            for (int k = offset; k + 1 < image.Length && keys.Count < MaxKeys; k += 2)
            {
                keys.Add(image[k]); keys.Add(image[k + 1]);
                if (image[k + 1] == 0xFF) return new AttractDemoProfile(keys.ToArray(), hold, pyramid, direction);
                if ((image[k + 1] == 0 && !disk) || (image[k] & 0xC0) != 0) break;
            }
        }
        throw new InvalidDataException("The native demo controls (SetDemo) were not found.");
    }
}

/// <summary>Native <c>ControlProtaDemo</c>: returns the recorded keys for one gameplay call.</summary>
public sealed class AttractDemoInput(AttractDemoProfile profile)
{
    private int _hold = profile.InitialHold, _pointer;

    /// <summary>The stream reached its end marker; the original clears <c>flagVivo</c> and leaves the demo.</summary>
    public bool Ended { get; private set; }
    public int Calls { get; private set; }

    public int Next()
    {
        Calls++;
        int keys = profile.Keys[_pointer];
        if (Ended) return keys;
        _hold = (_hold - 1) & 255;
        if (_hold != 0) return keys;
        int duration = profile.Keys[_pointer + 1];
        if (duration == 0xFF) { Ended = true; return keys; }
        _hold = duration;
        _pointer += 2;
        return keys;
    }
}
