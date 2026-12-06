using KingsValley1.Extraction.Stages;
namespace KingsValley1.Extraction.Gameplay;
/// <summary>Rotating-door frames and collision-map orientation, from the cartridge or the expanded disk routine.</summary>
public sealed class RotatingDoorAction(NativeObject source,RotatingDoorProfile profile)
{
 private readonly int _x=source.Position.Room*32+source.Position.X/8,_y=source.Position.Y/8;
 private readonly int _height=((source.RawBytes[0]>>1)&3)+2;
 private int _direction=(source.RawBytes[2]&1)==0?8:4,_frame;
 public bool Active {get;private set;}
 public Dictionary<(int X,int Y),byte> VisualTiles {get;}=[];
 public RotatingDoorSnapshot Capture()=>new(_direction,_frame,Active,VisualTileCodec.Encode(VisualTiles));
 public void Restore(RotatingDoorSnapshot s){_direction=s.Direction;_frame=s.Frame;Active=s.Active;VisualTileCodec.Decode(s.VisualTiles,VisualTiles);}
 public bool Request(int x,int y,int facing)
 {
  int expectedX=source.Position.X+((facing&1)!=0?8:-8);
  bool sameX=profile.ComparesRoom?x==source.Position.Room*256+expectedX:(x&255)==(expectedX&255);
  if(Active || !sameX || y!=source.Position.Y+(source.RawBytes[0]&6)*4)return false;
  Active=true;_frame=0;return true;
 }
 public bool Step(int tick,int[][] map)
 {
  if(!Active || (tick&7)!=0)return false;
  int frame=_frame++;
  if(frame==5)
  {
   Active=false;_direction^=12;VisualTiles.Clear();int tile=(_direction&4)==0?0x50:0x52;
   for(int row=0;row<_height;row++){map[_y+row][_x]=tile;map[_y+row][_x+1]=tile+1;}
   return true;
  }
  int offset=_direction==8?frame*8:32-frame*8;
  for(int row=0;row<_height;row++)for(int col=0;col<2;col++)VisualTiles[(_x+col,_y+row)]=profile.Patterns[offset+row*2+col];
  return true;
 }
}
