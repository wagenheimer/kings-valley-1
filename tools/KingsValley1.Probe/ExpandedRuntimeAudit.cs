using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
internal static class ExpandedRuntimeAudit
{
 public static int Run(byte[] image,string output)
 {
  var disk=ExpandedDisk.Open(image);var profiles=new ExpandedProfiles(disk);var m=ExpandedDiskMachine.Create(disk);var results=new List<object>();int differences=0,steps=0;
  foreach(var stage in profiles.Inventory.Stages)
   for(int room=0;room<stage.Width/32;room++)foreach(int control in new[]{0,4,8,16,20,24})
   {
    var map=NativeRoomAssembler.Assemble(stage).Compose();
    for(int y=0;y<24;y++)for(int x=0;x<96;x++)m.Write((ushort)(0xCF00+y*96+x),(byte)map[y][x]);
    for(int a=0xD930;a<=0xD960;a++)m.Write((ushort)a,0);
    m.Write(0xD800,5);m.Write(0xD936,1);m.Write(0xD937,72);m.Write(0xD939,100);m.Write(0xD93A,(byte)room);m.Write(0xD93F,1);m.Write(0xD93B,(byte)profiles.Motion.WalkingSpeed256);
    var player=new PlayerMotion(map,profiles.Motion,room*256+100,72,allowRotatingDoors:true);int previous=0,count=0;var samples=new List<object>();
    for(int tick=0;tick<120;tick++)
    {
     int input=tick<30?control:0;m.Write(0xD808,(byte)(input&~previous));m.Write(0xD809,(byte)input);m.Write(0xD803,(byte)tick);previous=input;
     m.CallRoutine(0x9838,maxInstructions:100000);player.Step(input,HeldTool.None,tick);steps++;
     int x=m.Memory(0xD939)+m.Memory(0xD93A)*256;
     bool same=player.X==x && player.Y==m.Memory(0xD937) && player.Fraction==m.Memory(0xD938) && player.Status==m.Memory(0xD934) && player.Facing==m.Memory(0xD936) && player.Frame==m.Memory(0xD93F);
     if(!same){count++;if(samples.Count<3)samples.Add(new{Tick=tick,Managed=new{player.X,player.Y,player.Status,player.Frame},Native=new{X=x,Y=m.Memory(0xD937),Status=m.Memory(0xD934),Frame=m.Memory(0xD93F)}});}
    }
    differences+=count;results.Add(new{Stage=stage.Address,Room=room,Control=control,Differences=count,Samples=samples});
   }
  File.WriteAllText(Path.Combine(output,"expanded-motion-audit.json"),JsonSerializer.Serialize(new{SourceSha1=ExpandedDisk.Sha1,Passed=differences==0,Steps=steps,Differences=differences,Scope="Controlled actor-free motion on all 95 room maps; not an end-to-end campaign playthrough.",Results=results},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine($"Expanded native motion: {steps} calls, {differences} differences.");
  int rotationDifferences=0,rotationCases=0;var rotationResults=new List<object>();
  for(int stageIndex=0;stageIndex<disk.Stages.Length;stageIndex++)
   foreach(var door in profiles.Inventory.Stages[stageIndex].Objects.Where(o=>o.Kind=="rotatingDoor"))foreach(int facing in new[]{1,2})
   {
    ExpandedDiskMachine.Setup(m,disk.Stages[stageIndex]);var map=NativeRoomAssembler.Assemble(profiles.Inventory.Stages[stageIndex]).Compose();
    int px=door.Position.Room*256+door.Position.X+(facing==1?8:-8),py=door.Position.Y+(door.RawBytes[0]&6)*4;
    m.Write(0xD936,(byte)facing);m.Write(0xD937,(byte)py);m.Write(0xD939,(byte)px);m.Write(0xD93A,(byte)door.Position.Room);
    m.CallRoutine(0xA926,de:(ushort)(0xCF60+door.Position.Room*32));m.CallRoutine(0xB094);
    var rotation=new RotatingDoorAction(door,RotatingDoorProfile.FromProgram(disk.Program));bool requested=rotation.Request(px,py,facing);int failed=0;
    for(int tick=0;tick<48;tick++)
    {
     m.Write(0xD803,(byte)tick);m.CallRoutine(0xB003);rotation.Step(tick,map);
     int height=((door.RawBytes[0]>>1)&3)+2;
     for(int row=0;row<height;row++)for(int col=0;col<2;col++)
     {
      int x=door.Position.Room*32+door.Position.X/8+col,y=door.Position.Y/8+row;
      if(m.Memory((ushort)(0xCF00+y*96+x))!=map[y][x])failed++;
      byte expected=rotation.VisualTiles.TryGetValue((x,y),out byte pattern)?pattern:profiles.Tiles[map[y][x]];
      if(m.Vram[0x3800+y*32+x%32]!=expected)failed++;
     }
    }
    if(!requested)failed++;rotationCases++;rotationDifferences+=failed;
    rotationResults.Add(new{Pyramid=stageIndex+1,door.Position,Facing=facing,Differences=failed});
   }
  File.WriteAllText(Path.Combine(output,"expanded-rotation-audit.json"),JsonSerializer.Serialize(new{Passed=rotationDifferences==0,Cases=rotationCases,Differences=rotationDifferences,Results=rotationResults},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine($"Expanded native rotating doors: {rotationCases} cases, {rotationDifferences} differences.");
  return differences==0 && rotationDifferences==0?0:1;
 }
}
