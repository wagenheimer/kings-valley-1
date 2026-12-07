using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Extraction.Presentation;

public sealed record SessionSaveState(
    string SourceSha1,
    int Pyramid,
    int Room,
    int Score,
    int HighScore,
    int Reserves,
    int WorldTick,
    int AnimationTick,
    int AttemptX,
    int AttemptY,
    int[] CompletedPyramids,
    int PlayerX,
    int PlayerY,
    int PlayerFraction,
    int PlayerStatus,
    int PlayerFacing,
    int PlayerFrame,
    HeldTool Held,
    int GemsCollected,
    int[] RemovedItems,
    int[][] Map,
    SessionDetailSnapshot? Detail = null,
    int Loop = 0,
    int? AttemptDoor = null);

/// <summary>Everything else that moves during play, so a restored session steps on exactly like the original.
/// Optional: saves written before it existed restore the basic fields only.</summary>
public sealed record SessionDetailSnapshot(
    int PlayerJumpControl,
    bool StageClearSoundPlayed,
    bool GameComplete,
    PlayerSnapshot Player,
    ItemsSnapshot Items,
    MummySnapshot[] Mummies,
    ThrownKnifeSnapshot[] Knives,
    ExitDoorSnapshot[] Exits,
    int? ActiveExit,
    ExitTransitSnapshot? Transit,
    WorldMapSnapshot? WorldMap,
    TrapWallSnapshot[] TrapWalls,
    RotatingDoorSnapshot[] RotatingDoors,
    LifeSnapshot Life,
    ExtraLifeSnapshot ExtraLife,
    int? EndingCalls = null);

public sealed record ThrownKnifeSnapshot(int ObjectIndex, KnifeFlightSnapshot Flight);

public sealed class RoomViewerSession
{
    private NativeStageInventory _inventory;
    private readonly NativeStageInventory _originalInventory;
    private readonly MotionProfile _motion;
    private readonly PickupRules _pickupRules;
    private readonly PickaxeProfile _pickaxe;
    private readonly KnifeProfile _knife;
    private readonly MummyProfile _mummy;
    private readonly DeathProfile _death;
    private readonly Queue<int> _sounds = new();
    public int[] DrainSounds()
    {
        int[] sounds = _sounds.ToArray(); _sounds.Clear(); return sounds;
    }
    private readonly WorldMapProfile? _worldMapProfile;
    public bool IsExpanded {get;}
    public int PyramidCount=>_inventory.Stages.Length;
    public string EditionName=>IsExpanded?"Expanded disk / 60 pyramids":"Original cartridge / 15 pyramids";
    private readonly WorldMapPresentation? _mapPresentation;
    private readonly byte[]? _konamiVram, _konamiRegs, _titleVram, _titleRegs;
    private WorldMapSequence? _worldMap;
    private readonly EndingPresentation? _endingPresentation;
    private EndingSequence? _ending;
    /// <summary>The native ending after the GOAL map (cartridge only), while it plays.</summary>
    public EndingSequence? Ending=>_ending;
    public bool EndingAvailable=>_endingPresentation!=null;
    /// <summary>Times the campaign was finished (native numFinishGame): each loop raises mummy types and the PYRAMID number.</summary>
    public int Loop {get;private set;}
    private AttractDemoInput? _demo;
    /// <summary>The title's attract demo is playing (recorded native controls instead of the player).</summary>
    public bool DemoActive=>_demo!=null;
    /// <summary>The demo reached the point where the original returns to the KONAMI logo.</summary>
    public bool DemoFinished {get;private set;}
    public WorldMapSequence? MapSequence=>_worldMap;
    public bool MapAvailable=>_mapPresentation!=null;
    public bool HasKonamiLogo=>_konamiVram!=null && _konamiRegs!=null;
    public bool HasTitleScreen=>_titleVram!=null && _titleRegs!=null;
    public bool GameComplete {get;private set;}
    public IEnumerable<int> MapPatterns=>_worldMapProfile==null?Enumerable.Empty<int>():_worldMapProfile.OutgoingPatterns.Concat(_worldMapProfile.IncomingPatterns).Append(_worldMapProfile.OutlinePattern).Concat(_worldMapProfile.PageMarkers?.Select(m=>m.Pattern)??[]).Select(b=>(int)b).Distinct();
    public IEnumerable<int> MapColors=>_worldMapProfile==null?Enumerable.Empty<int>():_worldMapProfile.Colors.Concat(_worldMapProfile.PageMarkers?.Select(m=>m.Color)??[]).Select(b=>(int)b).Distinct();
    public MapMarker? MapOutline=>_worldMap?.MapVisible==true && _worldMap.ActorsVisible?_worldMap.Outline:null;
    public MapMarker? MapArrow=>_worldMap?.MapVisible==true && _worldMap.ActorsVisible?_worldMap.Arrow:null;
    public MapMarker? MapPageMarker=>_worldMap?.MapVisible==true && _worldMap.ActorsVisible?_worldMap.PageMarker:null;
    private readonly ExitDoorProfile _exitProfile;
    private readonly List<ExitDoor> _exits=[];
    private readonly HashSet<int> _completedPyramids=[];
    private ExitTransit? _doorTransit;
    private ExitDoor? _activeExit;
    public IReadOnlyList<ExitDoor> Exits=>_exits;
    public int CompletedPyramidCount=>_completedPyramids.Count;
    /// <summary>The live map of the attempt (items taken, knives placed); null outside the player lab.</summary>
    public IReadOnlyList<int[]>? LiveMap=>_items?.Map;
    public bool DoorTransitionActive=>_doorTransit!=null || _worldMap!=null;
    public bool RoomActorsVisible=>(_life?.ActorsVisible??true) && _worldMap==null && _ending==null && _scroll==null;
    private (int Direction,int Counter,int FromRoom)? _scroll;
    /// <summary>The cartridge screen is scrolling between rooms (native game state 9); sprites are hidden.</summary>
    public bool Scrolling=>_scroll!=null;
    /// <summary>
    /// Frames the original needs for the last step. Each scroll call redraws the whole view, which does not fit
    /// one frame: in MiniMsx every drawing call takes three frames (1, 3 x 8 = 25 frames for the scroll).
    /// </summary>
    public int LastStepFrames=>_scroll is { } scroll && scroll.Counter<0x20 ? 3 : 1;
    /// <summary>
    /// The first map column on screen. Native <c>tickScroll</c> moves the view four columns per call:
    /// leaving right, from the room's start towards the next room; leaving left, from the previous room's end.
    /// </summary>
    public int ViewColumn=>_scroll is { } s ? (s.Direction==2 ? s.FromRoom*32+32-s.Counter : (s.FromRoom-1)*32+s.Counter) : Room*32;
    public bool PlayerVisible=>RoomActorsVisible && _worldMap==null && (_doorTransit?.Visible??true);
    public bool ShowMummies=>RoomActorsVisible && _doorTransit==null && _worldMap==null;
    public NativePosition? FrontDoorPosition=>_worldMap==null && _doorTransit?.Walking==true?_activeExit?.Door.Position:null;
    private readonly NativeRoomAnimation _animation;
    private int _animationTick;
    private readonly ExtraLifeRules _extraLife = new();
    private PlayerLifeCycle? _life;
    private bool _stageClearSoundPlayed;
    private int _attemptX,_attemptY;
    /// <summary>The door slot the attempt entered through; the original replays that entry after a lost life.</summary>
    private int? _attemptDoor;
    public PlayerLifeState LifeState=>_life?.State??PlayerLifeState.Alive;
    public int Reserves=>_life?.Reserves??(_death.InitialLives-1);
    public int WipeColumns=>_life?.WipeColumns??0;
    private readonly List<MummyActor> _mummies = [];
    private readonly List<RotatingDoorAction> _rotatingDoors=[];
    private readonly List<TrapWallAction> _trapWalls=[];
    public IReadOnlyList<TrapWallAction> TrapWalls=>_trapWalls;
    private readonly RotatingDoorProfile _rotatingDoorProfile;
    private int _worldTick=-1, _playerJumpControl;
    public int WorldTick=>_worldTick;
    public string SourceSha1 => _inventory.SourceSha1;
    /// <summary>The disk, the first cartridge program (revision bbbb) or the corrected one each have their own MurosTrampa.</summary>
    private TrapWallRules TrapRules => IsExpanded ? TrapWallRules.ExpandedDisk
        : string.Equals(_originalInventory.SourceSha1, "bbbb29b2b4e627e874107faed8445843380b0414", StringComparison.OrdinalIgnoreCase) ? TrapWallRules.CartridgeFirst
        : TrapWallRules.CartridgeRevised;
    public IReadOnlyList<MummyActor> Mummies=>_mummies;
    public IEnumerable<(int Pattern,int Color)> MummyPoses=>_mummy.Types.Select(t=>(int)(t&15)).Distinct().SelectMany(color=>_mummy.Frames.SelectMany(pattern=>new[] { ((int)pattern,color),((pattern+96)&255,color) })).Distinct();
    private readonly List<(int ObjectIndex, KnifeFlight Flight)> _knives = [];
    public IEnumerable<KnifeFlight> Knives => _knives.Select(k => k.Flight);
    private readonly Dictionary<HeldTool, byte[]> _poseBanks = [];
    private ItemCollection? _items;
    private readonly Dictionary<object, int[][]> _beforeKnives = new(ReferenceEqualityComparer.Instance);
    public HeldTool Held => _items?.Held ?? HeldTool.None;
    public int Score => _items?.Score ?? 0;
    public int HighScore { get; private set; }
    public int GemsCollected => _items?.GemsCollected ?? 0;
    public int TotalGems => _items?.TotalGems ?? 0;
    public PlayerMotion? Player { get; private set; }
    private readonly IReadOnlyDictionary<int, byte> _tiles;
    private readonly VerifiedCaptureFiles _capture;
    private readonly HashSet<int> _hidden = [];
    private NativeRoomAssembly _assembly;
    public int Pyramid { get; private set; }
    public int Room { get; private set; }
    public int RoomCount => _inventory.Stages[Pyramid].Width / 32;
    public int HiddenCount => _hidden.Count;
    public bool ShowActorEvidence { get; set; }
    /// <summary>Tooling only (route planning): touching a mummy does not cost a life.</summary>
    public bool IgnoreMummyContact { get; set; }
    public bool CanShowActors => Pyramid == 0 && Room == 0;

