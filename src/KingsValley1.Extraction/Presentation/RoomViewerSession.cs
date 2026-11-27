using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Extraction.Presentation;

public sealed class RoomViewerSession
{
    private readonly NativeStageInventory _inventory;
    private readonly IReadOnlyDictionary<int, byte> _tiles;
    private readonly VerifiedCaptureFiles _capture;
    private readonly HashSet<int> _hidden = [];
    private NativeRoomAssembly _assembly;
    public int Pyramid { get; private set; }
    public int Room { get; private set; }
    public int RoomCount => _inventory.Stages[Pyramid].Width / 32;
    public int HiddenCount => _hidden.Count;
    public bool ShowActorEvidence { get; set; }
    public bool CanShowActors => Pyramid == 0 && Room == 0;

    public RoomViewerSession(byte[] cartridge, string captures)
    {
        _inventory = NativeStageExtractor.Extract(cartridge);
        _tiles = NativeRoomRenderer.ReadTileTable(cartridge);
        _capture = VerifiedCaptureFiles.Open(captures, _inventory.SourceSha1);
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[0], initializeKnives: true);
    }
    public void ChangePyramid(int delta)
    {
        Pyramid = (Pyramid + delta % 15 + 15) % 15; Room = 0; _hidden.Clear();
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[Pyramid], initializeKnives: true);
    }
    public void ChangeRoom(int delta) => Room = (Room + delta % RoomCount + RoomCount) % RoomCount;
    public void RestoreItems() => _hidden.Clear();
    public void HideNextItem()
    {
        var objects = _inventory.Stages[Pyramid].Objects;
        for (int i = 0; i < objects.Length; i++)
            if (objects[i].Position.Room == Room && objects[i].Kind is "gem" or "knife" or "pickaxe" && !_hidden.Contains(i))
            { _hidden.Add(i); return; }
    }
    public byte[] BackgroundIndices()
    {
        string stem = $"pyramid-{Pyramid+1:D2}-room-{Room:D2}";
        byte[] vram = _capture.Read(stem + ".vram.bin"), regs = _capture.Read(stem + ".registers.bin");
        return Tms9918.DecodeScreen2(NativeRoomRenderer.BuildVram(vram, regs, _assembly.Compose(_hidden), Room, _tiles), regs, true);
    }
    public byte[] ActorIndices() => _capture.Read("first-room-native-sprites.indices.bin");

    public byte[] GuideIndices(int page)
    {
        byte[] vram = _capture.Read("pyramid-01-room-00.vram.bin");
        byte[] regs = _capture.Read("pyramid-01-room-00.registers.bin");
        int names = (regs[2] & 15) << 10;
        Array.Clear(vram, names, 768);
        string[][] pages =
        [
            ["KINGS VALLEY EDITION GUIDE", "", "ORIGINAL CARTRIDGE", "KONAMI RC727   1985", "", "15 ORIGINAL PYRAMIDS", "16 KB MSX CARTRIDGE", "", "THE ORIGINAL IS COMPLETE", "IT WAS RELEASED WITH 15", "NO NATIVE LEVEL EDITOR", "", "REMAKE STATUS", "ROOM VIEWER AVAILABLE", "GAMEPLAY IN DEVELOPMENT", "", "SUPPLY A RAW ROM FILE", "SEE README FOR EXACT HASHES", "", "F1 NEXT PAGE   ESC RETURN"],
            ["EXPANDED DISK EDITION", "", "KONAMI GAME COLLECTION VOL 1", "1988   DISK 2 OF 2", "", "60 PYRAMIDS AND LEVEL EDITOR", "ALSO CALLED KINGS VALLEY PLUS", "", "THIS IS A DSK DISK IMAGE", "NOT THE 15 STAGE CARTRIDGE", "", "REMAKE STATUS", "DISK FILES IDENTIFIED", "DISK PLAY NOT SUPPORTED YET", "", "SCC IS AN AUDIO LABEL", "NOT A DIFFERENT GRAPHICS MODE", "SEE README FOR EXACT HASHES", "", "F1 CLOSE       ESC RETURN"]
        ];
        var lines = pages[page % pages.Length];
        for (int y = 0; y < lines.Length; y++)
            for (int x = 0; x < Math.Min(30, lines[y].Length); x++)
                vram[names + (y+1)*32+x+1] = (byte)(lines[y][x]-32);
        return Tms9918.DecodeScreen2(vram, regs, true);
    }
}
