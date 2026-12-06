using KingsValley1.Extraction.Gameplay;

namespace KingsValley1.Extraction.Tests;

public sealed class AttractDemoTests
{
    [Fact]
    public void InputReturnsTheOldKeyOnTheCallThatLoadsTheNextHold()
    {
        // Native ControlProtaDemo: the hold counts down; when it reaches 0 the duration is read and the pointer
        // advances, but that call still returns the old key. Duration FF ends the stream.
        var profile = new AttractDemoProfile([4, 3, 8, 2, 16, 0xFF], InitialHold: 2, Pyramid: 5, EntryDirection: 8);
        var input = new AttractDemoInput(profile);
        var keys = new List<int>();
        while (!input.Ended) keys.Add(input.Next());
        Assert.Equal(new[] { 4, 4, 8, 8, 8, 16, 16 }, keys);
        Assert.Equal(7, input.Calls);
        Assert.Equal(16, input.Next());
        Assert.True(input.Ended);
    }

    [Fact]
    public void ProfileIsReadFromTheSetDemoCode()
    {
        byte[] rom = new byte[0x8000];
        // ld hl,0805h ; ld (piramideDest),hl ; ld hl,4200h ; ld (keyPressDemo),hl ; ld a,8 ; ld (KeyHoldCntDemo),a
        byte[] code = [0x21, 0x05, 0x08, 0x22, 0x55, 0xE0, 0x21, 0x00, 0x42, 0x22, 0x57, 0xE0, 0x3E, 0x08, 0x32];
        code.CopyTo(rom, 0x100);
        byte[] keys = [0x08, 0x10, 0x04, 0xFF];
        keys.CopyTo(rom, 0x200);
        var profile = AttractDemoProfile.FromCartridge(rom);
        Assert.Equal((5, 8, 8), (profile.Pyramid, profile.EntryDirection, profile.InitialHold));
        Assert.Equal(keys, profile.Keys);
    }

    [Fact]
    public void DiskProfileAcceptsLaterPyramidsAndAZeroDurationThatHolds256Calls()
    {
        byte[] program = new byte[0x10000];
        // The disk's state 2: ld hl,0429h ; ld (D855h),hl ; ld hl,8E3Fh ; ld (D880h),hl ; ld a,0A8h ; ld (D882h),a
        byte[] code = [0x21, 0x29, 0x04, 0x22, 0x55, 0xD8, 0x21, 0x3F, 0x8E, 0x22, 0x80, 0xD8, 0x3E, 0xA8, 0x32];
        code.CopyTo(program, 0x8240);
        byte[] keys = [0x08, 0x00, 0x04, 0xFF];
        keys.CopyTo(program, 0x8E3F);
        var profile = AttractDemoProfile.FromDisk(program);
        Assert.Equal((41, 4, 0xA8), (profile.Pyramid, profile.EntryDirection, profile.InitialHold));
        Assert.Throws<InvalidDataException>(() => AttractDemoProfile.FromCartridge(program));
        var input = new AttractDemoInput(profile);
        while (!input.Ended) input.Next();
        Assert.Equal(0xA8 + 256, input.Calls);
    }

    [Fact]
    public void ProfileRejectsACartridgeWithoutTheDemo()
    {
        byte[] rom = new byte[0x8000];
        // The signature is present but points at an unterminated stream with an invalid key.
        byte[] code = [0x21, 0x05, 0x08, 0x22, 0x55, 0xE0, 0x21, 0x00, 0x42, 0x22, 0x57, 0xE0, 0x3E, 0x08, 0x32];
        code.CopyTo(rom, 0x100);
        rom[0x200] = 0xC0; rom[0x201] = 0x10;
        Assert.Throws<InvalidDataException>(() => AttractDemoProfile.FromCartridge(rom));
        Assert.Throws<InvalidDataException>(() => AttractDemoProfile.FromCartridge(new byte[0x8000]));
    }
}
