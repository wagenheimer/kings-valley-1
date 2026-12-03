using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
namespace KingsValley1.Extraction.Disks;

/// <summary>Read-only FAT12 reader for the owner's exactly identified expanded edition.</summary>
public sealed class ExpandedDisk
{
 public const string Sha1="906f91a8e86dfaf2d2321c27b5b5565b4a67c090";
 public const int Size=737280;
 public IReadOnlyDictionary<string,byte[]> Files {get;}
 public ExpandedStage[] Stages {get;}
 public byte[] Program {get;}
 private ExpandedDisk(Dictionary<string,byte[]> files)
 {
  Files=files;
  foreach(string required in new[]{"KING.USR","GAME.USR","EDIT.USR","DATA1","DATA2"})
   if(!files.ContainsKey(required))throw new InvalidDataException("Expanded disk is missing "+required);
  var first=ExpandedStageDecoder.DecodeBank(files["DATA1"],1);
  var second=ExpandedStageDecoder.DecodeBank(files["DATA2"],first.Length+1);
  Stages=first.Concat(second).ToArray();
  if(first.Length!=29 || second.Length!=31 || Stages.Length!=60)throw new InvalidDataException("Expanded disk must contain the measured 29 + 31 stage inventory.");
  Program=new byte[65536];
  foreach(string name in new[]{"KING.USR","GAME.USR"})
  {
   var b=files[name];
   if(b.Length<7 || b[0]!=254)throw new InvalidDataException("Invalid native binary header: "+name);
   int start=Word(b,1),end=Word(b,3);
   if(start<0x8000 || end<start || (b.Length<end-start+8 || b.Length>end-start+9))throw new InvalidDataException("Invalid native load bounds: "+name);
   b.AsSpan(7,end-start+1).CopyTo(Program.AsSpan(start));
  }
 }
 public static bool Matches(byte[] image)=>image.Length==Size && Convert.ToHexString(SHA1.HashData(image)).Equals(Sha1,StringComparison.OrdinalIgnoreCase);
 public static ExpandedDisk Open(byte[] image)
 {
  if(!Matches(image))throw new InvalidDataException("No measured expanded-disk profile matches this image.");
  int sector=Word(image,11),clusterSectors=image[13],reserved=Word(image,14),fats=image[16],entries=Word(image,17),fatSectors=Word(image,22);
  if(sector!=512 || clusterSectors==0 || fats!=2 || reserved<1 || fatSectors<1)throw new InvalidDataException("Invalid expanded FAT12 geometry.");
  int root=(reserved+fats*fatSectors)*sector,data=root+((entries*32+sector-1)/sector)*sector,clusterBytes=clusterSectors*sector;
  var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  for(int i=0;i<entries;i++)
  {
   int at=root+i*32;if(at+32>image.Length)throw new InvalidDataException("Truncated disk directory.");
   if(image[at]==0)break;
   if(image[at]==229 || (image[at+11]&0x18)!=0)continue;
   string stem=Encoding.ASCII.GetString(image,at,8).TrimEnd(),ext=Encoding.ASCII.GetString(image,at+8,3).TrimEnd();
   string name=stem+(ext.Length>0?"."+ext:"");
   if(name.Length==0 || name.IndexOfAny(['/', '\\', ':'])>=0)throw new InvalidDataException("Invalid disk filename.");
   uint length=BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at+28,4));
   if(length>image.Length)throw new InvalidDataException("Invalid disk file length.");
   byte[] contents=new byte[(int)length];int written=0,cluster=Word(image,at+26);var visited=new HashSet<int>();
   while(written<contents.Length)
   {
    int source=data+(cluster-2)*clusterBytes;
    if(cluster<2 || cluster>=0xff0 || !visited.Add(cluster) || source<0 || source+clusterBytes>image.Length)throw new InvalidDataException("Invalid or cyclic FAT12 cluster chain.");
    int count=Math.Min(clusterBytes,contents.Length-written);image.AsSpan(source,count).CopyTo(contents.AsSpan(written));written+=count;
    int fat=reserved*sector+cluster*3/2;
    if(fat+2>(reserved+fatSectors)*sector)throw new InvalidDataException("FAT12 cluster exceeds its table.");
    int next=Word(image,fat);cluster=(cluster&1)==0?next&0xfff:next>>4;
   }
   if(!files.TryAdd(name,contents))throw new InvalidDataException("Duplicate disk filename.");
  }
  return new(files);
 }
 private static int Word(byte[] b,int p)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p,2));
}
