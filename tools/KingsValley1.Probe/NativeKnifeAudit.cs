using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;
using KingsValley1.Extraction.Rooms;
internal static class NativeKnifeAudit
{
    public static int Run(byte[] image,string output)
    {
        var tiles=NativeRoomRenderer.ReadTileTable(image);
        var profile=KnifeProfile.FromCartridge(image); bool revised=profile.Revised;
        var m=new MiniMsx(image) { CapturePsg=false,CaptureScc=false }; m.Boot(200_000);
        for(int f=0;f<=900;f++) { m.PressKey(8,0,f>=420&&f<480); m.Frame(30_000); } m.ReleaseAllKeys();
        int cases=0,steps=0,failures=0; var samples=new List<object>();
        foreach(string scenario in new[] { "clear","brick","door","knife","gem","sparkle","pickaxe","stairs","failed-launch" })
        foreach(int facing in new[] { 1,2 })
        foreach(int phase in new[] { 0,1,2,3 })
        {
            int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[14],0x12);
            for(int y=0;y<24;y++) map[y][0]=map[y][31]=0x12;
            int obstacle=scenario switch { "brick"=>0x12,"door"=>0x51,"knife"=>0x30,"gem"=>0x45,"sparkle"=>0x41,"pickaxe"=>0x80,"stairs"=>0x21,_=>0 };
            if(obstacle!=0) for(int y=9;y<=13;y++) map[y][facing==1?6:20]=obstacle;
            for(int row=0;row<24;row++) for(int col=0;col<96;col++) m.Write((ushort)(0xE700+row*96+col),(byte)map[row][col]);
            m.Write(0xE164,1); m.Write(0xE16A,4); m.Write(0xE263,1); m.Write(0xE262,0); m.Write(0xE13A,0); m.Write(0xE136,(byte)facing); m.Write(0xE137,72); m.Write(0xE138,0); m.Write(0xE139,100); m.Write(0xE0EC,224);
            for(int i=0;i<17;i++) m.Write((ushort)(0xE264+i),0);
            bool failed=scenario=="failed-launch";
            m.Write(0xE264,(byte)(failed?7:4)); m.Write(0xE265,(byte)facing);
            if(failed) { m.Write(0xE266,64); m.Write(0xE268,104); }
            m.CallRoutine(revised?(ushort)0x5D54:(ushort)0x5D31,de:0xE760,maxInstructions:500_000);
            var flight=new KnifeFlight(map,profile,100,72,0,facing,failed); cases++;
            for(int step=0;step<600;step++)
            {
                int tick=(step+phase)&255; m.Write(0xE003,(byte)tick); m.CallRoutine(revised?(ushort)0x57FF:(ushort)0x57DA,maxInstructions:100_000); flight.Step(tick); steps++;
                bool equal=flight.Status==m.Memory(0xE264) && flight.Facing==m.Memory(0xE265) && flight.X==m.Memory(0xE268)+256*m.Memory(0xE269) && flight.Y==m.Memory(0xE266) && flight.Fraction==m.Memory(0xE267) && flight.Counter==m.Memory(0xE26D) && flight.Backing==m.Memory(0xE26E) && flight.BackingRight==m.Memory(0xE26F);
                equal &= flight.SpriteVisible==(m.Memory(0xE0EC)!=224);
                if(flight.SpriteVisible) equal &= flight.SpriteX%256==m.Memory(0xE0ED) && flight.SpriteY==m.Memory(0xE0EC)+1 && flight.SpritePattern==m.Memory(0xE0EE);
                if(flight.Status==1) equal &= map[flight.Y/8][flight.X/8]==m.Memory((ushort)(0xE700+flight.Y/8*96+flight.X/8));
                int visualDifferences=0; byte[] vram=m.Vram;
                for(int row=1;row<=22;row++) for(int col=0;col<32;col++)
                {
                    byte expected=flight.VisualTiles.TryGetValue((col,row),out byte pattern)?pattern:tiles[map[row][col]];
                    if(vram[0x3800+row*32+col]!=expected) visualDifferences++;
                }
                equal &= visualDifferences==0;
                if(!equal)
                {
                    failures++; if(samples.Count<10) samples.Add(new { Kind="flight",VisualDifferences=visualDifferences,Scenario=scenario,Facing=facing,Phase=phase,Step=step,Managed=new { flight.Status,flight.X,flight.Y,flight.Fraction,flight.Facing,flight.Counter,flight.Backing,flight.BackingRight,flight.SpriteVisible,flight.SpriteX,flight.SpriteY,flight.SpritePattern },Native=Enumerable.Range(0,17).Select(i=>(int)m.Memory((ushort)(0xE264+i))).ToArray(),Sprite=Enumerable.Range(0,4).Select(i=>(int)m.Memory((ushort)(0xE0EC+i))).ToArray() }); break;
                }
                if(flight.Status==1) break;
            }
        }
        foreach(int obstacle in new[] { 0,0x12,0x51,0x30,0x40,0x80 })
        foreach(int facing in new[] { 1,2 })
        for(int offset=0;offset<8;offset++)
        foreach(bool ceiling in new[] { false,true })
        foreach(bool opening in new[] { false,true })
        {
            int x=96+offset; int[][] map=Enumerable.Range(0,24).Select(_=>new int[96]).ToArray(); Array.Fill(map[11],0x12);
            int lead=(x+(facing==1?-1:18))/8; map[9][lead]=obstacle; if(ceiling) map[8][lead]=0x12;
            for(int row=0;row<24;row++) for(int col=0;col<96;col++) m.Write((ushort)(0xE700+row*96+col),(byte)map[row][col]);
            for(int a=0xE130;a<=0xE160;a++) m.Write((ushort)a,0);
            m.Write(0xE000,5); m.Write(0xE136,(byte)facing); m.Write(0xE137,72); m.Write(0xE139,(byte)x); m.Write(0xE13B,168); m.Write(0xE13F,1); m.Write(0xE144,16); m.Write(0xE261,0); m.Write(0xE263,1); m.Write(0xE264,2);
            foreach(ushort address in new ushort[] {0xE1C9,0xE1D0,0xE1D7,0xE1DE}) m.Write(address,0);
            if(opening) m.Write(0xE1D0,0x30);
            var action=new KnifeThrowAction(map,profile); bool started=action.TryStart(x,72,facing,opening); cases++;
            for(int step=0;step<=21;step++)
            {
                m.Write(0xE008,(byte)(step==0?16:0)); m.Write(0xE009,(byte)(step==0?16:0)); m.CallRoutine(0x4C59,maxInstructions:100_000); if(step>0) action.Update(); steps++;
                bool equal=started==(step==0?m.Memory(0xE134)==4:true);
                if(started) equal &= action.Wait==m.Memory(0xE145) && action.Frame==m.Memory(0xE13F) && action.FailedLaunch==(m.Memory(0xE131)!=0) && action.Complete==(m.Memory(0xE134)==0) && m.Memory(0xE144)==(action.Complete?0:16);
                if(!equal) { failures++; if(samples.Count<10) samples.Add(new { Kind="throw",Opening=opening,Obstacle=obstacle,Facing=facing,Offset=offset,Ceiling=ceiling,Step=step,Started=started,Managed=new { action.Wait,action.Frame,action.FailedLaunch,action.Complete },Native=new { Status=m.Memory(0xE134),Wait=m.Memory(0xE145),Frame=m.Memory(0xE13F),Failed=m.Memory(0xE131) } }); break; }
                if(!started) break;
            }
        }
        File.WriteAllText(Path.Combine(output,"knife-audit.json"),JsonSerializer.Serialize(new { SourceSha1=Convert.ToHexString(SHA1.HashData(image)),Passed=failures==0,Cases=cases,Steps=steps,Failures=failures,Status="Controlled native throw and knife-state comparisons in MiniMsx; no active mummy collision or independent hardware validation.",Samples=samples },new JsonSerializerOptions { WriteIndented=true }));
        Console.WriteLine($"Compared {cases} knife scenarios / {steps} updates; {failures} failed."); return failures==0?0:1;
    }
}
