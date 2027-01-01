using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanNote
{
    internal sealed partial class MainWindow {
        readonly string[] modeNames={"虚拟键","扫描码","窗口消息","乐器触控"};
        bool blocked;
        string CalibrateHint {get{return profile.IsTian?"核对 15 个标记，位置不符可点「两点定位」，依次点上排最左和下排最右的音区中心。":"首次使用按提示点击九个音区中心。";}}
        Form Dialog(string caption,int w,int h) {
            var d=new Form{Text=caption,BackColor=Style.Base,ForeColor=Style.Ink,Font=Style.Face(10),
                FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
                MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi};
            d.SuspendLayout();d.AutoScaleDimensions=new SizeF(96,96);d.ClientSize=new Size(w,h);
            d.BackColor=Style.Card;
            d.Load+=(s,e)=>d.ResumeLayout(true);
            return d;
        }
        void DialogButton(Form d,string text,int x,int y,int w,int h,Action action) {
            var b=Put(d,new KeyButton{Text=text,BackColor=Style.Card,Surface=Style.Mint,ForeColor=Style.Base},x,y,w,h);
            b.Click+=(s,e)=>action();
        }
        void Settings() {
            using(var d=Dialog(profile.Name+" · 演奏参数",422,profile.IsTian?414:370)){
                TextAt(d,"输入方式",20,22,113,35,10,true,Style.Ink);
                var mode=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},140,26,249,32);
                mode.Items.AddRange(modeNames);mode.SelectedIndex=(int)method;
                TextAt(d,profile.IsTian?"缺省时长":"按住时长",20,73,110,35,10,true,Style.Ink);
                var hold=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},140,78,249,32);
                int[] choices={48,108,150,200};
                hold.Items.AddRange(choices.Select(n=>n+" ms").ToArray());hold.SelectedIndex=Array.IndexOf(choices,holdMs);
                TextAt(d,"音区顺序",20,127,110,35,10,true,Style.Ink);
                var mapping=Put(d,new TextBox{Text=keys,MaxLength=profile.Count,CharacterCasing=CharacterCasing.Upper},140,132,249,30);
                TextAt(d,profile.IsTian?"从低到高填 BNM FGHJK CV RTYUI。\n触控保留双音，多音分组弹奏。无时值用缺省时长。":"触控由 Windows 生成，可用普通鼠标校准。\n更换键位后需重新校准。",20,168,384,60,9,false,Style.Slate);
                var motion=Put(d,new CheckBox{Text="移动鼠标自动暂停（滚轮和中键始终停止）",Checked=pauseOnMove,ForeColor=Style.Ink},23,232,383,42);
                var taps=Put(d,new CheckBox{Text="兼容模式 · 固定短按，触控和弦逐音轻点",Checked=shortTaps,Visible=profile.IsTian,ForeColor=Style.Ink},23,276,386,36);
                int bottom=profile.IsTian?339:295;
                DialogButton(d,"恢复默认",23,bottom,135,42,()=>{mode.SelectedIndex=3;hold.SelectedIndex=1;mapping.Text=profile.Keys;motion.Checked=true;taps.Checked=false;});
                DialogButton(d,"保存",245,bottom,145,42,()=>{
                    var v=mapping.Text;
                    if(!profile.Valid(v)){MessageBox.Show(d,"请填写 "+profile.Count+" 个不同的英文字母。");return;}
                    shortTaps=profile.IsTian && taps.Checked;
                    if(v!=keys)pads=null;
                    keys=v;board.Mapping=v;board.Invalidate();
                    method=(KeyMode)mode.SelectedIndex;holdMs=choices[hold.SelectedIndex];pauseOnMove=motion.Checked;
                    SavePreferences();State();d.Close();
                });
                d.ShowDialog(this);
            }
        }
        void SpeedMenu(){
            var menu=new ContextMenuStrip();
            foreach(double n in new[]{.5,.75,.9,1,1.1,1.25,1.5}) {
                double v=n;
                var item=menu.Items.Add(v.ToString("0.00")+" ×");
                item.Click+=(s,e)=>{factor=v;speedButton.Text=v.ToString("0.00")+" ×";SavePreferences();UpdateTime();};
            }
            menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
            menu.Show(speedButton,0,speedButton.Height);
        }
        void SelfTest(){
            using(var d=new TouchCheck(profile))d.ShowDialog(this);
        }
        void Guide(){
            MessageBox.Show(this,"1. 在「我的曲库」按曲名或作者搜索。可拖入多首音乐、MIDI 或文本谱，自动保存 .mid。点击推荐分可查看检测依据。\n\n"+
                "2. 顶部选择乐器，再选择游戏窗口。点「校准音区」，5 秒内切回对应乐器。"+CalibrateHint+"核对后确认。\n\n"+
                "3. 在乐器画面用悬浮条开始，或先用倒计时演奏。滚动滚轮或按中键停止，移动鼠标自动暂停后再操作。可用「停奏自检」测试。使用触控板时也可按住 Shift 或切出游戏。\n\n"+
                "4. 左键拖动时间线选择起点，右键设结束点，或用「片段」限制演奏时长。请遵守游戏规则，仅在乐器界面演奏。\n\n"+
                "5. 台式机可先点「触控自检」验证系统触控。程序不需要实体触控板。\n\n6. 九音手碟仅搜索洛克乐谱。天钿 15 音仅搜索地图工坊，打开原页下载 MIDI 后导入，也可粘贴工作台键谱。","PanNote · 使用指南");
        }
        void RestartElevated() {
            if(MessageBox.Show(this,"仅当目标程序也以管理员运行时才需要同等权限。重启后个人曲库会保留，音区需要重新校准。继续吗？",
                "重新启动 PanNote",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            try {
                using(var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath){UseShellExecute=true,Verb="runas"})) {
                    if(process!=null) Close();
                }
            } catch(System.ComponentModel.Win32Exception ex) {
                Report(ex.NativeErrorCode==1223?"已取消，当前窗口继续使用普通权限。":ex.Message,true);
            }
        }
        bool Mismatch(Target target) {
            return WindowAccess.Elevated(ownPid)==false && WindowAccess.Elevated(target.Pid)==true;
        }
        DialogResult ShowCalibration(Calibration overlay) {
            // Activating a modal form may raise its owner above the game.
            // Keep the owner invisible until the last calibration click is handled.
            if(remote!=null && remote.Presented)remote.Dismiss();
            Hide();
            try {return overlay.ShowDialog();}
            finally {
                if(!closing && !IsDisposed)Show();
            }
        }
        async void Calibrate() {
            Target target=windows.SelectedItem as Target;
            if(target==null || busy || cancel!=null) return;
            if(Mismatch(target)) {Report("目标为管理员权限，请使用相同权限再校准。",true);return;}
            if(MessageBox.Show(this,"确认后，5 秒内切回游戏的"+profile.Name+"画面。\n\n"+CalibrateHint+"已有校准会显示上次标记，请检查位置再点确认。点标记可调整。\n\n校准不会开始演奏。",profile.Name+"定位",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK) return;
            busy=true; State();
            try {
                for(int n=5;n>0;n--) {
                    Report(n+" 秒后显示校准层 · 请切回游戏乐器界面。");
                    await Task.Delay(1000);
                    if(closing) return;
                }
                if(!target.Active()) throw new IOException("游戏未在前台，请重新校准。");
                Rectangle region=Touch.Area(target);
                if(!SystemInformation.VirtualScreen.Contains(region)) throw new IOException("请把游戏窗口完整移到屏幕内。");
                using(var overlay=new Calibration(region,keys,ReadPads(target,region.Size))) {
                    if(ShowCalibration(overlay)!=DialogResult.OK) {Report("已取消校准。");return;}
                    if(overlay.ClientSize!=region.Size || Touch.Area(target)!=region) throw new IOException("游戏区域发生变化，请重新校准。");
                    pads=overlay.Result;calibratedSize=region.Size;
                }
                Report("校准完成。"+(pauseOnMove?"移动鼠标暂停，":"")+"滚动滚轮或按中键停止。");
                RememberPads(target,region.Size,pads);
            } catch(Exception ex) {Report(ex.Message,true);}
            finally {busy=false;if(!closing) State();}
        }

        void RefreshWindows(){
            Unarm();windows.Items.Clear();windows.Items.Add("请选择游戏窗口");windows.Items.AddRange(Target.Find());windows.SelectedIndex=0;
        }
        void Unarm(){if(armed)Native.UnregisterHotKey(Handle,8);armed=false;}
        void Arm(){
            Unarm();var target=TargetWindow;blocked=target!=null&&Mismatch(target);
            if(target==null)return;
            if(blocked){Report("权限不一致，请先让游戏和 PanNote 以相同权限运行。",true);return;}
            armed=Native.RegisterHotKey(Handle,8,0x4000,0x77);
            Report(armed?"已绑定窗口。鼠标遥控和倒计时均可使用。":"F8 不可用，可通过悬浮条或倒计时开始。");
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0xff && brake.Active && cancel!=null && !listening)
                Brake(brake.Read(m.LParam,pauseOnMove));
            if(m.Msg==0x312){
                if(m.WParam.ToInt32()==9)Stop();
                else if(m.WParam.ToInt32()==8 && armed && Enabled && cancel==null) Start(false,false);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
