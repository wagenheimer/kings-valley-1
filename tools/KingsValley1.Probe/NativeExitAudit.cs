using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Stages;
using KingsValley1.Extraction.Rooms;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxGraphics.Video;
internal static class NativeExitAudit
{
    public static int Run(byte[] image,string output)
    {
        var stage=NativeStageExtractor.Extract(image).Stages[0];
        var profile=ExitDoorProfile.FromCartridge(image);
        byte[] signature=[0xAF,0x32,0xF4,0xE1,0x32,0xC2,0xE1,0x21];
        int address=image.AsSpan().IndexOf(signature);
        if(address<0) throw new InvalidDataException("Native exit routine signature is missing.");
        ushort routine=(ushort)(address+0x4000);
        var machine=new MiniMsx(image) { CapturePsg=false,CaptureScc=false };
        machine.Boot(200_000);
        for(int f=0;f<=900;f++){machine.PressKey(8,0,f>=420&&f<480);machine.Frame(30_000);}
        machine.ReleaseAllKeys();
        var source=stage.Doors.Single(d=>d.Exists);
        var position=source.Position!;
        int native=0xE1C5+source.Slot*7;
        if(machine.Memory((ushort)native)!=position.Y || machine.Memory((ushort)(native+2))!=position.X)
            throw new InvalidDataException("The measured exit record does not match the stage data.");
        byte[] template=machine.Vram[..16384],regs=machine.VdpRegisters[..8];
        var tiles=NativeRoomRenderer.ReadTileTable(image);
        int[][] map=Enumerable.Range(0,24).Select(y=>Enumerable.Range(0,96).Select(x=>(int)machine.Memory((ushort)(0xE700+y*96+x))).ToArray()).ToArray();
        var actor=new ExitDoor(source,profile);
        var trace=new List<object>();int differences=0,contacts=0;
        void Native(int tick,int x,int y,int room,int status,bool cleared)
        {
            machine.Write(0xE000,5);machine.Write(0xE003,(byte)tick);
            machine.Write(0xE1F2,(byte)(cleared?4:0));machine.Write(0xE1F3,4);
            machine.Write(0xE134,(byte)status);machine.Write(0xE137,(byte)y);
            machine.Write(0xE139,(byte)x);machine.Write(0xE13A,(byte)room);
            machine.CallRoutine(routine,maxInstructions:100_000);
        }
        for(int tick=0;tick<=96;tick++)
        {
            int x=tick==4?position.X-16:0,y=tick==4?position.Y-8:0,status=tick==4?1:0;
            Native(tick,x,y,0,status,tick>0);
            bool changed=actor.Step(tick,tick>0,x,y,0,status);
            if(changed) actor.ApplyMap(map);
            int nativeStatus=machine.Memory((ushort)(native+4));
            int mapDiff=0;
            for(int yy=0;yy<24;yy++)for(int xx=0;xx<96;xx++)if(map[yy][xx]!=machine.Memory((ushort)(0xE700+yy*96+xx)))mapDiff++;
            byte[] pixels=Tms9918.DecodeScreen2(NativeRoomRenderer.BuildVram(template,regs,map,0,tiles),regs,true);
            byte[] expected=Tms9918.DecodeScreen2(machine.Vram,machine.VdpRegisters,true);
            int pixelDiff=pixels.Where((v,i)=>v!=expected[i]).Count();
            bool equal=actor.Status==nativeStatus&&mapDiff==0&&pixelDiff==0&&machine.Memory(0xE003)==(actor.TimerReset??tick);
            if(!equal)differences++;
            trace.Add(new {Tick=tick,Managed=actor.Status,Native=nativeStatus,MapDifferences=mapDiff,PixelDifferences=pixelDiff});
        }
        for(int dx=-24;dx<=24;dx++)for(int dy=-12;dy<=12;dy++)for(int room=0;room<=1;room++)for(int status=0;status<=1;status++)
        {
            machine.Write((ushort)(native+4),0x20);
            int x=position.X-16+dx,y=position.Y-8+dy;
            Native(7,x,y,room,status,true);
            var candidate=new ExitDoor(source,profile);candidate.Step(0,true,0,0,0,0);candidate.Step(1,true,0,0,0,0);candidate.Step(7,true,x,y,room,status);
            if(candidate.Status!=machine.Memory((ushort)(native+4)))differences++;
            contacts++;
        }
        byte[] stairSignature=[0x21,0x3E,0xE1,0x3A,3,0xE0,0xE6,3,0xC0,0x21,0xE0,1,0x22,0x3B,0xE1,0xCD];
        int stairAddress=image.AsSpan().IndexOf(stairSignature);
        if(stairAddress<0) throw new InvalidDataException("Native entry/exit stair routine signature is missing.");
        int transitCases=0;
        foreach(bool incoming in new[]{false,true})
        {
            int startX=position.X+(incoming?8:0),startY=position.Y-(incoming?8:0);
            var transit=new ExitTransit(new ExitDoor(source,profile),startX,startY,0,incoming);
            machine.Write(0xE000,(byte)(incoming?4:5));machine.Write(0xE130,0);
            machine.Write(0xE136,(byte)(incoming?1:2));machine.Write(0xE137,(byte)startY);
            machine.Write(0xE138,0);machine.Write(0xE139,(byte)startX);machine.Write(0xE13A,0);
            machine.Write(0xE13F,1);machine.Write(0xE144,0);machine.Write(0xE0B1,(byte)(position.X+16));
            for(int tick=0;tick<40;tick++)
            {
                machine.Write(0xE003,(byte)tick);
                machine.CallRoutine((ushort)(stairAddress+0x4000),maxInstructions:100_000);
                transit.Step(tick,false);transitCases++;
                bool equal=transit.X==machine.Memory(0xE139) && transit.Y==machine.Memory(0xE137)
                    && transit.Fraction==machine.Memory(0xE138)
                    && (!transit.Visible || transit.Frame==machine.Memory(0xE13F))
                    && machine.Memory(0xE003)==(transit.TimerReset??tick);
                if(!equal) differences++;
                if(!transit.Walking) break;
            }
        }
        bool alternate=NativeStageExtractor.Extract(image).SourceSha1=="bbbb29b2b4e627e874107faed8445843380b0414";
        var secondStage=NativeStageExtractor.Extract(image).Stages[1];
        machine.Write(0xE000,4);machine.Write(0xE055,2);
        machine.CallRoutine(alternate?(ushort)0x4FC9:(ushort)0x4FEE,maxInstructions:500_000);
        machine.CallRoutine(alternate?(ushort)0x6A90:(ushort)0x6AA3,maxInstructions:500_000);
        machine.CallRoutine(alternate?(ushort)0x57DA:(ushort)0x57FF,maxInstructions:500_000);
        int[][] before=Enumerable.Range(0,24).Select(y=>Enumerable.Range(0,96).Select(x=>(int)machine.Memory((ushort)(0xE700+y*96+x))).ToArray()).ToArray();
        var completion=new ItemCollection(secondStage.Objects,before,before,new PickupRules(5,17,1,9));completion.RemoveRotatingDoors();
        for(int slot=0;slot<4;slot++) machine.Write((ushort)(0xE1C5+slot*7+4),0);
        machine.Write(0xE000,5);machine.Write(0xE134,0);machine.Write(0xE13A,0);
        byte gemCount=(byte)secondStage.Objects.Count(o=>o.Kind=="gem");machine.Write(0xE1F2,gemCount);machine.Write(0xE1F3,gemCount);
        machine.CallRoutine(routine,maxInstructions:100_000);
        int completionMapDifferences=0;
        for(int y=0;y<24;y++)for(int x=0;x<96;x++)if(completion.Map[y][x]!=machine.Memory((ushort)(0xE700+y*96+x)))completionMapDifferences++;
        differences+=completionMapDifferences;
        File.WriteAllText(Path.Combine(output,"exit-audit.json"),JsonSerializer.Serialize(new {Passed=differences==0,Routine=routine,Differences=differences,Contacts=contacts,TransitCases=transitCases,CompletionMapDifferences=completionMapDifferences,Trace=trace},new JsonSerializerOptions {WriteIndented=true}));
        return differences==0?0:1;
    }
}
