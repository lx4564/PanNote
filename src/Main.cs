using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("PanNote · 手碟与天钿变声器")]
[assembly: AssemblyVersion("3.0.1.0")]

namespace PanNote
{
    internal sealed partial class MainWindow:Form
    {
        readonly Shelf shelf;
        List<Entry> demos=Song.Demos().Select(s=>new Entry(s)).ToList();
        List<Entry> results=new List<Entry>();
        readonly Catalog catalog=new Catalog();
        readonly Board board=new Board();
        readonly Timeline track=new Timeline();
        readonly TextBox search=new TextBox();
        readonly ComboBox windows=new ComboBox();
        readonly List<Control> edits=new List<Control>();
        readonly Stopwatch clock=new Stopwatch();
        readonly uint ownPid=(uint)Process.GetCurrentProcess().Id;
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=40};
        Label title,subtitle,stats,status,position,total,collection,empty;
        KeyButton acquire,source,play,preview,stop,save,trial,rank,find,remoteButton,speedButton,rewind,sort;
        KeyButton[] tabs,instruments;
        Instrument profile=Instrument.Pan;
        bool shortTaps;
        KeyButton mapPrev,mapNext,mapOpen,convert;
        Label fileHint;
        KeyButton section;
        int tab;
        bool updating,byRating;
        Point[] pads;
        Size calibratedSize;
        KeyMode method=KeyMode.Touch;
        string keys=Song.DefaultKeys;
        int holdMs=108;
        bool IsTouch {get{return method==KeyMode.Touch;}}
        CancellationTokenSource cancel;
        bool busy,closing,registered,armed;
        double factor=1;
        readonly ToolTip tips=new ToolTip{ShowAlways=true,AutoPopDelay=12000};
        [STAThread] static void Main(){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{Application.Run(new MainWindow());}
            catch(Exception ex){MessageBox.Show(ex.Message,"PanNote",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
        T Put<T>(Control parent,T c,int x,int y,int w,int h,bool edit=false) where T:Control {
            c.SetBounds(x,y,w,h);parent.Controls.Add(c);
            if(edit)edits.Add(c);return c;
        }
        Label TextAt(Control parent,string text,int x,int y,int w,int h,float size,bool bold,Color color) {
            return Put(parent,new Label{Text=text,Font=Style.Face(size,bold),ForeColor=color,AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,BackColor=parent==this?Style.Base:Style.Card},x,y,w,h);
        }
        KeyButton ActionAt(Control parent,string text,int x,int y,int w,int h,Action action,string glyph="",bool primary=false) {
            var b=new KeyButton{Text=text,Glyph=glyph,Surface=primary?Style.Mint:Style.Fill,ForeColor=primary?Style.Base:Style.Ink,
                BackColor=parent==this?Style.Base:Style.Card};
            b.Click+=(s,e)=>action();return Put(parent,b,x,y,w,h,true);
        }
        public MainWindow():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PanNote","Library")) {}
        internal MainWindow(string root) {
            shelf=new Shelf(root);
            SuspendLayout(); DoubleBuffered=true;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            Text="PanNote   ·   九音手碟";Font=Style.Face(10);BackColor=Style.Base;ForeColor=Style.Ink;
            ClientSize=new Size(1060,714);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;AutoScroll=true;
            Put(this,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},22,18,40,40);
            TextAt(this,"PanNote",72,10,124,52,18.5f,true,Style.Ink);
            instruments=new[]{
                ActionAt(this,"九音手碟",198,19,82,36,()=>ChangeProfile(Instrument.Pan)),
                ActionAt(this,"天钿 15 音",284,19,94,36,()=>ChangeProfile(Instrument.Tian))};
            tips.SetToolTip(instruments[1],"天钿变声器 · 三排十五音，支持长音与和弦");
            tips.SetToolTip(instruments[0],"九音手碟 · 经典九键触控");
            ActionAt(this,"回收站",386,19,114,36,Recycling,"\uE74D");
            ActionAt(this,"停奏自检",510,19,121,36,()=>{using(var d=new BrakeCheck())d.ShowDialog(this);},"\uE71A");
            ActionAt(this,"触控自检",641,19,120,36,SelfTest,"\uE9A1");
            if(WindowAccess.Elevated(ownPid)==false)ActionAt(this,"管理员重启",770,19,134,36,RestartElevated,"\uEA18");
            else TextAt(this,WindowAccess.Label(ownPid)+"权限",789,19,110,36,10,true,Style.Mint);
            ActionAt(this,"使用指南",913,19,127,36,Guide,"\uE897");

            var left=Put(this,new Tile(),20,76,314,594);
            var right=Put(this,new Tile(),350,76,690,426);
            var device=Put(this,new Tile(),350,516,690,154);
            tabs=new[]{
                ActionAt(left,"我的曲库",10,16,82,36,()=>Switch(0)),
                ActionAt(left,"洛克乐谱 · 九音",96,16,134,36,()=>Switch(1)),
                ActionAt(left,"示例",234,16,69,36,()=>Switch(2))};
            foreach(var tabButton in tabs)tabButton.Font=Style.Face(9,true);
            var field=Put(left,new Tile{Surface=Style.Base,BackColor=Style.Card,Radius=9},16,67,211,37);
            search.MaxLength=100;search.ForeColor=Style.Ink;search.BackColor=Style.Base;search.BorderStyle=BorderStyle.None;
            Put(field,search,12,8,187,24,true);
            var hint=Put(field,new Label{Text="搜索曲名或作者",ForeColor=Style.Slate,BackColor=Style.Base,Font=Style.Face(9.5f),TextAlign=ContentAlignment.MiddleLeft},10,6,190,25);
            hint.Cursor=Cursors.IBeam;edits.Add(hint);
            hint.Click+=(s,e)=>{hint.Hide();search.Show();search.Focus();};
            field.Click+=(s,e)=>{if(search.Enabled){hint.Hide();search.Show();search.Focus();}};
            search.LostFocus+=(s,e)=>{if(search.Text.Length==0 && search.Enabled){search.Hide();hint.Show();}};
            search.TextChanged+=(s,e)=>{if(!search.Focused){hint.Visible=search.Text.Length==0;search.Visible=search.Text.Length!=0;}};
            search.Hide();
            search.TextChanged+=(s,e)=>{if(!updating && !IsRocoTab){if(IsMapTab)mapSearching=false;Filter(null);}};
            search.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Search();}};
            find=ActionAt(left,"搜索",234,67,64,37,Search);
            collection=TextAt(left,"",18,112,191,25,8.8f,false,Style.Slate);
            sort=ActionAt(left,"推荐分 ↕",216,110,87,29,()=>{
                byRating=!byRating;sort.Text=byRating?"推荐分 ↓":"推荐分 ↕";sort.ForeColor=byRating?Style.Mint:Style.Slate;
                Filter(Selected);
            });
            sort.Surface=Style.Card;sort.ForeColor=Style.Slate;sort.Font=Style.Face(8.8f);
            tips.SetToolTip(sort,"按完整曲谱的推荐分排序，再次点击恢复原顺序。");
            var listArea=Put(left,new Panel{BackColor=Style.Card},11,141,292,305);
            Put(listArea,catalog,0,0,292,305,true);
            catalog.Dock=DockStyle.Fill;
            catalog.SelectedIndexChanged+=(s,e)=>{if(!updating) SelectEntry();};
            catalog.DoubleClick+=(s,e)=>{if(tab==1)Acquire();};
            catalog.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Delete && tab==0)Acquire();};
            empty=TextAt(left,"",24,165,266,184,10,false,Style.Slate);
            empty.TextAlign=ContentAlignment.MiddleCenter;empty.BringToFront();
            acquire=ActionAt(left,"加入曲库",16,456,137,35,Acquire);
            source=ActionAt(left,"文件位置",161,456,137,35,()=>{if(IsMapTab)PickFile();else OpenSource();});
            ActionAt(left,"导入音乐 / 曲谱",16,508,188,40,PickFile,"\uE710",true);
            ActionAt(left,"粘贴谱",212,508,86,40,Paste);
            fileHint=TextAt(left,"支持拖入本地文件",17,553,145,31,8.7f,false,Style.Slate);
            convert=ActionAt(left,"转为天钿版",161,553,137,31,ConvertSelected);
            convert.ForeColor=Style.Lilac;
            tips.SetToolTip(convert,"从当前曲谱的已有音符转谱，另存副本。使用原始 MIDI 通常能保留更多细节。");
            mapPrev=ActionAt(left,"上一页",16,553,74,31,()=>LoadPage(mapPage-1));
            mapNext=ActionAt(left,"下一页",94,553,74,31,()=>LoadPage(mapPage+1));
            mapOpen=ActionAt(left,"打开地图工坊",172,553,126,31,OpenMap);
            mapPrev.Visible=mapNext.Visible=mapOpen.Visible=false;
            title=TextAt(right,"",19,11,387,37,16,true,Style.Ink);
            subtitle=TextAt(right,"",21,46,384,24,9,false,Style.Slate);
            rank=ActionAt(right,"",410,18,144,42,Details);
            save=ActionAt(right,"导出",562,18,108,42,Export,"\uE74E");
            Put(right,board,12,79,666,207);
            board.PlayPad=Audition;
            tips.SetToolTip(board,"点击音区可在本机单独试音。");
            position=TextAt(right,"00:00",21,297,59,38,9.4f,true,Style.Mint);
            total=TextAt(right,"00:00",611,297,60,38,9.4f,true,Style.Slate);
            total.TextAlign=ContentAlignment.MiddleRight;
            Put(right,track,83,296,524,40);track.Seek=Seek;
            track.SetLimit=SetEnd;
            tips.SetToolTip(track,"左键调整起点，右键指定结束点。可在「片段」菜单取消结束点。");
            stats=TextAt(right,"",20,343,296,24,9,false,Style.Slate);
            speedButton=ActionAt(right,"1.00 ×",20,373,91,36,SpeedMenu);
            rewind=ActionAt(right,"开头",119,373,85,36,()=>Seek(0),"\uE892");
            section=ActionAt(right,"片段",213,373,88,36,SectionMenu,"\uE8C6");
            preview=ActionAt(right,"本地试听",313,359,154,50,TogglePreview,"\uE768");
            preview.Surface=Style.Violet;
            stop=ActionAt(right,"停止",476,359,96,50,Stop,"\uE71A");stop.ForeColor=Style.Peach;
            edits.Remove(stop);edits.Remove(preview);edits.Remove(rewind);
            ActionAt(right,"参数",581,359,90,50,Settings,"\uE713");
            TextAt(device,"游戏演奏",19,12,116,34,12,true,Style.Ink);
            remoteButton=ActionAt(device,"悬浮遥控  开",528,12,142,33,ToggleRemote,"\uE8A7");
            remoteButton.ForeColor=Style.Mint;
            deviceInfo=TextAt(device,"",132,13,388,32,9,false,Style.Slate);
            windows.DropDownStyle=ComboBoxStyle.DropDownList;windows.FlatStyle=FlatStyle.Flat;
            windows.BackColor=Style.Fill;windows.ForeColor=Style.Ink;
            windows.DrawMode=DrawMode.OwnerDrawFixed;
            windows.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                e.Graphics.Clear((e.State&DrawItemState.Selected)!=0?Style.Hex(0x3B3F59):Style.Fill);
                TextRenderer.DrawText(e.Graphics,windows.Items[e.Index].ToString(),windows.Font,e.Bounds,Style.Ink,
                    TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
            };
            Put(device,windows,20,58,331,35,true);
            windows.SelectedIndexChanged+=(s,e)=>{pads=null;Arm();State();};
            ActionAt(device,"刷新",360,54,73,36,RefreshWindows);
            trial=ActionAt(device,"校准音区",441,54,105,36,()=>{if(IsTouch)Calibrate();else Start(false,true,true);});
            play=ActionAt(device,"倒计时演奏",554,54,116,36,()=>Start(false,true), "",true);
            deviceHint=TextAt(device,"",20,101,650,37,9.3f,false,Style.Slate);
            status=TextAt(this,"",23,674,1010,34,9.3f,false,Style.Slate);
            AllowDrop=true;
            DragEnter+=(s,e)=>{if(!busy && cancel==null && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragDrop+=(s,e)=>{if(!busy&&cancel==null)ImportFiles((string[])e.Data.GetData(DataFormats.FileDrop));};
            timer.Tick+=(s,e)=>Tick();
            FormClosing+=(s,e)=>{
                if(cancel!=null){closing=true;e.Cancel=true;Stop();}
                else {closing=true;brake.Dispose();Unarm();timer.Dispose();tips.Dispose();StopAudition();if(remote!=null)remote.Dispose();}
            };
            Shown+=(s,e)=>{
                catalog.ItemHeight=listArea.ClientSize.Height/5;
                listArea.PerformLayout();
                windows.ItemHeight=(int)(24*board.Width/666f);
                var area=Screen.FromControl(this).WorkingArea;
                if(Height>area.Height||Width>area.Width){
                    Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));CenterToScreen();
                }
                LoadInstrument();RefreshWindows(); Switch(shelf.Items.Any(x=>x.Cached.InstrumentType==profile)?0:2);
                if(shelf.Failed>0)Report(shelf.Failed+" 份曲谱无法读取，已保留原件。",true);
                timer.Start();
            };
            ResumeLayout(true);
        }
        Label deviceHint,deviceInfo;
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(keyData==(Keys.Control|Keys.F) && !busy && cancel==null) {
                foreach(Control c in search.Parent.Controls) c.Visible=c==search;
                search.Focus();search.SelectAll();return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        void Report(string text,bool error=false) {
            if(closing)return;
            status.ForeColor=error?Style.Peach:Style.Slate;status.Text=text;
        }
        Entry Selected {get{return catalog.SelectedItem as Entry;}}
        Target TargetWindow {get{return windows.SelectedItem as Target;}}
        void State() {
            if(closing)return;
            bool idle=!busy && cancel==null;
            section.Text=endAt>0?"限时中":"片段";
            section.ForeColor=endAt>0?Style.Peach:Style.Ink;
            foreach(var c in edits)c.Enabled=idle;
            bool loaded=board.Song!=null;
            mapPrev.Enabled=idle&&!mapSearching&&mapPage>1;mapNext.Enabled=idle&&!mapSearching&&mapPage>0&&mapHasMore;
            convert.Enabled=idle&&loaded;convert.Text=profile.IsTian?"转为手碟版":"转为天钿版";
            convert.Visible=fileHint.Visible=!IsMapTab;
            mapPrev.Visible=mapNext.Visible=mapOpen.Visible=IsMapTab;
            find.Text=IsMapTab&&mapPage==0?"加载":"搜索";
            var target=TargetWindow;
            bool ready=target!=null && (!IsTouch||pads!=null) && loaded && !blocked;
            stop.Enabled=cancel!=null || (!busy&&cursor>0);
            preview.Enabled=loaded&&!busy && (idle||listening);
            preview.Text=cancel!=null&&listening?"暂停试听":cursor>0?"继续试听":"本地试听";
            preview.Glyph=cancel!=null&&listening?"\uE769":"\uE768";
            track.Enabled=rewind.Enabled=loaded&&!busy;
            source.Enabled=idle && (IsMapTab||Selected!=null && (Selected.Folder!=null||Library.SafeUrl(Selected.Url)));
            acquire.Enabled=idle && Selected!=null;
            section.Enabled=save.Enabled=rank.Enabled=idle&&loaded;
            trial.Enabled=idle&&target!=null&&!blocked;
            play.Enabled=idle&&ready;
            trial.Text=IsTouch?(pads==null?"校准音区":"重新校准"):"三组试音";
            deviceInfo.Text=modeNames[(int)method]+"   ·   "+(profile.IsTian && !shortTaps?"谱面时值":holdMs+" ms")+"   ·   "+(blocked?"权限不一致":target==null?"未连接":IsTouch&&pads==null?"待校准":"已就绪");
            deviceInfo.ForeColor=blocked?Style.Peach:ready?Style.Mint:Style.Slate;
            deviceHint.Text=blocked?"游戏以管理员身份运行。请使用相同权限，可点击上方「管理员重启」。":
                target==null?"选择游戏窗口，打开"+profile.Name+"，再用鼠标校准音区。":
                IsTouch&&pads==null?"请先校准。确认后 5 秒内切回游戏，核对 "+profile.Count+" 个音区。":
                (remoteOn?"切回游戏后开始。":"倒计时后开始。")+(pauseOnMove?"移动鼠标暂停，":"")+"滚轮或中键停止，切换窗口中断。";
            remoteButton.Text=remoteOn?"悬浮遥控  开":"悬浮遥控  关";
            remoteButton.ForeColor=remoteOn?Style.Mint:Style.Slate;
        }
    }
}
