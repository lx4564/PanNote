using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PanNote
{
    internal static class Style
    {
        public static Color Hex(int c) {return Color.FromArgb(255,Color.FromArgb(c));}
        public static readonly Color Base=Hex(0x10121D),Card=Hex(0x1B1E2D),Fill=Hex(0x292D42),Ink=Hex(0xF5F6FF),
            Slate=Hex(0xA8AEC9),Mint=Hex(0x64E9CE),Lilac=Hex(0xB5ACFF),Violet=Hex(0x7060E8),Peach=Hex(0xFFAB97);
        public static Font Face(float size,bool bold=false) {
            return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);
        }
        public static string Time(int ms) {return (ms/60000).ToString("00")+":"+(ms/1000%60).ToString("00");}
        public static GraphicsPath Shape(float x,float y,float w,float h,float r) {
            var p=new GraphicsPath(); float n=Math.Min(2*r,Math.Min(w,h));
            p.AddArc(x,y,n,n,180,90);p.AddArc(x+w-n,y,n,n,270,90);
            p.AddArc(x+w-n,y+h-n,n,n,0,90);p.AddArc(x,y+h-n,n,n,90,90);p.CloseFigure();return p;
        }
        public static void Box(Graphics g,Color c,float x,float y,float w,float h,float r) {
            using(var b=new SolidBrush(c)) using(var p=Shape(x,y,w,h,r)) g.FillPath(b,p);
        }
        public static void Caption(Graphics g,string text,Color c,float size,float x,float y,bool bold=true) {
            using(var b=new SolidBrush(c))
            using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(text,f,b,x,y,fmt);
        }
        public static Color Rank(int n) {return n>=90?Mint:n>=70?Lilac:Peach;}
    }
    internal sealed class Tile:Panel {
        public Color Surface=Style.Card;
        public int Radius=16;
        public Tile(){DoubleBuffered=true;BackColor=Style.Base;}
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Style.Box(e.Graphics,Surface,0,0,Width-1,Height-1,Radius*e.Graphics.DpiX/96f);
        }
    }
    internal sealed class KeyButton:Button {
        bool over;
        public Color Surface=Style.Fill;
        public string Glyph="";
        public KeyButton(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
            ForeColor=Style.Ink;Font=Style.Face(9.5f,true);DoubleBuffered=true;
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics; float s=g.DpiX/96f;
            g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            Color surface=Enabled?Surface:Style.Hex(0x242739);
            Color fg=Enabled?ForeColor:Style.Hex(0x868DA9);
            Style.Box(g,surface,0,0,Width-1,Height-1,9*s);
            if(Enabled&&(over||Focused&&ShowFocusCues)) Style.Box(g,Color.FromArgb(32,Color.White),0,0,Width-1,Height-1,9*s);
            var r=ClientRectangle;
            if(Glyph!="") {
                int glyphWidth=(int)(20*s);
                var width=TextRenderer.MeasureText(Text,Font).Width;
                int x=Math.Max(1,(Width-width-glyphWidth)/2);
                using(var f=new Font("Segoe MDL2 Assets",11))
                    TextRenderer.DrawText(g,Glyph,f,new Rectangle(x,0,glyphWidth,Height),fg,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
                r.X+=glyphWidth; r.Width-=glyphWidth;
            }
            TextRenderer.DrawText(g,Text,Font,r,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        }
    }

    internal sealed class Board:Control {
        public Song Song;
        public int Now;
        public bool Running;
        public string Mapping=PanNote.Song.DefaultKeys;
        public Action<int> PlayPad;
        public Board(){DoubleBuffered=true;BackColor=Style.Card;Cursor=Cursors.Hand;}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left || PlayPad==null || Width<=0||Height<=0)return;
            int x=(int)(e.X*666f/Width),y=(int)(e.Y*207f/Height);
            if(Mapping.Length==15){
                if(x<13||x>=653||y<11||y>=194||(x-13)%128>120||(y-11)%61>53)return;
                PlayPad(Instrument.Grid[(y-11)/61*5+(x-13)/128]);
            }else if(x>=9 && x<657 && y>=151 && y<=197)PlayPad((x-9)/72);
        }
        void DrawGrid(Graphics g){
            var lit=new bool[15];
            var next=new int[15];
            if(Song!=null)foreach(var h in Song.Hits){
                int delta=h.Time-Now;
                if(delta>1800)break;
                if(delta<=0 && Running && -delta<Math.Max(145,h.Length))lit[h.Pad]=true;
                else if(delta>=0 && next[h.Pad]==0)next[h.Pad]=Math.Max(1,1800-delta);
            }
            for(int i=0;i<15;i++){
                int k=Instrument.Grid[i];
                float x=13+128*(i%5),y=11+61*(i/5);
                Color tint=k>=10?Style.Lilac:k<3?Style.Peach:Style.Mint;
                var fg=lit[k]?Style.Base:Style.Ink;
                Style.Box(g,lit[k]?tint:Color.FromArgb(23,255,255,255),x,y,120,53,10);
                Style.Box(g,lit[k]?Color.FromArgb(35,0,0,0):Color.FromArgb(34,tint),x+9,y+9,35,35,9);
                Style.Caption(g,Mapping[k].ToString(),lit[k]?Style.Base:tint,18,x+26,y+26);
                Style.Caption(g,Instrument.Tian.Degrees[k],fg,16,x+70,y+26);
                Style.Caption(g,Instrument.Tian.Labels[k],lit[k]?Style.Base:Style.Slate,11,x+100,y+27,false);
                if(next[k]>0)Style.Box(g,tint,x+8,y+48,Math.Max(2,104f*next[k]/1800),3,1);
            }
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(Width/666f,Height/207f);
            using(var path=Style.Shape(0,0,665,206,15))
            using(var brush=new LinearGradientBrush(new Rectangle(0,0,666,207),Style.Hex(0x312D59),Style.Hex(0x142739),18f)){
                g.FillPath(brush,path);g.SetClip(path);
            }
            if(Mapping.Length==15){DrawGrid(g);return;}
            using(var pen=new Pen(Color.FromArgb(25,191,201,255))) {
                for(int i=1;i<9;i++) g.DrawLine(pen,9+72*i,4,9+72*i,146);
                for(int ms=500-Now%500;ms<3000;ms+=500) g.DrawLine(pen,9,139-ms*.047f,657,139-ms*.047f);
            }
            bool[] hot=new bool[9];
            if(Song!=null) foreach(var h in Song.Hits) {
                int d=h.Time-Now;
                if(d>3000) break;
                if(d<0){if(Running && d>=-145) hot[h.Pad]=true;continue;}
                float x=45+72*h.Pad,y=139-d*.047f;
                Color c=d<140?Style.Peach:(h.Pad<4?Style.Lilac:Style.Mint);
                for(int a=3;a>0;a--) Style.Box(g,Color.FromArgb(13,c),x-23-2*a,y-5-2*a,46+4*a,10+4*a,7);
                Style.Box(g,c,x-23,y-5,46,10,5);
                Style.Box(g,Color.FromArgb(100,Color.White),x-19,y-4,38,2,1);
            }
            for(int i=0;i<9;i++) {
                float x=45+72*i;
                Style.Box(g,hot[i]?Style.Mint:Color.FromArgb(27,255,255,255),x-31,151,62,46,10);
                Style.Caption(g,Mapping[i].ToString(),hot[i]?Style.Base:Style.Ink,17,x,164);
                Style.Caption(g,PanNote.Song.Labels[i],hot[i]?Style.Base:Style.Slate,11,x,184,false);
            }
        }
    }
    internal sealed class Timeline:Control {
        public int Value,Duration,Limit;
        public Action<int> SetLimit;
        public int Scrubbing {get{return ghost;}}
        public Action<int> Seek;
        int[] bars=new int[110];
        int ghost=-1;
        public Timeline(){DoubleBuffered=true;BackColor=Style.Card;Cursor=Cursors.Hand;TabStop=true;}
        public void SetSong(Song song){
            Duration=song==null?0:song.Duration;Value=Limit=0;ghost=-1;
            Array.Clear(bars,0,bars.Length);
            if(song!=null) foreach(var hit in song.Hits) {
                int i=hit.Time*bars.Length/Duration;
                bars[i]=Math.Min(26,bars[i]+4+hit.Pad);
            }
            Invalidate();
        }
        int At(int x) {return Math.Max(0,Math.Min(Duration,(int)(Duration*(double)x/Width)));}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right && Duration>0 && SetLimit!=null)SetLimit(At(e.X));
            if(e.Button==MouseButtons.Left && Duration>0){Focus();Capture=true;ghost=At(e.X);Invalidate();}
        }
        protected override void OnMouseMove(MouseEventArgs e){if(ghost>=0&&Capture){ghost=At(e.X);Invalidate();}}
        protected override void OnMouseUp(MouseEventArgs e){
            if(ghost<0) return;
            ghost=-1;Capture=false;if(Seek!=null)Seek(At(e.X));Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(Width/520f,Height/40f);
            float pos=(ghost<0?Value:ghost)*510f/Math.Max(1,Duration)+5;
            for(int i=0;i<bars.Length;i++){
                float x=5+i*509f/bars.Length,h=5+bars[i];
                Style.Box(g,x<pos?Style.Mint:Style.Hex(0x555977),x,20-h/2,2.8f,h,1.4f);
            }
            Style.Box(g,Style.Mint,pos-2,2,4,36,2);
            Style.Box(g,Style.Ink,pos-5,15,10,10,5);
            if(Limit>0) {
                float end=Limit*510f/Math.Max(1,Duration)+5;
                Style.Box(g,Color.FromArgb(160,Style.Card),end,0,520-end,40,2);
                Style.Box(g,Style.Peach,end-1.5f,2,3,36,1.5f);
                Style.Box(g,Style.Peach,end-5,1,10,6,2);
            }
        }
    }
    internal sealed class Catalog:ListBox {
        public Catalog(){
            DrawMode=DrawMode.OwnerDrawFixed;IntegralHeight=false;BorderStyle=BorderStyle.None;
            ItemHeight=59;BackColor=Style.Card;ForeColor=Style.Ink;
        }
        protected override void OnDrawItem(DrawItemEventArgs e){
            if(e.Index<0||e.Index>=Items.Count)return;
            var item=(Entry)Items[e.Index];var g=e.Graphics;var r=e.Bounds;float s=g.DpiX/96f;
            g.SmoothingMode=SmoothingMode.AntiAlias;var state=g.Save();
            g.TranslateTransform(0,r.Top);g.ScaleTransform(s,s);
            float w=r.Width/s,h=r.Height/s;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            Style.Box(g,Style.Card,-2,-2,w+4,h+4,1);
            if(selected)Style.Box(g,Style.Hex(0x353456),0,1,w-1,h-2,10);
            Color c=new[]{Style.Lilac,Style.Mint,Style.Peach,Style.Hex(0x85C5FF),Style.Hex(0xF4BEF8)}[e.Index%5];
            Style.Box(g,Color.FromArgb(31,c),9,h/2-18,36,36,9);
            int seed=item.Title.Length+e.Index;
            for(int j=0;j<5;j++){
                float height=6+Math.Abs((float)Math.Sin((j+1)*(seed+.3)))*15;
                Style.Box(g,c,16+j*4.8f,h/2-height/2,2.8f,height,1.4f);
            }
            if(item.Cached!=null) Style.Caption(g,item.Cached.Rating+"",Style.Rank(item.Cached.Rating),13,w-23,h/2);
            else Style.Caption(g,item.MapForge?"原页":"待测",Style.Slate,11,w-23,h/2,false);
            g.Restore(state);
            int x=(int)(55*s);
            using(var f=Style.Face(10,true)) using(var sub=Style.Face(8.5f)) {
                var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
                int width=r.Width-x-(int)(47*s);
                TextRenderer.DrawText(g,item.Title,f,new Rectangle(x,r.Top+(int)(4*s),width,r.Height/2),Style.Ink,flags);
                string info=item.Credit;
                if(item.Cached!=null) info=Style.Time(item.Cached.Duration)+"  ·  "+info;
                TextRenderer.DrawText(g,info,sub,new Rectangle(x,r.Top+r.Height/2-(int)(4*s),width,r.Height/2),Style.Slate,flags);
            }
        }
    }
}
