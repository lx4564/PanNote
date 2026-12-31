using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace PanNote
{
    // A normal, non-activating desktop window. Clicking it must leave the game in the foreground.
    internal sealed class Remote:Form {
        public Action Toggle,Halt;
        public Action<int> Jump;
        public int PositionMs,LengthMs;
        public bool Playing;
        public string BrakeHint="切换窗口中断";
        int hover=-1;
        public Remote(float scale) {
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;DoubleBuffered=true;
            ClientSize=new Size((int)(394*scale),(int)(80*scale));BackColor=Style.Base;
            using(var p=Style.Shape(0,0,Width,Height,14*scale)) Region=new Region(p);
            Text="PanNote · 演奏遥控";Cursor=Cursors.Hand;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr order,int x,int y,int cx,int cy,uint flags);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
        public bool Presented {get;private set;}
        public void Present() {
            const uint NoActivate=0x10,ShowOnly=0x40;
            Presented=SetWindowPos(Handle,new IntPtr(-1),Left,Top,Width,Height,NoActivate|ShowOnly);
        }
        public void Dismiss() {if(Presented)ShowWindow(Handle,0);Presented=false;}
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
            base.WndProc(ref m);
        }
        public bool DockTo(Rectangle area,Point[] pads) {
            if(area.Width<Width+10 || area.Height<Height+10)return false;
            foreach(int y in new[]{12,area.Height-Height-12}) foreach(int x in new[]{(area.Width-Width)/2,12,area.Width-Width-12}) {
                var occupied=new Rectangle(x,y,Width,Height);occupied.Inflate(14,14);
                if(pads!=null && Array.Exists(pads,p=>occupied.Contains(p))) continue;
                Location=new Point(area.Left+x,area.Top+y);return true;
            }
            return false;
        }
        readonly int[] left={9,90,150,210},size={75,54,54,64};
        int Hit(int px,int py) {
            int x=px*394/Width,y=py*80/Height;
            if(y>=9 && y<=47) for(int i=0;i<4;i++) if(x>=left[i] && x<=left[i]+size[i])return i;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e){hover=Hit(e.X,e.Y);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        int pressed=-1;
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            pressed=Hit(e.X,e.Y);
            if(pressed==3)Halt();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            int button=pressed;pressed=-1;
            if(button!=Hit(e.X,e.Y))return;
            switch(button){
                case 0:Toggle();break;
                case 1:Jump(-5000);break;
                case 2:Jump(5000);break;
            }
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(Width/394f,Height/80f);
            var captions=new[]{Playing?"暂停":PositionMs>0?"继续":"演奏","−5s","+5s","停止"};
            for(int i=0;i<4;i++){
                Style.Box(g,i==0?Style.Mint:i==3?Style.Peach:Style.Fill,left[i],9,size[i],38,8);
                if(hover==i) Style.Box(g,Color.FromArgb(52,Color.White),left[i],9,size[i],38,8);
                Style.Caption(g,captions[i],i==0||i==3?Style.Base:Style.Ink,14,left[i]+size[i]/2,28);
            }
            Style.Caption(g,Style.Time(PositionMs)+" / "+Style.Time(LengthMs),Style.Ink,12,334,28);
            Style.Caption(g,Playing?BrakeHint:PositionMs>0?"已暂停   ·   继续演奏或停止归零":"请先打开乐器   ·   演奏时可滚轮停止",Playing?Style.Mint:Style.Slate,13,197,62);
        }
    }

    internal sealed class TouchCheck:Form {
        int received;
        string message="本窗口将自动测试 3 个音区，不会操作游戏。";
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly string sample;
        public TouchCheck(Instrument profile=null) {
            var instrument=profile??Instrument.Pan;
            sample=instrument.IsTian?"BFI":"BFG";
            Text="PanNote · 桌面触控自检";StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
            BackColor=Style.Card;ClientSize=new Size(510,218);DoubleBuffered=true;
            FormClosing+=(s,e)=>stop.Cancel();
            MouseClick+=(s,e)=>{if(received<3 && Math.Abs(e.X-(125+received*130))<40 && Math.Abs(e.Y-138)<40){received++;Invalidate();}};
            Shown+=async(s,e)=>{
                try {
                    var token=stop.Token;
                    await Task.Delay(600,token);
                    var t=new Target {Handle=Handle,Pid=(uint)Process.GetCurrentProcess().Id};
                    var bounds=Touch.Area(t);
                    var pts=new Point[instrument.Count];
                    for(int i=0;i<pts.Length;i++)pts[i]=new Point(120+i*18,184);
                    var song=Song.ReadKeys(sample,"触控自检",150,instrument);
                    for(int i=0;i<sample.Length;i++)pts[instrument.Keys.IndexOf(sample[i])]=new Point(125+i*130,138);
                    await Task.Run(()=>Touch.Play(t,bounds,pts,song,1,108,token));
                    await Task.Delay(250,token);
                    message=received==3?"自检通过，Windows 已接收 3 次触控。可以关闭此窗口。":"只收到 "+received+" 次触控，请检查显示缩放与窗口遮挡。";
                }catch(Exception ex){message=ex.Message;}
                if(!IsDisposed)Invalidate();
            };
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Style.Caption(g,"桌面触控自检",Style.Ink,20,255,32);
            Style.Caption(g,message,Style.Slate,13,255,70,false);
            for(int i=0;i<3;i++){
                Style.Box(g,i<received?Style.Mint:Style.Fill,87+i*130,100,76,76,38);
                Style.Caption(g,sample[i].ToString(),i<received?Style.Base:Style.Ink,22,125+i*130,138);
            }
        }
    }
}
