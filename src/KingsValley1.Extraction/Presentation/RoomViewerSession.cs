using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Extraction.Presentation;

public sealed class RoomViewerSession
{
    private readonly NativeStageInventory _inventory;
    private readonly MotionProfile _motion;
    private readonly PickupRules _pickupRules;
    private readonly PickaxeProfile _pickaxe;
    private readonly KnifeProfile _knife;
    private readonly MummyProfile _mummy;
    private readonly DeathProfile _death;
    private PlayerLifeCycle? _life;
    private int _attemptX,_attemptY;
    public PlayerLifeState LifeState=>_life?.State??PlayerLifeState.Alive;
    public int Reserves=>_life?.Reserves??(_death.InitialLives-1);
    public int WipeColumns=>_life?.WipeColumns??0;
    private readonly List<MummyActor> _mummies = [];
    private int _worldTick=-1, _playerJumpControl;
    public int WorldTick=>_worldTick;
    public IReadOnlyList<MummyActor> Mummies=>_mummies;
    public IEnumerable<(int Pattern,int Color)> MummyPoses=>_mummy.Types.Select(t=>(int)(t&15)).Distinct().SelectMany(color=>_mummy.Frames.SelectMany(pattern=>new[] { ((int)pattern,color),((pattern+96)&255,color) })).Distinct();
    private readonly List<(int ObjectIndex, KnifeFlight Flight)> _knives = [];
    public IEnumerable<KnifeFlight> Knives => _knives.Select(k => k.Flight);
    private readonly Dictionary<HeldTool, byte[]> _poseBanks = [];
    private ItemCollection? _items;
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
    public bool CanShowActors => Pyramid == 0 && Room == 0;