    public RoomViewerSession(byte[] cartridge, string captures)
    {
        IsExpanded=ExpandedDisk.Matches(cartridge);
        var disk=IsExpanded?new ExpandedProfiles(ExpandedDisk.Open(cartridge)):null;
        _inventory = _originalInventory = disk?.Inventory??NativeStageExtractor.Extract(cartridge);
        _rotatingDoorProfile=IsExpanded?RotatingDoorProfile.FromProgram(ExpandedDisk.Open(cartridge).Program):RotatingDoorProfile.FromCartridge(cartridge);
        _motion = disk?.Motion??MotionProfile.FromCartridge(cartridge);
        _pickupRules = disk?.Pickup??PickupRules.FromCartridge(cartridge);
        _pickaxe = disk?.Pickaxe??PickaxeProfile.FromCartridge(cartridge);
        _knife = disk?.Knife??KnifeProfile.FromCartridge(cartridge);
        _mummy = disk?.Mummy??MummyProfile.FromCartridge(cartridge);
        _death = disk?.Death??DeathProfile.FromCartridge(cartridge);
        _animation = disk?.Animation??NativeRoomAnimation.FromCartridge(cartridge);
        _exitProfile=disk?.Exit??ExitDoorProfile.FromCartridge(cartridge);
        _worldMapProfile=IsExpanded?disk!.WorldMap:WorldMapProfile.FromCartridge(cartridge);
        string presentation=Path.GetFullPath(Path.Combine(captures,"..","Presentation"));
        if(File.Exists(Path.Combine(presentation,"world-map-audit.json"))) _mapPresentation=WorldMapPresentation.Load(presentation,_inventory.SourceSha1);
        if(EndingPresentation.Exists(presentation)) _endingPresentation=EndingPresentation.Load(presentation,_inventory.SourceSha1);
        AttractDemo=IsExpanded?AttractDemoProfile.FromDisk(ExpandedDisk.Open(cartridge).Program):AttractDemoProfile.FromCartridge(cartridge);
        if(!IsExpanded && new[]{"title-intro","title-start","title-demo"}.All(stem=>NativeFrameStream.Exists(presentation,stem)))
        {
            TitleIntro=NativeFrameStream.Load(presentation,"title-intro",_inventory.SourceSha1);
            TitleStart=NativeFrameStream.Load(presentation,"title-start",_inventory.SourceSha1);
            TitleDemo=NativeFrameStream.Load(presentation,"title-demo",_inventory.SourceSha1);
        }
        if(File.Exists(Path.Combine(presentation,"konami-logo.vram.bin")) && File.Exists(Path.Combine(presentation,"konami-logo.registers.bin")))
        { _konamiVram=File.ReadAllBytes(Path.Combine(presentation,"konami-logo.vram.bin")); _konamiRegs=File.ReadAllBytes(Path.Combine(presentation,"konami-logo.registers.bin")); }
        if(File.Exists(Path.Combine(presentation,"title.vram.bin")) && File.Exists(Path.Combine(presentation,"title.registers.bin")))
        { _titleVram=File.ReadAllBytes(Path.Combine(presentation,"title.vram.bin")); _titleRegs=File.ReadAllBytes(Path.Combine(presentation,"title.registers.bin")); }
        foreach (HeldTool held in new[] { HeldTool.None, HeldTool.Knife, HeldTool.Pickaxe }) _poseBanks.Add(held, disk?.PlayerPatterns(held)??NativePlayerPatterns.FromCartridge(cartridge, held));
        _tiles = disk?.Tiles??NativeRoomRenderer.ReadTileTable(cartridge);
        _capture = VerifiedCaptureFiles.Open(captures, _inventory.SourceSha1);
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[0], initializeKnives: true);
    }
    public NativeStage OriginalStage(int pyramid) => _originalInventory.Stages[pyramid];
    public bool UsesCustomStage => !ReferenceEquals(_inventory, _originalInventory);
    /// <summary>Tile IDs the edition's terrain uses, for the editor palette.</summary>
    public IReadOnlyList<int> TerrainTiles => _originalInventory.Stages.SelectMany(s => s.Terrain.SelectMany(row => row)).Distinct().Order().ToArray();
    public IReadOnlySet<int> DrawableTiles => _tiles.Keys.ToHashSet();
    public int MaxMummies => _originalInventory.Stages.Max(s => s.Objects.Count(o => o.Kind == "mummy"));
    public (int Pattern, int Color) MummyEditorPose(int type) => (_mummy.Frames[0], _mummy.Types[Math.Clamp(type, 0, _mummy.Types.Length - 1)] & 15);

    /// <summary>Plays a custom stage in place of one pyramid until <see cref="RestoreOriginalStages"/>.</summary>
    public void UseCustomStage(int pyramid, NativeStage stage)
    {
        if (pyramid < 0 || pyramid >= PyramidCount) throw new ArgumentOutOfRangeException(nameof(pyramid));
        if (stage.Width is not (32 or 64 or 96)) throw new InvalidDataException("A custom stage holds one to three rooms.");
        NativeRoomAssembler.Assemble(stage, initializeKnives: true);
        var stages = _originalInventory.Stages.ToArray();
        stages[pyramid] = stage;
        _inventory = _originalInventory with { Stages = stages };
        if (Pyramid == pyramid) _assembly = NativeRoomAssembler.Assemble(stage, initializeKnives: true);
    }

    /// <summary>
    /// The verified capture that supplies a room's patterns and colours. A custom stage may have more rooms than
    /// its template pyramid; extra rooms reuse the template's last captured room.
    /// </summary>
    private string CaptureStem(int pyramid, int room)
    {
        int template = _captureTemplates?[pyramid] ?? pyramid;
        return $"pyramid-{template+1:D2}-room-{Math.Clamp(room, 0, _originalInventory.Stages[template].Width / 32 - 1):D2}";
    }

    private int[]? _captureTemplates;
    private bool _customLevel;
    public MotionProfile Motion => _motion;
    public PickupRules Pickup => _pickupRules;

    /// <summary>
    /// Plays a custom level as pyramid 1, drawn with its template pyramid's graphics, until
    /// <see cref="RestoreOriginalStages"/>. Leaving it through any door shows the ending.
    /// </summary>
    public void UseCustomLevel(NativeStage stage, int templatePyramid)
    {
        _beforeKnives.Clear();
        if (templatePyramid < 0 || templatePyramid >= PyramidCount) throw new InvalidDataException("The level uses a missing template pyramid.");
        if (stage.Width is not (32 or 64 or 96)) throw new InvalidDataException("A level holds one to three rooms.");
        NativeRoomAssembler.Assemble(stage, initializeKnives: true);
        var stages = _originalInventory.Stages.ToArray();
        var templates = Enumerable.Range(0, PyramidCount).ToArray();
        stages[0] = stage;
        templates[0] = templatePyramid;
        _inventory = _originalInventory with { Stages = stages };
        _captureTemplates = templates;
        _customLevel = true;
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[Pyramid], initializeKnives: true);
    }

    /// <summary>The bottom line shows the template's pyramid number; a custom level shows its own.</summary>
    private static void PatchPyramidNumber(byte[] vram, byte[] regs, int shown, int actual)
    {
        int row = ((regs[2] & 15) << 10) + 23 * 32;
        byte tens = (byte)(shown / 10 % 10 + 16), ones = (byte)(shown % 10 + 16);
        for (int x = 31; x > 0; x--)
            if (vram[row + x - 1] == tens && vram[row + x] == ones)
            {
                vram[row + x - 1] = (byte)(actual / 10 % 10 + 16);
                vram[row + x] = (byte)(actual % 10 + 16);
                return;
            }
    }


    public void RestoreOriginalStages()
    {
        _beforeKnives.Clear();
        _inventory = _originalInventory;
        _captureTemplates = null;
        _customLevel = false;
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[Pyramid], initializeKnives: true);
    }

    /// <summary>Renders any stage with a template pyramid's native room graphics, without HUD or actors.</summary>
    public byte[] StagePreviewIndices(NativeStage stage, int templatePyramid, int room)
    {
        string stem = CaptureStem(templatePyramid, room);
        byte[] vram = _capture.Read(stem + ".vram.bin"), regs = _capture.Read(stem + ".registers.bin");
        var map = NativeRoomAssembler.Assemble(stage, initializeKnives: true).Compose();
        return Tms9918.DecodeScreen2(NativeRoomRenderer.BuildVram(vram, regs, map, room, _tiles), regs, true);
    }

    /// <summary>
    /// A picture of the first object of <paramref name="kind"/> in the edition's own pyramids, cropped from the room it
    /// sits in, for the help screen: <c>width</c> x <c>height</c> palette indices starting <c>dx</c>,<c>dy</c> from the
    /// object's position. Null when no pyramid holds one.
    /// </summary>
    public byte[]? ObjectPictureIndices(string kind, int width, int height, int dx = 0, int dy = 0, int skip = 0)
    {
        for (int pyramid = 0; pyramid < _originalInventory.Stages.Length; pyramid++)
        {
            var stage = _originalInventory.Stages[pyramid];
            foreach (var item in stage.Objects.Where(o => o.Kind == kind))
            {
                if (skip-- > 0) continue;
                byte[] screen = StagePreviewIndices(stage, pyramid, item.Position.Room);
                var picture = new byte[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int sx = item.Position.X + dx + x, sy = item.Position.Y + dy + y;
                        if (sx is >= 0 and < 256 && sy is >= 0 and < 192) picture[y * width + x] = screen[sy * 256 + sx];
                    }
                return picture;
            }
        }
        return null;
    }

    /// <summary>
    /// The 5 x 3 map tiles of an exit door, row by row: frame 0 is the closed door that appears when every gem is
    /// taken, frame 2 the open door Vick walks in and out of.
    /// </summary>
    public IReadOnlyList<byte> ExitDoorTiles(int frame) => _exitProfile.Frames[Math.Clamp(frame, 0, _exitProfile.Frames.Length - 1)];

    /// <summary>One 8x8 map tile drawn with a template pyramid's patterns and colours.</summary>
    public byte[] TileIndices(int templatePyramid, int mapId)
    {
        string stem = $"pyramid-{templatePyramid+1:D2}-room-00";
        byte[] vram = _capture.Read(stem + ".vram.bin"), regs = _capture.Read(stem + ".registers.bin");
        var map = Enumerable.Range(0, NativeRoomAssembler.NativeRows).Select(_ => Enumerable.Repeat(mapId, NativeRoomAssembler.NativeStride).ToArray()).ToArray();
        byte[] screen = Tms9918.DecodeScreen2(NativeRoomRenderer.BuildVram(vram, regs, map, 0, _tiles), regs, true);
        var tile = new byte[64];
        for (int y = 0; y < 8; y++) Array.Copy(screen, (8 + y) * 256 + 8, tile, y * 8, 8);
        return tile;
    }
    public void ChangePyramid(int delta)
    {
        Pyramid = (Pyramid + delta % PyramidCount + PyramidCount) % PyramidCount; Room = 0; _scroll = null; _hidden.Clear(); Player = null; _items = null; _knives.Clear(); _mummies.Clear();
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
    private void WriteHud(byte[] vram,byte[] regs)
    {
        int names=(regs[2]&15)<<10;
        string lives=Reserves.ToString("D2"),score=Score.ToString("D6"),record=HighScore.ToString("D6");
        vram[names+29]=(byte)(lives[0]-'0'+16);vram[names+30]=(byte)(lives[1]-'0'+16);
        for(int i=0;i<6;i++){vram[names+7+i]=(byte)(score[i]-'0'+16);vram[names+17+i]=(byte)(record[i]-'0'+16);}
    }
    public byte[] KonamiLogoIndices()=>Tms9918.DecodeScreen2(_konamiVram!,_konamiRegs!,true);
    public byte[] TitleScreenIndices()=>Tms9918.DecodeScreen2(_titleVram!,_titleRegs!,true);
    public byte[] TitleCursorIndices()
    {
        byte[] vram=new byte[16384];
        _titleVram!.CopyTo(vram,0);
        int names=(_titleRegs![2]&15)<<10;
        Array.Clear(vram,names,768);
        vram[names]=0x6E; vram[names+1]=0x6F;
        byte[] full=Tms9918.DecodeScreen2(vram,_titleRegs,false);
        byte[] cursor=new byte[16*8];
        for(int y=0;y<8;y++) Array.Copy(full,y*256,cursor,y*16,16);
        return cursor;
    }
    public byte[] MapSpriteIndices(int pattern,int color)
    {
        var map=_mapPresentation??throw new InvalidDataException("Native map graphics are missing; run automatic cartridge setup.");
        var page=map.Page(_worldMap?.BackgroundPage??0);
        return Tms9918.DecodeSpriteRegion(page.Vram,page.Registers,[255,0,(byte)pattern,(byte)color],0,0,16,16);
    }
    public byte[] BackgroundIndices()
    {
        if(_ending!=null)
        {
            // The native frame already holds Vick and the text; only the HUD numbers are the player's own. Frames
            // without the HUD (the disk keeps the GOAL map, which has none, while its palace is drawn) stay as they are.
            byte[] endingVram=_ending.Vram.ToArray(),endingRegs=_ending.Registers;
            if(endingVram[((endingRegs[2]&15)<<10)+28]!=0) WriteHud(endingVram,endingRegs);
            if(LifeState==PlayerLifeState.Wiping)
            {
                int names=(endingRegs[2]&15)<<10;
                for(int row=0;row<24;row++) Array.Clear(endingVram,names+row*32,WipeColumns);
            }
            byte[] screen=Tms9918.DecodeScreen2(endingVram,endingRegs,true),sprites=Tms9918.DecodeSprites(endingVram,endingRegs);
            for(int i=0;i<screen.Length;i++) if(sprites[i]!=0) screen[i]=sprites[i];
            return screen;
        }
        if(_worldMap?.MapVisible==true)
        {
            var data=_mapPresentation??throw new InvalidDataException("Native map graphics are missing; run automatic cartridge setup.");
            var page=data.Page(_worldMap.BackgroundPage);
            byte[] bitmap=page.Vram.ToArray(),registers=page.Registers;
            WriteHud(bitmap,registers);
            // Disk pages keep the native PYRAMID-nn footer drawn by $85EC at stage start (D854 + 60 * D858).
            // The map routine $BBFC preserves that row, so it shows the pyramid just left; the capture holds 00.
            // Cartridge maps have no footer, so the search finds nothing there.
            PatchPyramidNumber(bitmap,registers,0,_worldMap.SourcePyramid);
            if(_worldMap.Phase==WorldMapPhase.WipeMap || (_worldMap.Complete && !_worldMap.IsGoal))
            {
                int start=(registers[2]&15)<<10;
                for(int row=0;row<24;row++)Array.Clear(bitmap,start+row*32,_worldMap.WipeColumns);
            }
            return Tms9918.DecodeScreen2(bitmap,registers,true);
        }
        string stem = CaptureStem(Pyramid, Room);
        byte[] vram = _capture.Read(stem + ".vram.bin"), regs = _capture.Read(stem + ".registers.bin");
        var map = Player != null && _items != null ? _items.Map : _assembly.Compose(_hidden);
        int first = Player != null ? ViewColumn : Room * 32;
        vram = NativeRoomRenderer.BuildVramAt(vram, regs, map, first, _tiles);
        if (_captureTemplates?[Pyramid] is int template && template != Pyramid) PatchPyramidNumber(vram, regs, template + 1, Pyramid + 1);
        // Native drawPyramidNumber prints numFinishGame * 15 + pyramid. Every cartridge room capture is taken
        // with piramideActual still 1, so the captured bottom line always reads PYRAMID-01.
        else if (!IsExpanded && Math.Min(99, Loop * 15 + Pyramid + 1) is var shown && shown != 1)
            PatchPyramidNumber(vram, regs, 1, shown);
        if (Player != null)
        {
            int names = (regs[2] & 15) << 10;
            if (Player.Digging != null)
                foreach (var tile in Player.Digging.VisualTiles)
                    if (tile.Key.X - first is >= 0 and < 32 && tile.Key.Y is >= 1 and <= 22)
                        vram[names+tile.Key.Y*32+tile.Key.X-first] = tile.Value;
            foreach (var knife in Knives)
                foreach (var tile in knife.VisualTiles)
                    if (tile.Key.X - first is >= 0 and < 32 && tile.Key.Y is >= 1 and <= 22)
                        vram[names+tile.Key.Y*32+tile.Key.X-first] = tile.Value;
            WriteHud(vram,regs);
        }
        if(Player!=null && _life!=null)
        {
            int names=(regs[2]&15)<<10;
            if(LifeState==PlayerLifeState.Wiping)
                for(int row=0;row<24;row++) Array.Clear(vram,names+row*32,WipeColumns);
            else if(LifeState==PlayerLifeState.GameOver)
            {
                for(int row=9;row<14;row++) Array.Clear(vram,names+row*32+9,12);
                _death.GameOverTiles.CopyTo(vram,names+11*32+11);
            }
        }
        if(_worldMap!=null && !_worldMap.MapVisible)
        {
            int start=(regs[2]&15)<<10;
            for(int row=0;row<24;row++)Array.Clear(vram,start+row*32,_worldMap.WipeColumns);
        }
        if(Player!=null)foreach(var door in _rotatingDoors)foreach(var tile in door.VisualTiles)if(tile.Key.X-first is >= 0 and < 32)vram[((regs[2]&15)<<10)+tile.Key.Y*32+tile.Key.X-first]=tile.Value;
        if (Player != null) _animation.Apply(vram, regs, _animationTick);
        return Tms9918.DecodeScreen2(vram, regs, true);
    }
    /// <summary>The name-table rows 1 to 22 of the map view on screen (the audit compares them with native VRAM).</summary>
    public byte[] ViewNameRows(int? firstColumn = null)
    {
        string stem = CaptureStem(Pyramid, Room);
        byte[] vram = _capture.Read(stem + ".vram.bin"), regs = _capture.Read(stem + ".registers.bin");
        var map = Player != null && _items != null ? _items.Map : _assembly.Compose(_hidden);
        int names = (regs[2] & 15) << 10;
        return NativeRoomRenderer.BuildVramAt(vram, regs, map, firstColumn ?? (Player != null ? ViewColumn : Room * 32), _tiles)[(names + 32)..(names + 23 * 32)];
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
            ["EXPANDED DISK EDITION", "", "KONAMI GAME COLLECTION VOL 1", "1988   DISK 2 OF 2", "", "60 PYRAMIDS AND LEVEL EDITOR", "ALSO CALLED KINGS VALLEY PLUS", "", "THIS IS A DSK DISK IMAGE", "NOT THE 15 STAGE CARTRIDGE", "", "REMAKE STATUS", "60 LEVELS EXTRACTED", "MANAGED GAMEPLAY AVAILABLE", "", "SCC IS AN AUDIO LABEL", "NOT A DIFFERENT GRAPHICS MODE", "SEE README FOR EXACT HASHES", "", "F1 CLOSE       ESC RETURN"]
        ];
        var lines = pages[page % pages.Length];
        for (int y = 0; y < lines.Length; y++)
            for (int x = 0; x < Math.Min(30, lines[y].Length); x++)
                vram[names + (y+1)*32+x+1] = (byte)(lines[y][x]-32);
        return Tms9918.DecodeScreen2(vram, regs, true);
    }

    private PlayerMotion CreatePlayer(int x, int y)
    {
        var player = new PlayerMotion(_items!.Map,_motion,x,y,_pickaxe,_knife,allowRotatingDoors:true);
        player.SoundRequested += _sounds.Enqueue;
        player.RotatingDoorRequested+=(px,py,facing)=>{foreach(var door in _rotatingDoors)if(door.Request(px,py,facing))break;};
        return player;
    }
    /// <param name="startAt">When set, the player starts standing there (room, and the sprite's top-left in room
    /// pixels) instead of at the entry door; losing a life restarts there too. The level editor tests from the cursor.</param>
    /// <param name="entryTimer">The native game timer when the start wipe ends, if known (the title presentation
    /// tracks it). The entry stairs move on the timer's phase, so it decides how long the entry takes.</param>
    public void StartPlayerLab(int pyramid=0, bool enterThroughDoor=false, (int Room,int X,int Y)? startAt=null, int? entryTimer=null)
    {
        if(pyramid<0 || pyramid>=PyramidCount)throw new ArgumentOutOfRangeException(nameof(pyramid));
        ChangePyramid(pyramid-Pyramid);
        _completedPyramids.Clear(); GameComplete=false; _ending=null; Loop=0; _demo=null; DemoFinished=false;
        _life=new PlayerLifeCycle(_death); _extraLife.Reset();
        byte[] sat = _capture.Read("first-room-native-sat.bin");
        InitializeItems();
        if(startAt is {} start)
        {
            // The play map is 96 cells wide: at most three rooms of 32.
            if(start.Room<0 || start.Room*32>=_items!.Map[0].Length) throw new ArgumentOutOfRangeException(nameof(startAt));
            Room=start.Room; _attemptX=start.Room*256+Math.Clamp(start.X,0,240); _attemptY=Math.Clamp(start.Y,8,160); _attemptDoor=null;
            Player=CreatePlayer(_attemptX,_attemptY);
            return;
        }
        if(enterThroughDoor && _exits.Count>0)
        {
            // Native StartGame begins with InitStage, which leaves Vick 16 calls in the door before the stairs.
            if(entryTimer is int timer) _worldTick=(timer+1)&255;
            EnterThroughDoor(_exits[0].Door.Slot,delay:IsExpanded?0:15);
            return;
        }
        PlaceAtStageStart(sat);
    }
    /// <summary>The cartridge's native boot presentation (KONAMI logo to title); null on the disk or an older cache.</summary>
    public NativeFrameStream? TitleIntro { get; }
    /// <summary>The cartridge's native game start (PLAY START and the wipe); null on the disk or an older cache.</summary>
    public NativeFrameStream? TitleStart { get; }
    /// <summary>The cartridge's native demo start (the idle menu, SetDemo and the wipe of the title).</summary>
    public NativeFrameStream? TitleDemo { get; }
    /// <summary>Decodes one frame of a title stream, sprites over the pattern layer.</summary>
    public byte[] StreamIndices(NativeFrameStream stream,int frame)
    {
        byte[] vram=stream.VramAt(frame),regs=stream.RegistersAt(frame);
        byte[] screen=Tms9918.DecodeScreen2(vram,regs,true),sprites=Tms9918.DecodeSprites(vram,regs);
        for(int i=0;i<screen.Length;i++) if(sprites[i]!=0) screen[i]=sprites[i];
        return screen;
    }
    /// <summary>The recorded title demo: the cartridge's, or the expanded disk's own (pyramid 41).</summary>
    public AttractDemoProfile? AttractDemo { get; }
    /// <summary>
    /// Native SetDemo: a new game in the demo's pyramid, entered through its door, with the recorded controls.
    /// The original only starts the in-game music when the player is in control, so the demo is silent apart
    /// from its effects.
    /// </summary>
    public void StartAttractDemo(AttractDemoProfile profile, int? entryTimer=null)
    {
        if(profile.Pyramid>PyramidCount) throw new InvalidDataException("The demo pyramid does not exist in this edition.");
        StartPlayerLab(profile.Pyramid-1);
        int slot=profile.EntryDirection switch {1=>0,2=>1,4=>2,8=>3,_=>throw new InvalidDataException("Invalid demo entry direction.")};
        if(entryTimer is int timer) _worldTick=(timer+1)&255;
        // Like its new game, the disk's InitStage has no 16-call wait in the door.
        EnterThroughDoor(slot,delay:IsExpanded?0:15);
        _demo=new AttractDemoInput(profile);
        _items!.ScoreLocked=true;
        _sounds.Clear();
    }
    private void PlaceAtStageStart(byte[] sat)
    {
        _attemptX=sat[17]; _attemptY=sat[16]+1; _attemptDoor=null;
        if(IsExpanded) {var entry=_inventory.Stages[Pyramid].Doors.First(d=>d.Exists).Position!;_attemptX=entry.Room*256+entry.X-7;_attemptY=entry.Y;}
        Room=_attemptX/256;
        Player = CreatePlayer(_attemptX, _attemptY);
    }
    public void EndPlayerLab() { GameOverFinished=false; _scroll=null; _worldMap=null; _ending=null; Loop=0; _demo=null; DemoFinished=false; GameComplete=false; _doorTransit=null; _activeExit=null; _sounds.Clear(); _sounds.Enqueue(0); Player = null; _items = null; _life=null; _knives.Clear(); _mummies.Clear(); }
    /// <summary>Input bit for the F2 key, which the original reads at the end of each play call to lose a life.</summary>
    public const int SuicideKey = 0x40;
    // Native Game Over: waitCounter B8h, lowered every other call, then the KONAMI logo (or the menu with a key held).
    private const int GameOverWait = 0xB8;
    private int _gameOverWait = GameOverWait;
    /// <summary>The cartridge's Game Over wait has ended: the original returns to the KONAMI logo, or to the menu when a key is held.</summary>
    public bool GameOverFinished { get; private set; }
    public bool StepPlayer(int input)
    {
        if (Player == null || _items == null) return false;
        if(_life==null) throw new InvalidDataException("The player attempt has no life state.");
        if(LifeState!=PlayerLifeState.Alive)
        {
            int lifeVersion=_life.Version;
            // Native tickMuerto: in the demo, once the death music ends the game returns to the logo.
            if(_demo!=null && LifeState==PlayerLifeState.Wiping) { DemoFinished=true; return false; }
            if(LifeState!=PlayerLifeState.Wiping) _worldTick=(_worldTick+1)&255;
            if(_life.Step()) { if(_ending?.Complete==true) StartNextLoop(); else RestartAttempt(); return true; }
            if(_demo!=null && LifeState==PlayerLifeState.Wiping) { DemoFinished=true; return true; }
            if (LifeState == PlayerLifeState.GameOver && lifeVersion != _life.Version) { _sounds.Enqueue(26); _gameOverWait=GameOverWait; }
            // Native tickGameOver lowers its counter on every call with an odd timer; at zero the game leaves.
            else if (LifeState == PlayerLifeState.GameOver && !IsExpanded && (_worldTick&1)!=0 && _gameOverWait>0 && --_gameOverWait==0) GameOverFinished=true;
            return lifeVersion!=_life.Version;
        }
        if(GameComplete) return false;
        if(_ending!=null) return StepEnding();
        if(_worldMap!=null) return StepWorldMap();
        if(_doorTransit!=null) return StepDoorTransit();
        if(_scroll!=null) return StepScroll();
        if(StartScroll()) return true;
        if(_demo!=null)
        {
            // Native ControlProtaDemo replaces the controls; the call that reads the end marker still plays.
            if(_demo.Ended) { DemoFinished=true; return false; }
            input=_demo.Next();
        }
        int previousPhase = NativeRoomAnimation.PhaseAt(_animationTick);
        bool rotationChanged=false;
        int version = _items.Version;
        int diggingVersion = Player.Digging?.Version ?? 0;
        _worldTick=(_worldTick+1)&255;
        _animationTick = _worldTick;
        foreach(var mummy in _mummies)
        {
            int status = mummy.Status;
            mummy.Step(_worldTick,Player.X,Player.Y,Player.Status,playerJumpControl:_playerJumpControl);
            if (status == 4 && mummy.Status == 5) _sounds.Enqueue(7);
        }
        _items.BeginUpdate();
        if (!_stageClearSoundPlayed && _items.TotalGems>0 && _items.GemsCollected==_items.TotalGems)
        { _stageClearSoundPlayed=true; _sounds.Enqueue(20); _items.RemoveRotatingDoors(); _rotatingDoors.Clear(); }
        int previousStatus=Player.Status;
        Player.Step(input & 0x1F, _items.Held, _worldTick);
        if(previousStatus==0 && Player.Status==1) _playerJumpControl=input & 0x1F;
        else if(Player.Status==3) _playerJumpControl=Player.StairDirection;
        if (Player.KnifeReleased)
        {
            _sounds.Enqueue(6);
            int identity = _items.HeldKnifeIndex ?? throw new InvalidDataException("A thrown knife has no inventory identity.");
            _knives.Add((identity, new KnifeFlight(_items.Map, _knife, Player.X, Player.Y, Player.Fraction, Player.Facing, Player.Throwing!.FailedLaunch)));
            _knives.Sort((a,b) => a.ObjectIndex.CompareTo(b.ObjectIndex));
        }
        bool knifeChanged = false;
        for (int i = 0; i < _knives.Count; i++)
        {
            var knife = _knives[i]; int before = knife.Flight.Version;
            knife.Flight.Step(_worldTick,(x,y)=>
            {
                foreach(var mummy in _mummies)
                    if(mummy.TryKnifeHit(x,y)) { _items.AddScore(100); _sounds.Enqueue(8); return true; }
                return false;
            }); knifeChanged |= before != knife.Flight.Version;
            if (knife.Flight.Status == 1)
            {
                _items.ReturnKnife(knife.ObjectIndex, knife.Flight.X, knife.Flight.Y, knife.Flight.Backing);
                _knives.RemoveAt(i--);
            }
        }
        if (Player.ToolConsumed) _items.ConsumeHeldTool();
        _items.AfterMotion(Player.X & 255, Player.Y, Player.X/256);
        bool died=false;
        foreach(var wall in _trapWalls)
        {
            rotationChanged|=wall.Step(_worldTick,_items.Map,Player.X,Player.Y,Player.Status);
            if(wall.ResetTimer){_worldTick=0;_animationTick=0;}
            if(wall.KilledPlayer)died|=_life.TryDie();
        }
        foreach(var door in _rotatingDoors)rotationChanged|=door.Step(_worldTick,_items.Map);
        foreach(var mummy in died?Enumerable.Empty<MummyActor>():_mummies)
            if(!IgnoreMummyContact && _death.Contact.Touches(Player.X,Player.Y,Player.Status,mummy.X,mummy.Y,mummy.Status)) { died=_life.TryDie(); break; }
        if (_extraLife.ObserveScore(_items.Score)) { _life.AwardExtraLife(); _sounds.Enqueue(10); }
        if (died) _sounds.Enqueue(29);
        bool exitsChanged=false;
        if(!died)
            foreach(var exit in _exits)
            {
                bool changed=exit.Step(_worldTick,_items.GemsCollected==_items.TotalGems,Player.X&255,Player.Y,Player.X/256,Player.Status);
                if(changed) { exit.ApplyMap(_items.Map); _items.RefreshKnifeBackgrounds(); exitsChanged=true; }
                if(exit.TimerReset is int timer) _worldTick=timer;
                if(exit.Sound is int sound) _sounds.Enqueue(sound);
                if(exit.Entered)
                {
                    _activeExit=exit; _doorTransit=new ExitTransit(exit,Player.X,Player.Y,Player.Fraction);
                    break;
                }
            }
        // Native tickGame ends by reading F2: the player (never the demo) gives up the life with the death music.
        if(!died && _demo==null && (input & SuicideKey)!=0 && _life.TryDie()) { died=true; _sounds.Enqueue(29); }
        int room=Player.X/256;
        if(room>=0 && room<RoomCount && Room!=room) { Room=room; exitsChanged=true; }
        HighScore = Math.Max(HighScore, _items.Score);
        return rotationChanged || exitsChanged || previousPhase != NativeRoomAnimation.PhaseAt(_animationTick) || died || knifeChanged || version != _items.Version || diggingVersion != (Player.Digging?.Version ?? 0);
    }
    /// <summary>
    /// Native <c>chkScroll</c>, called in <c>tickGame</c> before anything moves: facing right at X <c>F4</c> or more,
    /// or facing left below X 2, the cartridge hides the sprites, starts the scroll (state 9) and leaves the
    /// rest of that call. The expanded disk runs its own copy ($979B) with the same rule.
    /// </summary>
    private bool StartScroll()
    {
        if(Player==null) return false;
        int x=Player.X&255, room=Player.X/256;
        int target=Player.Facing==2 && x>=0xF4 ? room+1 : Player.Facing==1 && x<2 ? room-1 : -1;
        if(target<0 || target>=RoomCount) return false;
        // The timer advances; the room animation, like everything after chkScroll, waits for play to resume.
        _worldTick=(_worldTick+1)&255;
        _scroll=(Player.Facing,0x20,room);
        return true;
    }
    /// <summary>
    /// Native <c>ScrollPantalla</c>: each call moves the view four columns. After eight views the next call
    /// returns to play with Vick at X <c>04</c> of the next room, or X <c>F0</c> of the previous one.
    /// </summary>
    private bool StepScroll()
    {
        var (direction,counter,from)=_scroll!.Value;
        _worldTick=(_worldTick+1)&255;
        counter-=4;
        if(counter>=0) { _scroll=(direction,counter,from); return true; }
        _scroll=null;
        int room=direction==2 ? from+1 : from-1;
        Player!.ScrollTo(room*256+(direction==2 ? 4 : 0xF0));
        Room=room;
        return true;
    }
    private bool StepDoorTransit()
    {
        var transit=_doorTransit!; var exit=_activeExit!;
        _worldTick=(_worldTick+1)&255; _animationTick=_worldTick;
        if(!transit.Walking)
        {
            if(exit.Step(_worldTick,true,Player!.X&255,Player.Y,Room,0)) exit.ApplyMap(_items!.Map);
            if(exit.Sound is int sound) _sounds.Enqueue(sound);
        }
        var action=transit.Step(_worldTick,exit.Closed);
        Player!.SetDoorPose(transit.X,transit.Y,transit.Fraction,transit.Frame,transit.Facing);
        if(transit.TimerReset is int timer) _worldTick=timer;
        if(action==TransitAction.Bonus)
        {
            _sounds.Enqueue(0);
            if(_completedPyramids.Add(Pyramid))
            {
                _items!.AddScore(2000);
                if(_extraLife.ObserveScore(_items.Score)) { _life!.AwardExtraLife(); _sounds.Enqueue(10); }
                _sounds.Enqueue(15); HighScore=Math.Max(HighScore,Score);
            }
        }
        else if(action==TransitAction.Depart)
        {
            // Every door of a custom level leads to the ending.
            var door=_customLevel?exit.Door with {DestinationPyramid=1}:exit.Door;
            _worldMap=new WorldMapSequence(_worldMapProfile!,_worldTick,Pyramid+1,door,_mapPresentation?.GoalMusicGateCall??0,_customLevel?1:null);
        }
        else if(action==TransitAction.Arrived)
        {
            bool completed=_completedPyramids.Contains(Pyramid);
            exit.FinishEntry(completed); exit.ApplyMap(_items!.Map,erase:!completed);
            _items.RefreshKnifeBackgrounds();
            Player=CreatePlayer(transit.X,transit.Y);
            _doorTransit=null; _activeExit=null;
            if(_demo==null) _sounds.Enqueue(11);
        }
        return true;
    }
    private bool StepWorldMap()
    {
        var map=_worldMap!;map.Step();_worldTick=map.Timer;
        if(map.Sound is int sound)_sounds.Enqueue(sound);
        if(map.Complete)
        {
            if(map.IsGoal)
            {
                _doorTransit=null;_activeExit=null;_sounds.Enqueue(0);
                // A custom level stops at GOAL; the cartridge and the disk play their native endings.
                if(_customLevel || _endingPresentation==null) GameComplete=true;
                else { _worldMap=null; _ending=new EndingSequence(_endingPresentation); }
            }
            else StartDestination(map.Door);
        }
        return true;
    }
    private bool StepEnding()
    {
        var ending=_ending!;
        if(ending.Complete)
        {
            // Two native calls in one step: the call that leaves state 10 and stage clear, which silences the music
            // and adds a life. Both advance the timer. InitStage then wipes the screen and takes that life back.
            _worldTick=(_worldTick+2)&255;
            _sounds.Enqueue(0);
            _life!.BeginStageClearWipe();
            return true;
        }
        ending.Step();
        if(ending.TimerRunning) _worldTick=(_worldTick+1)&255;
        if(ending.Data.Events!=null) foreach(int sound in ending.Sounds) _sounds.Enqueue(sound);
        else if(ending.MusicStarted) _sounds.Enqueue(11);
        if(ending.BonusAwarded)
        {
            // Native showSpecialBonus: VidaExtra (life + sound 8A), then SumaPuntos twice with 5,000.
            _life!.AwardExtraLife(); _sounds.Enqueue(10);
            _items!.AddScore(10000);
            if(_extraLife.ObserveScore(_items.Score)) { _life.AwardExtraLife(); _sounds.Enqueue(10); }
            HighScore=Math.Max(HighScore,Score);
        }
        return true;
    }
    /// <summary>
    /// After the ending and the stage-clear wipe the original starts pyramid 1 again with numFinishGame raised.
    /// Like any other StartGame it goes through InitStage: Vick enters through the door named by the exit that led
    /// to GOAL (pyramid 15's exit records pyramid 1 and the entry direction), after the same 16-call wait as a retry.
    /// </summary>
    private void StartNextLoop()
    {
        int score=Score,tick=_worldTick;
        int direction=_inventory.Stages[Pyramid].Doors.FirstOrDefault(d=>d.Exists && d.DestinationPyramid==1)?.Direction ?? 0;
        _ending=null; Loop++;
        _completedPyramids.Clear();
        ChangePyramid(-Pyramid);
        InitializeItems();
        _items!.RestoreScore(score); _extraLife.RestoreScore(score);
        int? slot=direction switch {1=>0,2=>1,4=>2,8=>3,_=>null};
        if(slot is not int entry || _exits.All(d=>d.Door.Slot!=entry)) entry=_exits[0].Door.Slot;
        _worldTick=(tick+1)&255;
        EnterThroughDoor(entry,delay:15);
    }
    private void StartDestination(NativeDoor source)
    {
        int score=Score,timer=_worldTick;
        int destination=(source.DestinationPyramid??throw new InvalidDataException("Missing exit destination."))-1;
        if(destination<0 || destination>=_inventory.Stages.Length) throw new InvalidDataException("Invalid exit destination pyramid.");
        int slot=source.Direction switch {1=>0,2=>1,4=>2,8=>3,_=>throw new InvalidDataException("Invalid destination entry direction.")};
        ChangePyramid(destination-Pyramid);
        InitializeItems(); _worldTick=timer; _sounds.Clear(); _sounds.Enqueue(0);
        _items!.RestoreScore(score); _extraLife.RestoreScore(score);
        EnterThroughDoor(slot);
    }
    /// <summary>
    /// Native StartGame (state 4): Vick appears in the entry door and walks down its stairs. The attempt
    /// remembers the door, because the original replays this entry after every lost life.
    /// </summary>
    private void EnterThroughDoor(int slot,int delay=0)
    {
        var door=_exits.Single(d=>d.Door.Slot==slot); var p=door.Door.Position!;
        Room=p.Room; _attemptX=p.Room*256+p.X-7; _attemptY=p.Y; _attemptDoor=slot; _scroll=null;
        Player=CreatePlayer(p.Room*256+p.X+8,p.Y-8);
        door.StartEntry(); door.ApplyMap(_items!.Map);
        _activeExit=door; _doorTransit=new ExitTransit(door,Player.X,Player.Y,0,incoming:true,delay:delay);
        Player.SetDoorPose(Player.X,Player.Y,0,1,1);
    }
    public byte[] DoorFrontIndices()
    {
        byte[] vram=new byte[16384];_capture.Read("first-room-native-sprite-patterns.bin").CopyTo(vram,0x1800);
        byte[] attributes=_capture.Read("first-room-native-sat.bin")[..16];
        for(int i=0;i<4;i++) { attributes[i*4]=(byte)(i<2?255:15); attributes[i*4+1]=0; }
        return Tms9918.DecodeSpriteRegion(vram,[0,2,0,0,0,0,3,0],attributes,0,0,16,32);
    }
    private void RestartAttempt()
    {
        int score=Score,tick=_worldTick;
        InitializeItems(); _worldTick=tick; _items!.AddScore(score); _extraLife.RestoreScore(score);
        _scroll=null;
        // Native InitStage after a lost life: Vick enters again through the door the attempt began at.
        if(_attemptDoor is int slot && !IsExpanded) { _worldTick=(tick+1)&255; EnterThroughDoor(slot,delay:15); return; }
        Room=_attemptX/256;
        Player=CreatePlayer(_attemptX, _attemptY);
    }
    public bool PrepareNextExitGem()
    {
        if(_items==null || DoorTransitionActive) return false;
        var objects=_inventory.Stages[Pyramid].Objects;
        for(int i=0;i<objects.Length;i++)
            if(objects[i].Kind=="gem" && _items.State(i)==1)
            {
                var p=objects[i].Position;Room=p.Room;
                Player=CreatePlayer(p.Room*256+p.X+4,p.Y-4);return true;
            }
        return false;
    }
    public bool PrepareExitLever()
    {
        var exit=_exits.FirstOrDefault(d=>d.Status==0x20);
        if(exit?.Door.Position is not { } p) return false;
        Room=p.Room;Player=CreatePlayer(p.Room*256+p.X-16,p.Y-8);return true;
    }
    public bool PrepareExitContact()
    {
        var exit=_exits.FirstOrDefault(d=>(d.Status>>4)==4);
        if(exit?.Door.Position is not { } p) return false;
        Room=p.Room;Player=CreatePlayer(p.Room*256+p.X,p.Y);return true;
    }
    public void StartTrapLab()
    {
        int stage=Array.FindIndex(_inventory.Stages,s=>s.Objects.Any(o=>o.Kind=="trapWall"));
        if(!IsExpanded || stage<0)throw new InvalidDataException("The trap-wall diagnostic requires the expanded disk.");
        StartPlayerLab(stage);
        var p=_inventory.Stages[stage].Objects.First(o=>o.Kind=="trapWall").Position;
        Room=p.Room;Player=CreatePlayer(p.Room*256+p.X,p.Y);
    }
    public void StartFallLab()
    {
        StartPlayerLab();
        // Controlled diagnostic position in authentic Pyramid 01 geometry, above the middle platform.
        Player=CreatePlayer(100,40);
    }
    public void StartDeathLab()
    {
        StartItemLab("gem");
        if(Pyramid!=0) throw new InvalidDataException("The death diagnostic requires the authentic first-stage entry capture.");
        byte[] sat=_capture.Read("first-room-native-sat.bin"); _attemptX=sat[17]; _attemptY=sat[16]+1;
        if(IsExpanded) {var entry=_inventory.Stages[Pyramid].Doors.First(d=>d.Exists).Position!;_attemptX=entry.Room*256+entry.X-7;_attemptY=entry.Y;}
    }
    public bool PrepareFatalContact()
    {
        if(LifeState!=PlayerLifeState.Alive || _items==null) return false;
        var mummy=_mummies.FirstOrDefault(m=>m.Visible && m.Status is 0 or 7 && m.X/256==Room);
        if(mummy==null) return false;
        Player=CreatePlayer(mummy.X, mummy.Y); return true;
    }
    public byte[] PlayerPoseIndices(int frame, int facing, HeldTool held = HeldTool.None)
    {
        if (frame < 0 || frame >= _motion.PosePatterns.Length || facing is not (1 or 2))
            throw new InvalidDataException("Invalid native player pose.");
        byte[] patterns = _poseBanks[held];
        byte[] sat = _capture.Read("first-room-native-sat.bin");
        byte[] vram = new byte[16384]; patterns.CopyTo(vram, 0x1800);
        byte pattern = (byte)(_motion.PosePatterns[frame] + (facing == 1 ? 0x60 : 0));
        byte[] attributes = [255, 0, pattern, sat[19], 255, 0, (byte)(pattern+4), sat[23]];
        return Tms9918.DecodeSpriteRegion(vram, [0, 2, 0, 0, 0, 0, 3, 0], attributes, 0, 0, 16, 16);
    }

    public byte[] KnifePoseIndices(int pattern)
    {
        if (pattern is not (0xF0 or 0xF4 or 0xF8 or 0xFC)) throw new InvalidDataException("Invalid native knife sprite pattern.");
        byte[] vram = new byte[16384]; _capture.Read("first-room-native-sprite-patterns.bin").CopyTo(vram, 0x1800);
        return Tms9918.DecodeSpriteRegion(vram, [0, 2, 0, 0, 0, 0, 3, 0], [255, 0, (byte)pattern, 15], 0, 0, 16, 16);
    }
    public byte[] MummyPoseIndices(int pattern,int color)
    {
        if(pattern<0 || pattern>255 || color<1 || color>15) throw new InvalidDataException("Invalid native mummy sprite.");
        byte[] vram=new byte[16384]; _capture.Read("first-room-native-sprite-patterns.bin").CopyTo(vram,0x1800);
        return Tms9918.DecodeSpriteRegion(vram,[0,2,0,0,0,0,3,0],[255,0,(byte)pattern,(byte)color],0,0,16,16);
    }
    public bool PrepareCombatShot()
    {
        if(_items?.Held!=HeldTool.Knife) return false;
        foreach(var mummy in _mummies.Where(m=>m.Visible && m.Status is 0 or 7 && m.X/256==Room))
        {
            int x=mummy.X-40,y=mummy.Y;
            bool Solid(int px,int py)=>px<0 || px>=256 || py<0 || py>=192 || (_items.Map[py/8][px/8]&240) is 16 or 80;
            if(x<8 || y<8 || y>168 || Solid(x+4,y) || Solid(x+10,y+8) || !(Solid(x+6,y+17)||Solid(x+10,y+17))) continue;
            Player=CreatePlayer(x, y); return true;
        }
        return false;
    }
    public int StairSmokeInput { get; private set; }
    public void StartStairLab()
    {
        StartPlayerLab();
        var map = _assembly.Compose();
        var candidates = new List<(int X, int Y, int Input)>();
        for (int y = 2; y < 22; y++)
            for (int x = 1; x < 32; x++)
                if (map[y][x] is 0x16 or 0x17)
                    candidates.Add(((x-1)*8+4, (y-2)*8, map[y][x] == 0x16 ? 10 : 6));
        if (candidates.Count == 0) throw new InvalidDataException("No native stair entry is available for the diagnostic.");
        var entry = candidates.MinBy(p => Math.Abs(p.X-113)+Math.Abs(p.Y-72));
        Player = CreatePlayer(entry.X, entry.Y);
        StairSmokeInput = entry.Input;
    }

    public SessionSaveState CaptureSaveState()
    {
        if (Player == null || _items == null || _life == null || _scroll != null)
            throw new InvalidOperationException("Cannot save state outside active gameplay.");
        return new SessionSaveState(
            SourceSha1, Pyramid, Room, Score, HighScore, Reserves, _worldTick, _animationTick,
            _attemptX, _attemptY, _completedPyramids.ToArray(),
            Player.X, Player.Y, Player.Fraction, Player.Status, Player.Facing, Player.Frame,
            Held, _items.GemsCollected, _items.Removed.ToArray(),
            _items.Map.Select(r => r.ToArray()).ToArray(), CaptureDetail(), Loop, _attemptDoor);
    }

    private SessionDetailSnapshot CaptureDetail()
    {
        int activeExit = _activeExit == null ? -1 : _exits.IndexOf(_activeExit);
        return new SessionDetailSnapshot(
            _playerJumpControl, _stageClearSoundPlayed, GameComplete, Player!.Capture(), _items!.CaptureDetail(),
            _mummies.Select(m => m.Capture()).ToArray(),
            _knives.Select(k => new ThrownKnifeSnapshot(k.ObjectIndex, k.Flight.Capture())).ToArray(),
            _exits.Select(e => e.Capture()).ToArray(),
            activeExit < 0 ? null : activeExit, _doorTransit?.Capture(), _worldMap?.Capture(),
            _trapWalls.Select(w => w.Capture()).ToArray(), _rotatingDoors.Select(d => d.Capture()).ToArray(),
            _life!.Capture(), _extraLife.Capture(), _ending?.Calls);
    }

    private void RestoreDetail(SessionDetailSnapshot d)
    {
        if (d.Mummies.Length != _mummies.Count || d.Exits.Length != _exits.Count
            // Cartridge saves made before its trap walls ran hold none: the walls then start untouched.
            || (d.TrapWalls.Length != _trapWalls.Count && (IsExpanded || d.TrapWalls.Length != 0))
            || (d.RotatingDoors.Length != 0 && d.RotatingDoors.Length != _rotatingDoors.Count))
            throw new InvalidDataException("Save state actors do not match this stage.");
        _playerJumpControl = d.PlayerJumpControl;
        _stageClearSoundPlayed = d.StageClearSoundPlayed;
        GameComplete = d.GameComplete;
        Player!.Restore(d.Player);
        _items!.RestoreDetail(d.Items);
        for (int i = 0; i < _mummies.Count; i++) _mummies[i].Restore(d.Mummies[i]);
        _knives.Clear();
        foreach (var knife in d.Knives) _knives.Add((knife.ObjectIndex, KnifeFlight.FromSnapshot(_items.Map, _knife, knife.Flight)));
        for (int i = 0; i < _exits.Count; i++) _exits[i].Restore(d.Exits[i]);
        if (d.ActiveExit is int active && (active < 0 || active >= _exits.Count))
            throw new InvalidDataException("Save state names an exit this stage does not have.");
        _activeExit = d.ActiveExit is int index ? _exits[index] : null;
        _doorTransit = d.Transit is { } transit
            ? ExitTransit.FromSnapshot(_activeExit ?? throw new InvalidDataException("A door transit needs its exit."), transit)
            : null;
        _worldMap = null;
        if (d.WorldMap is { } map)
        {
            var exit = _activeExit ?? throw new InvalidDataException("A world map needs the exit that started it.");
            var door = _customLevel ? exit.Door with { DestinationPyramid = 1 } : exit.Door;
            _worldMap = new WorldMapSequence(_worldMapProfile!, map.InitialTimer, map.SourcePyramid, door,
                _mapPresentation?.GoalMusicGateCall ?? 0, _customLevel ? 1 : null);
            _worldMap.Restore(map);
        }
        for (int i = 0; i < d.TrapWalls.Length; i++) _trapWalls[i].Restore(d.TrapWalls[i]);
        if (d.RotatingDoors.Length == 0) _rotatingDoors.Clear();
        else for (int i = 0; i < _rotatingDoors.Count; i++) _rotatingDoors[i].Restore(d.RotatingDoors[i]);
        _life!.Restore(d.Life);
        _extraLife.Restore(d.ExtraLife);
        _ending = null;
        if (d.EndingCalls is int calls && _endingPresentation != null)
        {
            _worldMap = null;
            _ending = new EndingSequence(_endingPresentation);
            _ending.Seek(calls);
        }
    }

    /// <summary>
    /// Restores a save state. A state that does not fit this session (malformed or from another stage) throws
    /// <see cref="InvalidDataException"/>; during gameplay the session is left as it was before the call.
    /// </summary>
    public void RestoreSaveState(SessionSaveState state)
    {
        // Outside gameplay there is nothing to keep: a failed restore there leaves the session for the caller to discard.
        var before = Player != null && _items != null && _life != null ? CaptureSaveState() : null;
        try { ApplySaveState(state); }
        catch (Exception error) when (error is InvalidDataException or IndexOutOfRangeException or ArgumentException or InvalidOperationException)
        {
            if (before != null) ApplySaveState(before);
            throw error as InvalidDataException ?? new InvalidDataException("The save state does not fit this game.", error);
        }
    }

    private void ApplySaveState(SessionSaveState state)
    {
        _scroll=null;
        if (state.SourceSha1 != SourceSha1)
            throw new InvalidDataException("Save state belongs to a different cartridge or disk.");
        if (state.Pyramid < 0 || state.Pyramid >= PyramidCount)
            throw new InvalidDataException("Save state pyramid is out of range.");
        _completedPyramids.Clear();
        foreach (int p in state.CompletedPyramids) _completedPyramids.Add(p);
        ChangePyramid(state.Pyramid - Pyramid);
        Loop = Math.Max(0, state.Loop);
        _life = new PlayerLifeCycle(_death);
        _life.RestoreReserves(state.Reserves);
        InitializeItems();
        _attemptDoor = state.AttemptDoor is int door && _exits.Any(d => d.Door.Slot == door) ? door : null;
        _items!.RestoreState(state.Held, state.Score, state.GemsCollected, state.RemovedItems, state.Map);
        _extraLife.RestoreScore(state.Score);
        HighScore = Math.Max(HighScore, state.HighScore);
        _worldTick = state.WorldTick;
        _animationTick = state.AnimationTick;
        _attemptX = state.AttemptX;
        _attemptY = state.AttemptY;
        Room = Math.Clamp(state.Room, 0, RoomCount - 1);
        Player = CreatePlayer(state.PlayerX, state.PlayerY);
        Player.RestorePose(state.PlayerX, state.PlayerY, state.PlayerFraction, state.PlayerStatus, state.PlayerFacing, state.PlayerFrame);
        GameComplete = false;
        _ending = null;
        if (state.Detail != null) RestoreDetail(state.Detail);
        _sounds.Clear();
        _sounds.Enqueue(11);
    }

    private void InitializeItems()
    {
        _sounds.Clear(); _sounds.Enqueue(11); _stageClearSoundPlayed=_completedPyramids.Contains(Pyramid);
        _worldMap=null; _ending=null; _doorTransit=null; _activeExit=null; _exits.Clear();
        _knives.Clear(); GameOverFinished=false; _gameOverWait=GameOverWait;
        // Read-only here; cached because restoring a save (and the autoplay search) rebuilds items often.
        var stage = _inventory.Stages[Pyramid];
        if (!_beforeKnives.TryGetValue(stage, out var beforeKnives))
            _beforeKnives[stage] = beforeKnives = NativeRoomAssembler.Assemble(stage).Compose();
        _items = new ItemCollection(_inventory.Stages[Pyramid].Objects, _assembly.Compose(), beforeKnives, _pickupRules);
        _items.SoundRequested += _sounds.Enqueue;
        if(_completedPyramids.Contains(Pyramid)) { _items.SeedCompletedGems(); _items.RemoveRotatingDoors(); }
        foreach(var door in _inventory.Stages[Pyramid].Doors.Where(d=>d.Exists))
        {
            var exit=new ExitDoor(door,_exitProfile,_completedPyramids.Contains(Pyramid));
            _exits.Add(exit);
            if(_completedPyramids.Contains(Pyramid)) { exit.Step(0,true,0,0,0,0); exit.ApplyMap(_items.Map); }
        }
        _rotatingDoors.Clear();
        _trapWalls.Clear();
        foreach(var obj in _inventory.Stages[Pyramid].Objects.Where(o=>o.Kind=="trapWall"))_trapWalls.Add(new(obj,TrapRules));
        if(!_completedPyramids.Contains(Pyramid))foreach(var obj in _inventory.Stages[Pyramid].Objects.Where(o=>o.Kind=="rotatingDoor"))_rotatingDoors.Add(new(obj,_rotatingDoorProfile));
        _worldTick=-1; _animationTick=0; _playerJumpControl=0; _mummies.Clear();
        foreach(var obj in _inventory.Stages[Pyramid].Objects.Where(o=>o.Kind=="mummy"))
            // Native initMomia adds numFinishGame to the type and caps it at 4, the smartest mummy.
            _mummies.Add(new MummyActor(_items.Map,_mummy,obj.Position.Room*256+obj.Position.X,obj.Position.Y,Math.Min(obj.RawBytes[2]+(IsExpanded?0:Loop),4)));
    }
    public int ItemSmokeTargetX { get; private set; }
    public void StartItemLab(string kind)
    {
        int pyramid = Array.FindIndex(_inventory.Stages, stage => stage.Objects.Any(obj => obj.Kind == kind && obj.Position.Room == 0));
        if (pyramid < 0) throw new InvalidDataException("No authentic item is available for this diagnostic.");
        ChangePyramid(pyramid-Pyramid); _life=new PlayerLifeCycle(_death); _extraLife.Reset(); InitializeItems();
        var item = _inventory.Stages[Pyramid].Objects.First(obj => obj.Kind == kind && obj.Position.Room == 0);
        ItemSmokeTargetX = item.Position.X+4;
        _attemptX=item.Position.X+5; _attemptY=item.Position.Y-8;
        Player = CreatePlayer(_attemptX, _attemptY);
    }
}
