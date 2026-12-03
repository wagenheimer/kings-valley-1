using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Disks;
namespace KingsValley1.Extraction.Presentation;
public sealed record WorldMapPage(byte[] Vram,byte[] Registers);
public sealed record WorldMapPresentation(WorldMapPage[] Pages,int GoalMusicGateCall)
{
    public byte[] Vram=>Pages[0].Vram;
    public byte[] Registers=>Pages[0].Registers;
    public WorldMapPage Page(int index)=>Pages[index];
    public static WorldMapPresentation Load(string directory,string sourceSha1)
    {
        using var audit=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"world-map-audit.json")));
        var report=audit.RootElement;
        if(!report.GetProperty("Passed").GetBoolean() || report.GetProperty("SourceSha1").GetString()!=sourceSha1)
            throw new InvalidDataException("The native world-map capture does not match this image.");
        int musicGate=report.GetProperty("GoalMusicGateCall").GetInt32();
        if(musicGate<=0 || !report.GetProperty("GoalPositionPassed").GetBoolean())throw new InvalidDataException("Native GOAL map data is incomplete.");
        static WorldMapPage LoadPage(string directory,string vramFile,string regFile,JsonElement entry)
        {
            byte[] vram=File.ReadAllBytes(Path.Combine(directory,vramFile));
            byte[] regs=File.ReadAllBytes(Path.Combine(directory,regFile));
            if(vram.Length!=16384 || regs.Length!=8 ||
                !Convert.ToHexString(SHA256.HashData(vram)).Equals(entry.GetProperty("VramSha256").GetString(),StringComparison.OrdinalIgnoreCase) ||
                !Convert.ToHexString(SHA256.HashData(regs)).Equals(entry.GetProperty("RegistersSha256").GetString(),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Native world-map capture integrity failed.");
            return new(vram,regs);
        }
        if(sourceSha1==ExpandedDisk.Sha1)
        {
            var entries=report.GetProperty("Pages").EnumerateArray().ToArray();
            if(entries.Length!=4)throw new InvalidDataException("Expanded world-map capture must contain four map pages.");
            var pages=new WorldMapPage[4];
            for(int i=0;i<4;i++)
            {
                if(entries[i].GetProperty("Page").GetInt32()!=i+1)throw new InvalidDataException("Expanded world-map page order is invalid.");
                pages[i]=LoadPage(directory,$"world-map-page-{i+1:D2}.vram.bin",$"world-map-page-{i+1:D2}.registers.bin",entries[i]);
            }
            return new(pages,musicGate);
        }
        return new([LoadPage(directory,"world-map.vram.bin","world-map.registers.bin",report)],musicGate);
    }
}