    public RoomViewerSession(byte[] cartridge, string captures)
    {
        _inventory = NativeStageExtractor.Extract(cartridge);
        _motion = MotionProfile.FromCartridge(cartridge);
        _pickupRules = PickupRules.FromCartridge(cartridge);
        _pickaxe = PickaxeProfile.FromCartridge(cartridge);
        _knife = KnifeProfile.FromCartridge(cartridge);
        _mummy = MummyProfile.FromCartridge(cartridge);
        _death = DeathProfile.FromCartridge(cartridge);
        foreach (HeldTool held in new[] { HeldTool.None, HeldTool.Knife, HeldTool.Pickaxe }) _poseBanks.Add(held, NativePlayerPatterns.FromCartridge(cartridge, held));
        _tiles = NativeRoomRenderer.ReadTileTable(cartridge);
        _capture = VerifiedCaptureFiles.Open(captures, _inventory.SourceSha1);
        _assembly = NativeRoomAssembler.Assemble(_inventory.Stages[0], initializeKnives: true);
    }
    public void ChangePyramid(int delta)
    {
        Pyramid = (Pyramid + delta % 15 + 15) % 15; Room = 0; _hidden.Clear(); Player = null; _items = null; _knives.Clear(); _mummies.Clear();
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
        var map = Player != null && _items != null ? _items.Map : _assembly.Compose(_hidden);
        vram = NativeRoomRenderer.BuildVram(vram, regs, map, Room, _tiles);
        if (Player != null)
        {
            int names = (regs[2] & 15) << 10;
            if (Player.Digging != null)
                foreach (var tile in Player.Digging.VisualTiles)
                    if (tile.Key.X/32 == Room && tile.Key.Y is >= 1 and <= 22)
                        vram[names+tile.Key.Y*32+tile.Key.X%32] = tile.Value;
            foreach (var knife in Knives)
                foreach (var tile in knife.VisualTiles)
                    if (tile.Key.X/32 == Room && tile.Key.Y is >= 1 and <= 22)
                        vram[names+tile.Key.Y*32+tile.Key.X%32] = tile.Value;
            string lives=Reserves.ToString("D2");
            vram[names+29]=(byte)(lives[0]-'0'+16); vram[names+30]=(byte)(lives[1]-'0'+16);
            string score = Score.ToString("D6"), record = HighScore.ToString("D6");
            for (int i = 0; i < 6; i++) { vram[names+7+i] = (byte)(score[i]-'0'+16); vram[names+17+i] = (byte)(record[i]-'0'+16); }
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
        return Tms9918.DecodeScreen2(vram, regs, true);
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

    public void StartPlayerLab()
    {
        ChangePyramid(-Pyramid);
        _life=new PlayerLifeCycle(_death);
        byte[] sat = _capture.Read("first-room-native-sat.bin");
        InitializeItems();
        _attemptX=sat[17]; _attemptY=sat[16]+1;
        Player = new PlayerMotion(_items!.Map, _motion, _attemptX, _attemptY, _pickaxe, _knife);
    }
    public void EndPlayerLab() { Player = null; _items = null; _life=null; _knives.Clear(); _mummies.Clear(); }
    public bool StepPlayer(int input)
    {
        if (Player == null || _items == null) return false;
        if(_life==null) throw new InvalidDataException("The player attempt has no life state.");
        if(LifeState!=PlayerLifeState.Alive)
        {
            int lifeVersion=_life.Version;
            if(LifeState!=PlayerLifeState.Wiping) _worldTick=(_worldTick+1)&255;
            if(_life.Step()) { RestartAttempt(); return true; }
            return lifeVersion!=_life.Version;
        }
        int version = _items.Version;
        int diggingVersion = Player.Digging?.Version ?? 0;
        _worldTick=(_worldTick+1)&255;
        foreach(var mummy in _mummies) mummy.Step(_worldTick,Player.X,Player.Y,Player.Status,playerJumpControl:_playerJumpControl);
        _items.BeginUpdate();
        int previousStatus=Player.Status;
        Player.Step(input & 0x1F, _items.Held, _worldTick);
        if(previousStatus==0 && Player.Status==1) _playerJumpControl=input;
        else if(Player.Status==3) _playerJumpControl=Player.StairDirection;
        if (Player.KnifeReleased)
        {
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
                    if(mummy.TryKnifeHit(x,y)) { _items.AddScore(100); return true; }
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
        foreach(var mummy in _mummies)
            if(_death.Contact.Touches(Player.X,Player.Y,Player.Status,mummy.X,mummy.Y,mummy.Status)) { died=_life.TryDie(); break; }
        HighScore = Math.Max(HighScore, _items.Score);
        return died || knifeChanged || version != _items.Version || diggingVersion != (Player.Digging?.Version ?? 0);
    }
    private void RestartAttempt()
    {
        int score=Score,tick=_worldTick;
        InitializeItems(); _worldTick=tick; _items!.AddScore(score);
        Player=new PlayerMotion(_items.Map,_motion,_attemptX,_attemptY,_pickaxe,_knife);
    }
    public void StartDeathLab()
    {
        StartItemLab("gem");
        if(Pyramid!=0) throw new InvalidDataException("The death diagnostic requires the authentic first-stage entry capture.");
        byte[] sat=_capture.Read("first-room-native-sat.bin"); _attemptX=sat[17]; _attemptY=sat[16]+1;
    }
    public bool PrepareFatalContact()
    {
        if(LifeState!=PlayerLifeState.Alive || _items==null) return false;
        var mummy=_mummies.FirstOrDefault(m=>m.Visible && m.Status is 0 or 7 && m.X/256==Room);
        if(mummy==null) return false;
        Player=new PlayerMotion(_items.Map,_motion,mummy.X,mummy.Y,_pickaxe,_knife); return true;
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
            Player=new PlayerMotion(_items.Map,_motion,x,y,_pickaxe,_knife); return true;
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
        Player = new PlayerMotion(_items!.Map, _motion, entry.X, entry.Y, _pickaxe, _knife);
        StairSmokeInput = entry.Input;
    }

    private void InitializeItems()
    {
        _knives.Clear();
        var beforeKnives = NativeRoomAssembler.Assemble(_inventory.Stages[Pyramid]).Compose();
        _items = new ItemCollection(_inventory.Stages[Pyramid].Objects, _assembly.Compose(), beforeKnives, _pickupRules);
        _worldTick=-1; _playerJumpControl=0; _mummies.Clear();
        foreach(var obj in _inventory.Stages[Pyramid].Objects.Where(o=>o.Kind=="mummy"))
            _mummies.Add(new MummyActor(_items.Map,_mummy,obj.Position.Room*256+obj.Position.X,obj.Position.Y,Math.Min(obj.RawBytes[2],4)));
    }
    public int ItemSmokeTargetX { get; private set; }
    public void StartItemLab(string kind)
    {
        int pyramid = Array.FindIndex(_inventory.Stages, stage => stage.Objects.Any(obj => obj.Kind == kind && obj.Position.Room == 0));
        if (pyramid < 0) throw new InvalidDataException("No authentic item is available for this diagnostic.");
        ChangePyramid(pyramid-Pyramid); _life=new PlayerLifeCycle(_death); InitializeItems();
        var item = _inventory.Stages[Pyramid].Objects.First(obj => obj.Kind == kind && obj.Position.Room == 0);
        ItemSmokeTargetX = item.Position.X+4;
        _attemptX=item.Position.X+5; _attemptY=item.Position.Y-8;
        Player = new PlayerMotion(_items!.Map, _motion, _attemptX, _attemptY, _pickaxe, _knife);
    }
}
