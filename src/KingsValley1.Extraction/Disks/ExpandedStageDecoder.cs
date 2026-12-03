using System.Buffers.Binary;
namespace KingsValley1.Extraction.Disks;
public sealed record ExpandedObject(string Kind,byte[] RawBytes,int Y,int X,int Room);
public sealed record ExpandedDoor(int Slot,byte[] RawBytes,bool Exists,int Y,int X,int Room,int Destination,int Direction);
public sealed record ExpandedStage(int Number,int MetadataOffset,int TerrainOffset,int EndOffset,int RoomCount,byte[] Metadata,byte[] Terrain,ExpandedDoor[] Doors,ExpandedObject[] Objects,byte[] ExtraMetadata);

/// <summary>Disk tables point to metadata and raw 32-by-23 room blocks, not cartridge half maps.</summary>
public static class ExpandedStageDecoder
{
 public static ExpandedStage[] DecodeBank(byte[] data,int firstNumber)
 {
  if(data.Length<242 || Word(data,0)!=data.Length)throw new InvalidDataException("Invalid expanded stage-bank length.");
  var pairs=new List<(int Meta,int Terrain)>();
  for(int i=0;i<60;i++)
  {
   int meta=Word(data,2+i*4),terrain=Word(data,4+i*4);
   // The native bank header reserves sixty slots; unused slots contain old work RAM.
   if(meta<242 || terrain<=meta || terrain>=data.Length || (pairs.Count>0 && meta<=pairs[^1].Terrain))break;
   pairs.Add((meta,terrain));
  }
  if(pairs.Count==0 || pairs[0].Meta!=242)throw new InvalidDataException("Missing expanded stage pointers.");
  var result=new List<ExpandedStage>();
  for(int i=0;i<pairs.Count;i++)
  {
   int start=pairs[i].Meta,terrain=pairs[i].Terrain,end=i+1<pairs.Count?pairs[i+1].Meta:data.Length;
   int rooms=(end-terrain)/736;
   if((end-terrain)%736!=0 || rooms is <1 or >3 || terrain-start<31)throw new InvalidDataException("Invalid expanded room dimensions or metadata bounds.");
   int cursor=start+3;
   var doors=new List<ExpandedDoor>();
   for(int slot=0;slot<4;slot++)
   {
    var raw=Read(5);bool exists=raw[0]!=255;
    if(exists && (raw[2]>=rooms || raw[3] is <1 or >60 || raw[4] is not (1 or 2 or 4 or 8)))throw new InvalidDataException("Invalid expanded exit link.");
    doors.Add(new(slot,raw,exists,raw[0],raw[1],raw[2],raw[3],raw[4]));
   }
   var objects=new List<ExpandedObject>();
   foreach(var (kind,size,y,x,room) in new (string,int,int,int,int)[]{("mummy",4,0,1,2),("gem",4,1,2,3),("knife",3,0,1,2),("pickaxe",3,0,1,2),("rotatingDoor",5,1,2,3),("trapWall",3,0,1,2)})
   {
    int count=Read(1)[0];
    for(int j=0;j<count;j++)
    {
     byte[] raw=Read(size);
     if(raw[room]>=rooms || raw[y]>=192)throw new InvalidDataException("Expanded object lies outside its rooms.");
     objects.Add(new(kind,raw,raw[y],raw[x],raw[room]));
    }
   }
   var extra=data[cursor..terrain];
   if(extra.Length<2)throw new InvalidDataException("Missing native metadata trailer.");
   result.Add(new(firstNumber+i,start,terrain,end,rooms,data[start..terrain],data[terrain..end],doors.ToArray(),objects.ToArray(),extra));
   byte[] Read(int count)
   {
    if(cursor+count>terrain)throw new InvalidDataException("Expanded objects exceed metadata boundary.");
    var b=data[cursor..(cursor+count)];cursor+=count;return b;
   }
  }
  return result.ToArray();
 }
 private static int Word(byte[] b,int at)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at,2));
}
