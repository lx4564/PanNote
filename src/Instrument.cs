using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PanNote
{
    // Internal indices always run from low pitch to high. The bottom row is not sorted.
    internal sealed class Instrument
    {
        public static readonly Instrument Pan = new Instrument("九音手碟", "PAN1", Song.DefaultKeys,
            Song.Pitches, Song.Labels, new[]{"低6","3","4","5","6","7","高1","高2","高3"});
        public static readonly Instrument Tian = new Instrument("天钿变声器", "PAN2 TIAN15", "BNMFGHJKCVRTYUI",
            new[]{55,57,59,60,62,64,65,67,69,71,72,74,76,77,79},
            new[]{"G3","A3","B3","C4","D4","E4","F4","G4","A4","B4","C5","D5","E5","F5","G5"},
            new[]{"低5","低6","低7","1","2","3","4","5","6","7","高1","高2","高3","高4","高5"});
        public readonly string Name, Header, Keys;
        public readonly int[] Notes;
        public readonly string[] Labels, Degrees;
        public int Count {get{return Keys.Length;}}
        public bool IsTian {get{return this==Tian;}}
        public Instrument Other {get{return IsTian?Pan:Tian;}}
        Instrument(string name,string header,string keys,int[] notes,string[] labels,string[] degrees){
            Name=name;Header=header;Keys=keys;Notes=notes;Labels=labels;Degrees=degrees;
        }
        public bool Valid(string mapping){
            return mapping!=null && mapping.Length==Count && mapping.All(c=>c>='A'&&c<='Z') && mapping.Distinct().Count()==Count;
        }
        public static readonly int[] Grid={10,11,12,13,14, 3,4,5,6,7, 8,9,0,1,2};
        // Estimate only. The user must confirm the positions or set the grid corners.
        public static Point[] Estimate(Size size) {
            int dx=(int)Math.Round(Math.Min(size.Width*.09,size.Height*.16));
            return GridFrom(new Point(size.Width/2-2*dx,(int)Math.Round(size.Height*.14)),
                            new Point(size.Width/2+2*dx,(int)Math.Round(size.Height*.52)));
        }
        public static Point[] GridFrom(Point r,Point m) {
            var result=new Point[15];
            for(int i=0;i<15;i++)
                result[Grid[i]]=new Point(r.X+(int)Math.Round((m.X-r.X)*(i%5)/4.0),
                                          r.Y+(int)Math.Round((m.Y-r.Y)*(i/5)/2.0));
            return result;
        }
        public IEnumerable<Song> Examples(){
            if(!IsTian)return Song.Demos();
            var scale=new Song("十五音 · 逐键试音","从低音 5 到高音 5","",this);
            for(int i=0;i<Count;i++)scale.Hits.Add(new Hit(i*470,i,330));
            var rows=new Song("三排定位 · 从左到右","上排、中排、下排","",this);
            for(int i=0;i<Count;i++)rows.Hits.Add(new Hit(i*420+i/5*400,Grid[i],260));
            return new[]{scale,rows,Song.ReadKeys("BPM=84\nF:0@2 H:0@2 K:2@2 -:1 G:0@2 J:0@2 C:2@2","长音与和弦练习",84,this)};
        }
    }
}
