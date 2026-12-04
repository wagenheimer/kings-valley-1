using System.Security.Cryptography;
using Wagenheimer.MsxGraphics.Disks;
using Wagenheimer.MsxGraphics.Formats;
namespace KingsValley1.Extraction.Disks;

/// <summary>The owner's exactly identified expanded edition, read through the shared FAT12 and BLOAD readers.</summary>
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
   MsxBinaryFile binary;
   try{binary=MsxBinaryFile.Parse(files[name]);}
   catch(InvalidDataException){throw new InvalidDataException("Invalid native binary: "+name);}
   if(binary.Start<0x8000)throw new InvalidDataException("Invalid native load bounds: "+name);
   binary.LoadInto(Program);
  }
 }
 public static bool Matches(byte[] image)=>image.Length==Size && Convert.ToHexString(SHA1.HashData(image)).Equals(Sha1,StringComparison.OrdinalIgnoreCase);
 public static ExpandedDisk Open(byte[] image)
 {
  if(!Matches(image))throw new InvalidDataException("No measured expanded-disk profile matches this image.");
  var files=new Dictionary<string,byte[]>(Fat12DiskImage.ReadRootFiles(image),StringComparer.OrdinalIgnoreCase);
  return new(files);
 }
}
