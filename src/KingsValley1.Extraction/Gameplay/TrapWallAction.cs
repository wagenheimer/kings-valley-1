using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Gameplay;

/// <summary>Expanded native falling-wall states, measured at $AEBD..$AF8C.</summary>
public sealed class TrapWallAction(NativeObject source)
{
 public int State {get;private set;}
 public int Y {get;private set;}=source.Position.Y;
 public bool ResetTimer {get;private set;}
 public bool KilledPlayer {get;private set;}
 public TrapWallSnapshot Capture()=>new(State,Y);
 public void Restore(TrapWallSnapshot s){State=s.State;Y=s.Y;ResetTimer=false;KilledPlayer=false;}
 private int Column=>source.Position.Room*32+source.Position.X/8;
 public bool Step(int tick,int[][] map,int playerX,int playerY,int playerStatus)
 {
  ResetTimer=false;KilledPlayer=false;
  if(State==0)
  {
   if(playerX!=source.Position.Room*256+source.Position.X || playerY!=Y)return false;
   int row=Y/8,empty=0;
   while(row>=1 && map[row][Column]==0){empty++;row--;}
   if(row==0)map[row][Column]=0x12;
   Y=(Y-(empty*8-4))&255;State=1;ResetTimer=true;return true;
  }
  if(State!=1 || (tick&31)!=0)return false;
  Y=(Y+4)&255;int cell=map[Y/8][Column];
  if((Y&7)==0 && cell!=0)
  {
   if((cell&0xF0)!=0x10){Y=(Y-4)&255;return false;}
   State=2;map[Y/8][Column]=cell==0x14?0x14:0x13;return true;
  }
  map[Y/8][Column]=(Y&7)==0?0x1A:0x19;
  if(playerStatus==0)
   foreach(int offset in new[]{5,11})
   {
    int x=playerX+offset;
    if(x>=0 && x<768 && playerY>=0 && playerY<192 && map[playerY/8][x/8] is 0x19 or 0x1A)KilledPlayer=true;
   }
  return true;
 }
}
