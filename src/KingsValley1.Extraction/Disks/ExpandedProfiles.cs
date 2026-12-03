using System.Buffers.Binary;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Disks;

/// <summary>Tables are read from this disk's loaded program; no original cartridge is needed.</summary>
public sealed class ExpandedProfiles(ExpandedDisk disk)
{
 private byte[] P=>disk.Program;
 private byte[] Read(int a,int count)=>P.AsSpan(a,count).ToArray();
 private int Word(int a)=>BinaryPrimitives.ReadUInt16LittleEndian(P.AsSpan(a,2));
 public MotionProfile Motion=>new(P[0x824F],Read(0xB8C7,12).Select(b=>(int)b).ToArray(),Read(0x9925,10));
 private PickupRules Bounds(int a)=>new(P[a],P[a+1],P[a+2],P[a+3]);
 public PickupRules Pickup=>Bounds(0xA817);
 public PickaxeProfile Pickaxe=>new(true,Read(0xAC3F,19));
 public KnifeProfile Knife=>new(true,Read(0xA624,8).Select(b=>(int)(sbyte)b).ToArray(),Read(0xA474,5));
 public MummyProfile Mummy=>new(Read(0xAA48,5),Read(0xB3EC,5),Read(0xB4E9,5),Read(0xB432,11),Motion.JumpDeltas,Bounds(0xA769),true);
 public DeathProfile Death=>new(P[0x84F0],new(Bounds(0xA8C7)),DeathProfile.ReadToneDuration(P.AsSpan(0x91FC)),Read(0x8A4E,9));
 public NativeRoomAnimation Animation=>new(Read(0x97E8,4),Read(0x97EC,4));
 public ExitDoorProfile Exit=>new(Enumerable.Range(0,3).Select(i=>Read(Word(0xAE8A+i*2),15)).ToArray(),Bounds(0xAE82),Bounds(0xAE86));
 public WorldMapProfile WorldMap=>WorldMapProfile.FromExpandedDisk(disk);
 public IReadOnlyDictionary<int,byte> Tiles
 {
  get
  {
   int[] lengths=[2,14,4,3,9,4,16,10,1];var result=new Dictionary<int,byte>();
   for(int group=0;group<lengths.Length;group++)for(int i=0;i<lengths[group];i++)result.Add(group*16+i,P[Word(0xA95D+group*2)+i]);
   return result;
  }
 }
 public byte[] PlayerPatterns(HeldTool held)
 {
  byte[] right=NativePlayerPatterns.DecodeStream(P,Word(0x9C2F+(int)held/8)),bank=new byte[2048];right.CopyTo(bank,0);
  byte Reverse(byte value){int result=0;for(int i=0;i<8;i++){result=result*2+(value&1);value>>=1;}return (byte)result;}
  for(int sprite=0;sprite<10;sprite++)for(int row=0;row<16;row++)
  {bank[0x300+sprite*32+row]=Reverse(right[sprite*32+16+row]);bank[0x300+sprite*32+16+row]=Reverse(right[sprite*32+row]);}
  return bank;
 }
 public NativeStageInventory Inventory=>new(ExpandedDisk.Sha1,0,"Disk structural extraction; runtime room comparisons recorded separately.",disk.Stages.Select(ToNative).ToArray());
 private static NativeStage ToNative(ExpandedStage stage)
 {
  int width=stage.RoomCount*32;
  int[][] terrain=Enumerable.Range(0,22).Select(y=>Enumerable.Range(0,width).Select(x=>(int)stage.Terrain[(x/32)*736+y*32+x%32]).ToArray()).ToArray();
  var doors=stage.Doors.Select(d=>new NativeDoor(d.Slot,d.Exists,d.RawBytes.Select(b=>(int)b).ToArray(),d.Exists?new(d.Y,d.X,d.Room):null,d.Exists?d.Destination:null,d.Exists?d.Direction:null)).ToArray();
  var objects=stage.Objects.Select(o=>
  {
   int[] raw=o.Kind switch {"mummy"=>[o.Y,o.X,o.RawBytes[3]],"gem"=>[o.RawBytes[0],o.Y,o.X],"rotatingDoor"=>[o.RawBytes[0],o.Y,o.X|((o.RawBytes[4]>>2)&1)],_=>[o.Y,o.X]};
   return new NativeObject(o.Kind,raw,new(o.Y,o.X,o.Room));
  }).ToArray();
  return new(stage.MetadataOffset,stage.EndOffset,width,stage.Metadata.Take(3).Select(b=>(int)b).ToArray(),terrain,doors,objects);
 }
}
