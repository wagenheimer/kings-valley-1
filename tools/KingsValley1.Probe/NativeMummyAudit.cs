using System.Text.Json;
using System.Security.Cryptography;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;
using KingsValley1.Extraction.Stages;
using Wagenheimer.MsxAudio.Extraction;
internal static class NativeMummyAudit
{
    public static int Run(byte[] image,string output)
    {
        var profile=MummyProfile.FromCartridge(image); bool revised=profile.Revised;
        var m=new MiniMsx(image) { CapturePsg=false,CaptureScc=false }; m.Boot(200_000);
        for(int f=0;f<=900;f++) { m.PressKey(8,0,f>=420&&f<480); m.Frame(30_000); } m.ReleaseAllKeys();
        byte[] readI=[0xED,0x57,0x32,0x10,0xD0,0xC9]; for(int i=0;i<readI.Length;i++) m.Write((ushort)(0xD000+i),readI[i]); m.CallRoutine(0xD000); int interruptPage=m.Memory(0xD010);
        int scenarios=0,steps=0,failures=0,hitCases=0; var samples=new List<object>(); var states=new HashSet<int>();
        foreach(string scenario in new[] { "spawn","walk-right","walk-left","wall","trapped","fall","gap","ceiling","player-above","player-below","stair-up","stair-down","hit","surprise-left","surprise-right","room-chase-left","room-chase-right","vertical-player-jump","player-stairs" })
        for(int type=0;type<5;type++)
        {
            int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[11],0x12); Array.Fill(map[22],0x14); Array.Fill(map[23],0x14);
            for(int row=0;row<24;row++) map[row][0]=map[row][31]=0x12;
            int x=100,y=scenario=="fall"?40:72, control=scenario=="walk-left"?4:8,status=scenario=="spawn"?4:scenario=="hit"?6:0,timer=scenario=="spawn"?16:scenario=="hit"?34:5,frame=scenario=="spawn"?0:2;
            if(scenario=="wall") map[9][18]=map[10][18]=0x12;
            if(scenario=="trapped") { x=100; map[9][12]=map[10][12]=map[9][14]=map[10][14]=0x12; }
            if(scenario=="gap") for(int column=16;column<22;column++) map[11][column]=0;
            if(scenario=="ceiling") { Array.Fill(map[7],0x12); map[9][18]=map[10][18]=0x12; }
            if(scenario.StartsWith("stair-"))
            {
                int[][] terrain=Enumerable.Range(0,22).Select(_=>new int[32]).ToArray(); Array.Fill(terrain[15],0x12);
                for(int row=0;row<22;row++) terrain[row][0]=terrain[row][31]=0x12;
                for(int col=11;col<32;col++) terrain[7][col]=0x12;
                map=NativeRoomAssembler.Assemble(new NativeStage(0,0,32,[0,0x30],terrain,[],[new("stair",[112,33],new(112,32,0))])).Compose();
                x=scenario=="stair-up"?28:84; y=scenario=="stair-up"?104:40; control=scenario=="stair-up"?9:6;
            }
            if(scenario.StartsWith("surprise-") || scenario.StartsWith("room-chase-"))
            {
                x=scenario is "surprise-left" or "room-chase-left"?296:100;
                if(scenario=="surprise-right") x=200;
                for(int row=0;row<24;row++) { map[row][31]=0; map[row][63]=0x12; for(int col=64;col<96;col++) map[row][col]=0x14; }
                Array.Fill(map[11],0x12);
            }
            if(scenario=="vertical-player-jump") { Array.Fill(map[7],0x12); map[9][18]=map[10][18]=0x12; }
            int playerX=scenario=="walk-left"?40:scenario=="surprise-right"?296:scenario=="room-chase-left"?100:scenario=="room-chase-right"?450:200,playerY=scenario=="player-above"?32:scenario=="player-below"?112:72;
            int playerStatus=scenario=="player-stairs"?3:scenario=="vertical-player-jump"?1:0,playerJumpControl=scenario=="vertical-player-jump"?16:0;
            for(int row=0;row<24;row++) for(int col=0;col<96;col++) m.Write((ushort)(0xE700+row*96+col),(byte)map[row][col]);
            for(int a=0xE16A;a<0xE16A+22;a++) m.Write((ushort)a,0);
            m.Write(0xE164,1); m.Write(0xE16A,(byte)status); m.Write(0xE16B,(byte)control); m.Write(0xE16D,(byte)y); m.Write(0xE16F,(byte)x); m.Write(0xE170,(byte)(x/256)); m.Write(0xE171,(byte)(profile.Types[type]&240)); m.Write(0xE175,(byte)frame); m.Write(0xE17B,(byte)timer); m.Write(0xE17E,(byte)type);
            m.Write(0xE14E,(byte)y); m.Write(0xE14F,(byte)((x&248)|(x/256))); m.Write(0xE150,(byte)type); m.Write(0xE0C8,224); m.Write(0xE0CB,(byte)(profile.Types[type]&15));
            m.Write(0xE000,5); m.Write(0xE134,(byte)playerStatus); m.Write(0xE137,(byte)playerY); m.Write(0xE139,(byte)playerX); m.Write(0xE13A,(byte)(playerX/256)); m.Write(0xE143,(byte)playerJumpControl);
            var actor=new MummyActor(map,profile,x,y,type,status,timer,control,frame); scenarios++;
            for(int step=0;step<900;step++)
            {
                var writes=new List<object>(); var reads=new List<int>();
                m.RamReadHook=(address,pc)=> { if(address>=0xE700 && address<0xF000 && reads.Count<100) reads.Add(address); };
                m.RamWriteHook=(address,value,pc)=> { if(address==0xE16B || address is >=0xE166 and <=0xE169) writes.Add(new { Address=address,Value=value,Pc=pc }); };
                m.Write(0xE003,(byte)step); m.CallRoutine(revised?(ushort)0x6F64:(ushort)0x6F5C,maxInstructions:100_000);
                m.RamWriteHook=null; m.RamReadHook=null;
                actor.Step(step&255,playerX,playerY,playerStatus,interruptPage,playerJumpControl); steps++; states.Add(actor.Status);
                bool equal=actor.Status==m.Memory(0xE16A) && actor.Control==m.Memory(0xE16B) && actor.Facing==m.Memory(0xE16C) && actor.Y==m.Memory(0xE16D) && actor.Fraction==m.Memory(0xE16E) && actor.X==m.Memory(0xE16F)+256*m.Memory(0xE170) && actor.Frame==m.Memory(0xE175) && actor.Timer==m.Memory(0xE17B) && actor.Stress==m.Memory(0xE17F) && actor.RelativeHeight==m.Memory(0xE17A) && actor.StairDirection==m.Memory(0xE179) && (actor.Visible && actor.X/256==playerX/256)==(m.Memory(0xE0C8)!=224);
                if(actor.Visible && actor.X/256==playerX/256) equal &= actor.SpriteY==m.Memory(0xE0C8)+1 && (actor.X&255)==m.Memory(0xE0C9) && actor.Pattern==m.Memory(0xE0CA);
                if(!equal)
                {
                    failures++; if(samples.Count<16) samples.Add(new { Kind="motion",Reads=reads.Select(address=>new { Address=address,Value=m.Memory((ushort)address) }).ToArray(),Writes=writes,Search=Enumerable.Range(0,4).Select(i=>(int)m.Memory((ushort)(0xE166+i))).ToArray(),Scenario=scenario,Type=type,Step=step,Managed=new { actor.Status,actor.Control,actor.Facing,actor.X,actor.Y,actor.Fraction,actor.Frame,actor.Timer,actor.Stress,actor.RelativeHeight,actor.StairDirection,actor.Visible,actor.SpriteY,actor.Pattern },Native=Enumerable.Range(0,22).Select(i=>(int)m.Memory((ushort)(0xE16A+i))).ToArray(),Sprite=Enumerable.Range(0,4).Select(i=>(int)m.Memory((ushort)(0xE0C8+i))).ToArray() }); break;
                }
            }
        }
        foreach(int state in Enumerable.Range(0,9))
        foreach(int dx in new[] {-17,-16,-8,-7,-1,0,7,8,16,17})
        foreach(int dy in new[] {-17,-16,-8,-7,-1,0,7,8,16,17})
        foreach(int room in new[] {0,1})
        {
            int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); var actor=new MummyActor(map,profile,80,83,0,state,5,8,2);
            for(int a=0xE16A;a<0xE16A+22;a++) m.Write((ushort)a,0);
            m.Write(0xE0C8,82); m.Write(0xE164,1); m.Write(0xE16A,(byte)state); m.Write(0xE16B,8); m.Write(0xE16D,83); m.Write(0xE16F,80); m.Write(0xE17B,5); m.Write(0xE175,2);
            m.Write(0xE262,0); m.Write(0xE266,(byte)(83+dy)); m.Write(0xE268,(byte)(80+dx)); m.Write(0xE269,(byte)room);
            m.Write(0xE049,0); m.Write(0xE04A,0); m.Write(0xE04B,0);
            m.CallRoutine(revised?(ushort)0x5B48:(ushort)0x5B27,maxInstructions:100_000); bool hit=actor.TryKnifeHit(80+dx+room*256,83+dy); hitCases++;
            bool equal=actor.SpriteY==m.Memory(0xE0C8)+1 && actor.Status==m.Memory(0xE16A) && actor.Y==m.Memory(0xE16D) && actor.Control==m.Memory(0xE16B) && actor.Timer==m.Memory(0xE17B) && m.Memory(0xE049)==0 && m.Memory(0xE04A)==(hit?1:0) && m.Memory(0xE04B)==0;
            if(!equal) { failures++; if(samples.Count<24) samples.Add(new { Kind="hit",State=state,Dx=dx,Dy=dy,Room=room,Hit=hit,Managed=new { actor.Status,actor.Y,actor.Timer,actor.Control },Native=new { Status=m.Memory(0xE16A),Y=m.Memory(0xE16D),Timer=m.Memory(0xE17B),Control=m.Memory(0xE16B),Score=m.Memory(0xE04A) } }); }
        }
        int combatScenarios=0,combatSteps=0;
        foreach(int facing in new[] {1,2})
        for(int type=0;type<5;type++)
        {
            int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[14],0x12);
            for(int row=0;row<24;row++) { map[row][0]=map[row][31]=0x12; for(int col=0;col<96;col++) m.Write((ushort)(0xE700+row*96+col),(byte)map[row][col]); }
            int targetX=facing==2?160:64; var actor=new MummyActor(map,profile,targetX,72,type,status:7,timer:3,control:8,frame:2);
            for(int i=0;i<22;i++) m.Write((ushort)(0xE16A+i),0);
            m.Write(0xE164,1); m.Write(0xE16A,7); m.Write(0xE16B,8); m.Write(0xE16D,72); m.Write(0xE16F,(byte)targetX); m.Write(0xE17B,3);
            for(int i=0;i<17;i++) m.Write((ushort)(0xE264+i),0);
            m.Write(0xE263,1); m.Write(0xE262,0); m.Write(0xE264,4); m.Write(0xE265,(byte)facing);
            m.Write(0xE136,(byte)facing); m.Write(0xE137,72); m.Write(0xE138,0); m.Write(0xE139,100); m.Write(0xE13A,0);
            m.Write(0xE049,0); m.Write(0xE04A,0); m.Write(0xE04B,0);
            var flight=new KnifeFlight(map,KnifeProfile.FromCartridge(image),100,72,0,facing); int score=0; combatScenarios++;
            for(int step=0;step<400;step++)
            {
                m.Write(0xE003,(byte)step); m.CallRoutine(revised?(ushort)0x57FF:(ushort)0x57DA,maxInstructions:100_000);
                flight.Step(step,(x,y)=> { if(!actor.TryKnifeHit(x,y)) return false; score+=100; return true; }); combatSteps++;
                bool equal=flight.Status==m.Memory(0xE264) && flight.X==m.Memory(0xE268)+256*m.Memory(0xE269) && flight.Y==m.Memory(0xE266) && flight.Facing==m.Memory(0xE265) && actor.Status==m.Memory(0xE16A) && actor.Timer==m.Memory(0xE17B) && score==m.Memory(0xE04A)*100;
                if(!equal) { failures++; if(samples.Count<24) samples.Add(new {Kind="combat",Facing=facing,Type=type,Step=step,Score=score,Managed=new {flight.Status,flight.X,flight.Y,flight.Facing,MummyStatus=actor.Status,actor.Timer},Native=new { Status=m.Memory(0xE264),X=m.Memory(0xE268),Y=m.Memory(0xE266),Facing=m.Memory(0xE265),MummyStatus=m.Memory(0xE16A),Timer=m.Memory(0xE17B),Score=m.Memory(0xE04A)*100 } }); break; }
                if(flight.Status==1) break;
            }
            if(score!=100) { failures++; if(samples.Count<24) samples.Add(new {Kind="missing-hit",Facing=facing,Type=type,Score=score}); }
        }
        File.WriteAllText(Path.Combine(output,"mummy-audit.json"),JsonSerializer.Serialize(new { SourceSha1=Convert.ToHexString(SHA1.HashData(image)),Passed=failures==0,Scenarios=scenarios,Steps=steps,HitCases=hitCases,CombatScenarios=combatScenarios,CombatSteps=combatSteps,Failures=failures,InterruptPage=interruptPage,States=states.Order().ToArray(),Status="Controlled native mummy and knife-hit comparisons in MiniMsx; independent hardware validation pending.",Samples=samples },new JsonSerializerOptions {WriteIndented=true}));
        Console.WriteLine($"Compared {scenarios} mummy scenarios / {steps} updates / {hitCases} knife contacts / {combatScenarios} flight-hit scenarios; {failures} failed."); return failures==0?0:1;
    }
}
