using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanNote
{
    // No game window, global hotkey or game calibration is involved in this check.
    internal sealed class BrakeCheck: Form {
        readonly MouseBrake brake=new MouseBrake();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        bool running,exit,ended;
        string message="准备中，请先放稳鼠标。";
        string result="";
        int hits;
        internal bool WheelPassed { get {return ended && hits>0 && result.Contains("滚轮");} }
        public BrakeCheck() {
            Text="PanNote · 停奏自检";
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            BackColor=Style.Card;ClientSize=new Size(610,248);DoubleBuffered=true;
            MouseClick+=(s,e)=>{if(running && e.Y>110){hits++;Invalidate();}};
            Shown+=async(s,e)=>{
                try {
                    await Task.Delay(1200,stop.Token);
                    var t=new Target{Handle=Handle,Pid=(uint)Process.GetCurrentProcess().Id};
                    if(!t.Active())throw new InvalidOperationException("窗口失焦，请重新测试。");
                    if(!brake.Arm(Handle))throw new InvalidOperationException("Windows 鼠标输入服务不可用。");
                    var area=Touch.Area(t);
                    var pts=new Point[9];
                    for(int i=0;i<9;i++)pts[i]=new Point(165+(i%3)*140,165+i/3*10);
                    var seq=new Song("停奏自检","PanNote");
                    for(int i=0;i<80;i++)seq.Hits.Add(new Hit(i*100,i%3));
                    message="现在滚动一格滚轮、按中键或移动鼠标，任意一种即可。";
                    running=true;Invalidate();
                    await Task.Run(()=>Touch.Play(t,area,pts,seq,1,80,stop.Token));
                    result="时间到。未检测到停止操作，可重新测试。";
                } catch(OperationCanceledException) {
                    if(result=="")result="已取消。";
                } catch(Exception ex){result=ex.Message;}
                finally {
                    running=false;ended=true;brake.Dispose();
                    message="窗口收到 "+hits+" 次触控。关闭后可再次自检。";
                    if(exit)Close();else Invalidate();
                }
            };
            FormClosing+=(s,e)=>{if(!ended){exit=true;e.Cancel=true;stop.Cancel();}};
            FormClosed+=(s,e)=>{brake.Dispose();stop.Dispose();};
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0xff && running && !stop.IsCancellationRequested) {
                var a=brake.Read(m.LParam,true);
                if(a!=MouseBrake.Action.None){
                    result=a==MouseBrake.Action.Stop?"已收到滚轮或中键停止信号":"已收到移动暂停信号";
                    stop.Cancel();
                }
            }
            base.WndProc(ref m);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Style.Caption(g,ended?result:"停奏自检  ·  最长 8 秒",ended?Style.Mint:Style.Ink,17,305,39);
            Style.Caption(g,message,Style.Slate,14,305,83,false);
            for(int i=0;i<3;i++) {
                bool on=running&&hits%3==i;
                Style.Box(g,on?Style.Mint:Style.Fill,125+i*140,125,80,80,40);
                Style.Caption(g,"BFG"[i].ToString(),on?Style.Base:Style.Ink,21,165+i*140,165);
            }
        }
    }
}
