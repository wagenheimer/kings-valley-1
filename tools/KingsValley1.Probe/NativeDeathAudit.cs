using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using Wagenheimer.MsxAudio.Extraction;
internal static class NativeDeathAudit
{
    public static int Run(byte[] image,string output)
    {
        var profile=DeathProfile.FromCartridge(image); bool revised=CartridgeInspectorHash(image)!="BBBB29B2B4E627E874107FAED8445843380B0414";
        var m=new MiniMsx(image) { CapturePsg=false,CaptureScc=false }; m.Boot(200_000);
        for(int f=0;f<=900;f++) { m.PressKey(8,0,f>=420&&f<480); m.Frame(30_000); } m.ReleaseAllKeys();
        int contacts=0,failures=0,musicUpdates=0,wipeUpdates=0; var samples=new List<object>();
        for(int playerStatus=0;playerStatus<=6;playerStatus++)
        for(int mummyStatus=0;mummyStatus<=8;mummyStatus++)
        foreach(int dx in new[] {-6,-5,0,4,5})
        foreach(int dy in new[] {-9,-8,0,7,8})
        foreach(int room in new[] {0,1})
        {
            m.Write(0xE164,1); m.Write(0xE16A,(byte)mummyStatus); m.Write(0xE16D,80); m.Write(0xE16F,80); m.Write(0xE170,0);
            m.Write(0xE134,(byte)playerStatus); m.Write(0xE137,(byte)(80+dy)); m.Write(0xE139,(byte)(80+dx)); m.Write(0xE13A,(byte)room); m.Write(0xE053,1);
            m.CallRoutine(revised?(ushort)0x5CA8:(ushort)0x5C84,maxInstructions:100_000);
            bool hit=profile.Contact.Touches(80+dx+256*room,80+dy,playerStatus,80,80,mummyStatus); contacts++;
            if(hit!=(m.Memory(0xE053)==0)) { failures++; if(samples.Count<10) samples.Add(new { Kind="contact",PlayerStatus=playerStatus,MummyStatus=mummyStatus,Dx=dx,Dy=dy,Room=room,Managed=hit,Native=m.Memory(0xE053)==0 }); }
        }
        var life=new PlayerLifeCycle(profile); var attempts=new List<object>();
        m.Write(0xE050,(byte)life.Reserves); m.Write(0xE049,0); m.Write(0xE04A,1); m.Write(0xE04B,0); m.Write(0xE002,64);
        for(int attempt=0;attempt<profile.InitialLives;attempt++)
        {
            life.TryDie(); m.Write(0xE000,6); m.Write(0xE001,0); m.Write(0xE053,0);
            for(int address=0xE010;address<0xE03A;address++) m.Write((ushort)address,0);
            m.CallRoutine(revised?(ushort)0x7AA9:(ushort)0x7A9E,a:29,maxInstructions:100_000);
            int ticks=0;
            while(life.State==PlayerLifeState.WaitingForDeathMusic && ticks<500)
            {
                m.CallRoutine(revised?(ushort)0x7B36:(ushort)0x7B37,maxInstructions:100_000);
                bool nativeMusicPlaying=m.Memory(0xE010)!=0;
                m.CallRoutine(0x41F5,maxInstructions:500_000); life.Step(); ticks++; musicUpdates++;
                bool equal=nativeMusicPlaying==(life.State==PlayerLifeState.WaitingForDeathMusic) && m.Memory(0xE050)==life.Reserves;
                if(life.State==PlayerLifeState.Wiping) equal &= m.Memory(0xE000)==4 && m.Memory(0xE004)==32;
                if(life.State==PlayerLifeState.GameOver) equal &= m.Memory(0xE000)==7;
                if(!equal) { failures++; if(samples.Count<10) samples.Add(new {Kind="music-gate",Attempt=attempt,Tick=ticks,NativeMusicPlaying=nativeMusicPlaying,State=life.State,NativeState=m.Memory(0xE000),Counter=m.Memory(0xE010)}); }
            }
            if(ticks!=profile.MusicTicks) failures++;
            if(life.State==PlayerLifeState.Wiping)
            {
                for(int i=0;i<768;i++) m.Vram[0x3800+i]=0x40;
                m.Write(0xE051,1); m.Write(0xE055,1); m.Write(0xE056,8);
                for(int tick=1;tick<=33;tick++)
                {
                    m.CallRoutine(0x4162,maxInstructions:1_000_000); bool restart=life.Step(); wipeUpdates++;
                    bool equal=m.Memory(0xE050)==life.Reserves && restart==(tick==33);
                    if(!restart)
                        for(int row=0;row<24;row++) for(int col=0;col<32;col++) equal &= m.Vram[0x3800+row*32+col]==(col<life.WipeColumns?0:0x40);
                    else equal &= m.Memory(0xE144)==0 && m.Memory(0xE1F2)==0 && m.Memory(0xE049)==0 && m.Memory(0xE04A)==1 && m.Memory(0xE04B)==0;
                    if(!equal) { failures++; if(samples.Count<10) samples.Add(new {Kind="wipe-restart",Attempt=attempt,Tick=tick,ManagedReserves=life.Reserves,NativeReserves=m.Memory(0xE050),Restart=restart,WipeColumns=life.WipeColumns}); }
                }
            }
            else if(life.State==PlayerLifeState.GameOver)
            {
                for(int i=0;i<profile.GameOverTiles.Length;i++) if(m.Vram[0x396B+i]!=profile.GameOverTiles[i]) failures++;
            }
            attempts.Add(new {Attempt=attempt+1,MusicTicks=ticks,State=life.State,Reserves=life.Reserves});
        }
        File.WriteAllText(Path.Combine(output,"death-audit.json"),JsonSerializer.Serialize(new {SourceSha1=CartridgeInspectorHash(image),Passed=failures==0,InitialLives=profile.InitialLives,DeathMusicTicks=profile.MusicTicks,Contacts=contacts,MusicUpdates=musicUpdates,WipeUpdates=wipeUpdates,Failures=failures,Status="Native contact, first-channel death-music gate, column wipe, reserve decrement and game-over text comparisons in MiniMsx. Door-entry playback and title return are not implemented by the lab.",Attempts=attempts,Samples=samples},new JsonSerializerOptions {WriteIndented=true}));
        Console.WriteLine($"Compared {contacts} contacts / {musicUpdates} death-music updates / {wipeUpdates} wipe updates; {failures} failed."); return failures==0?0:1;
    }
    private static string CartridgeInspectorHash(byte[] image)=>Convert.ToHexString(SHA1.HashData(image));
}
