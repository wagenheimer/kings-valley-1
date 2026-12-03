using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
internal static class ExpandedTrapAudit
{
 public static int Run(byte[] image,string output)
 {
  var disk=ExpandedDisk.Open(image);var profiles=new ExpandedProfiles(disk);var inventory=profiles.Inventory;
  var machine=ExpandedDiskMachine.Create(disk);var results=new List<object>();int differences=0,updates=0;
  for(int stage=0;stage<60;stage++)
  {
   var sources=inventory.Stages[stage].Objects.Where(o=>o.Kind=="trapWall").ToArray();
   foreach(var target in sources)foreach(int scenario in new[]{0,1,2})
   {
    ExpandedDiskMachine.Setup(machine,disk.Stages[stage]);var map=NativeRoomAssembler.Assemble(inventory.Stages[stage]).Compose();
    var walls=sources.Select(o=>new TrapWallAction(o)).ToArray();int timer=0,failed=0;var samples=new List<object>();
    for(int step=0;step<800;step++)
    {
     int x=target.Position.Room*256+target.Position.X,y=target.Position.Y,status=scenario==2?1:0;
     if(scenario==1 && step>0){x=8;y=8;}
     machine.Write(0xD939,(byte)x);machine.Write(0xD93A,(byte)(x/256));machine.Write(0xD937,(byte)y);machine.Write(0xD934,(byte)status);machine.Write(0xD853,1);machine.Write(0xD803,(byte)timer);
     machine.CallRoutine(0xAEBD,maxInstructions:100000);bool killed=false;
     foreach(var wall in walls){wall.Step(timer,map,x,y,status);if(wall.ResetTimer)timer=0;killed|=wall.KilledPlayer;}
     bool same=machine.Memory(0xD803)==timer && killed==(machine.Memory(0xD853)==0);
     for(int i=0;i<walls.Length;i++)
     {
      same&=walls[i].State==machine.Memory((ushort)(0xDC23+i*5)) && walls[i].Y==machine.Memory((ushort)(0xDC24+i*5));
      int column=sources[i].Position.Room*32+sources[i].Position.X/8;
      for(int row=0;row<24;row++)same&=map[row][column]==machine.Memory((ushort)(0xCF00+row*96+column));
     }
     if(!same){failed++;if(samples.Count<3)samples.Add(new{Step=step,Timer=timer,NativeTimer=machine.Memory(0xD803),Killed=killed,NativeKilled=machine.Memory(0xD853)==0,States=walls.Select(w=>new{w.State,w.Y}).ToArray()});}
     timer=(timer+1)&255;updates++;
    }
    differences+=failed;results.Add(new{Pyramid=stage+1,target.Position,Scenario=scenario,Differences=failed,Samples=samples});
   }
  }
  File.WriteAllText(Path.Combine(output,"expanded-trap-audit.json"),JsonSerializer.Serialize(new{Passed=differences==0,Cases=results.Count,Updates=updates,Differences=differences,Results=results},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine($"Expanded trap walls: {results.Count} cases, {updates} updates, {differences} differences.");return differences==0?0:1;
 }
}
