using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanNote
{
    internal sealed partial class MainWindow {
        SoundPlayer audition;
        MemoryStream auditionStream;
        void StopAudition(){
            if(audition!=null){audition.Stop();audition.Dispose();audition=null;}
            if(auditionStream!=null){auditionStream.Dispose();auditionStream=null;}
        }
        void Audition(int pad){
            if(cancel!=null||busy||closing)return;
            try{
                StopAudition();
                var single=new Song("试音","PanNote","",profile);
                single.Hits.Add(new Hit(0,pad,profile.IsTian?400:0));
                auditionStream=Tone.Render(single,1,CancellationToken.None);
                audition=new SoundPlayer(auditionStream);
                audition.Load();audition.Play();
                Report("本地试音   ·   "+keys[pad]+"    "+profile.Labels[pad]+"    "+profile.Name);
            }catch(Exception ex){StopAudition();Report(ex.Message,true);}
        }
        int cursor,origin;
        int? pending;
        bool listening,keep,remoteOn=true,testing;
        Remote remote;
        int? corner;
        Rectangle lastArea;
        int endAt;
        int MaxPosition {get{
            var song=board.Song;
            if(song==null)return 0;
            return Math.Min(EndTime-1,song.InstrumentType.IsTian?song.Hits.Max(h=>h.Time+Math.Max(0,h.Length-1)):song.Hits[song.Hits.Count-1].Time);
        }}
        int EndTime {get{return board.Song==null?0:endAt>0?endAt:board.Song.Duration;}}
        void SetEnd(int value) {
            if(board.Song==null||cancel!=null||busy)return;
            if(value>0 && (value<=cursor || !board.Song.Hits.Exists(h=>h.Time+Math.Max(1,h.Length)>cursor&&h.Time<value))){
                Report("请在当前进度之后选择结束点，区间内至少需要一个音符。",true);return;
            }
            endAt=value>=board.Song.Duration?0:value;
            track.Limit=endAt;UpdateTime();State();
            Report(endAt==0?"已恢复整首播放。":"已设置结束点 "+Style.Time((int)(endAt/factor))+"。到达后自动停止，右键时间线可重新设置。");
        }
        void SectionMenu(){
            if(board.Song==null)return;
            var menu=new ContextMenuStrip();
            foreach(int seconds in new[]{10,30,60}){
                int span=seconds;
                menu.Items.Add("从这里播放 "+span+" 秒",null,(s,e)=>SetEnd(cursor+(int)(span*factor*1000)));
            }
            menu.Items.Add("取消结束点",null,(s,e)=>SetEnd(0));
            menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
            menu.Show(section,0,section.Height);
        }
        void UpdateTime() {
            var song=board.Song;
            board.Now=cursor;board.Running=clock.IsRunning;board.Invalidate();
            track.Value=cursor;track.Invalidate();
            position.Text=Style.Time((int)(cursor/factor));
            total.Text=Style.Time((int)(EndTime/factor));
            total.ForeColor=endAt==0?Style.Slate:Style.Peach;
        }
        void ToggleRemote() {remoteOn=!remoteOn;SavePreferences();State();Tick();}
        void Tick() {
            if(closing)return;
            if(clock.IsRunning && cancel!=null && !cancel.IsCancellationRequested) {
                cursor=Math.Min(EndTime,origin+(int)(clock.ElapsedMilliseconds*factor));
                if(endAt>0 && cursor>=endAt) {interrupted="已到达结束点，播放停止。";Stop();}
                UpdateTime();
            }
            if(track.Scrubbing>=0) position.Text=Style.Time((int)(Math.Min(MaxPosition,track.Scrubbing)/factor));
            var target=TargetWindow;
            bool show=false;
            if(!busy && Enabled && target!=null && !blocked && target.Active() && !testing &&
                (cancel==null || !listening) && board.Song!=null && (!IsTouch || pads!=null)) {
                try{
                    var area=Touch.Area(target);
                    Point p=Cursor.Position;
                    bool inCorner=area.Contains(p)&&p.X-area.X<30&&p.Y-area.Y<30;
                    if(cancel!=null&&inCorner) {
                        if(!corner.HasValue)corner=Environment.TickCount;
                        if(unchecked(Environment.TickCount-corner.Value)>=500)Stop();
                    }else corner=null;
                    if(remoteOn) {
                        if(remote==null||remote.IsDisposed) {
                            remote=new Remote(board.Width/666f);
                            remote.Toggle=()=>{if(cancel!=null)Pause();else if(!resumeDelay.IsRunning||resumeDelay.ElapsedMilliseconds>650) Start(false,false);};
                            remote.Jump=delta=>Seek(cursor+(int)(delta*factor));remote.Halt=Stop;
                        }
                        if((remote.Presented&&area==lastArea)||remote.DockTo(area,IsTouch?pads:null)){
                            show=true;
                            remote.Playing=cancel!=null;
                            remote.PositionMs=(int)(cursor/factor);remote.LengthMs=(int)(EndTime/factor);
                            if(!remote.Presented || lastArea!=area)remote.Present();
                            lastArea=area;
                            remote.Invalidate();
                        }
                    }
                }catch(IOException){if(cancel!=null)Pause();}
            }else corner=null;
            if(!show && remote!=null&&!remote.IsDisposed && remote.Presented)remote.Dismiss();
        }
        void Seek(int value) {
            if(board.Song==null||testing||busy)return;
            value=Math.Max(0,Math.Min(value,MaxPosition));
            if(endAt>0 && !board.Song.Hits.Exists(h=>h.Time+Math.Max(1,h.Length)>value&&h.Time<endAt))
                value=board.Song.Hits.FindLast(h=>h.Time<endAt).Time;
            if(cancel!=null) {
                if(!clock.IsRunning && !listening){Report("倒计时期间请先停止再调整进度。");return;}
                pending=value;keep=true;cancel.Cancel();
            }else {cursor=value;State();UpdateTime();}
        }
        void Pause(){
            if(cancel==null)return;
            pending=null;keep=true;cancel.Cancel();
        }
        void Stop(){
            StopAudition();pending=null;keep=false;cursor=0;
            if(cancel!=null)cancel.Cancel();
            else if(!closing){State();UpdateTime();}
        }
        void TogglePreview(){
            if(cancel!=null)Pause();else Start(true,false);
        }
        CancellationTokenSource limit;
        void BeginClock(){
            clock.Restart();
            if(limit!=null)limit.CancelAfter(Math.Max(1,(int)Math.Ceiling((endAt-origin)/factor)));
            UpdateTime();
        }
        async void Start(bool listen,bool delay,bool test=false) {
            if(busy||cancel!=null||closing||(!test&&board.Song==null)||(test&&(listen||IsTouch)))return;
            if(!test && board.Song.InstrumentType!=profile){Report("乐器与曲谱不一致，请重新选曲。",true);return;}
            StopAudition();
            var target=TargetWindow;
            if(!listen){
                if(target==null || (!delay&&!target.Active())){Report("请在所选窗口操作。",true);return;}
                if(Mismatch(target)){Report("请先使用与目标窗口相同的权限。",true);return;}
                if(IsTouch && (pads==null||pads.Length!=profile.Count)){Report("请先校准音区。",true);return;}
            }
            registered=Native.RegisterHotKey(Handle,9,0x4000,0x78);
            cancel=new CancellationTokenSource();var token=cancel.Token;
            if(endAt>0 && !test) {
                limit=CancellationTokenSource.CreateLinkedTokenSource(token);
                token=limit.Token;
            }
            listening=listen;testing=test;pending=null;keep=true;interrupted=null;
            if(cursor>MaxPosition)cursor=0;
            origin=cursor;
            State();
            try {
                var song=test?null:board.Song.From(origin,endAt);
                if(delay)for(int i=5;i>0;i--){
                    Report(i+(test?" 秒后试音 · 一声为虚拟键，两声为扫描码，三声为窗口消息。":" 秒后开始，请切换到所选乐器画面。"));
                    await Task.Delay(1000,token);
                }
                token.ThrowIfCancellationRequested();
                if(!listen)WatchMouse();
                if(listen){
                    Report("正在准备试听…");
                    using(var stream=await Task.Run(()=>Tone.Render(song,factor,token)))
                    using(var sound=new SoundPlayer(stream)){
                        token.ThrowIfCancellationRequested();
                        sound.Load();sound.Play();BeginClock();Report("正在试听 · 拖动时间线跳转，暂停后可从当前位置继续。");
                        try{await Task.Delay((int)(song.Duration/factor)+300,token);}
                        finally{sound.Stop();}
                    }
                    Report("试听结束");
                }else if(IsTouch){
                    if(!target.Active())throw new IOException("目标窗口不在前台，未发送触控。");
                    var area=Touch.Area(target);
                    if(area.Size!=calibratedSize){pads=null;throw new IOException("窗口大小变化，请重新校准。");}
                    Report(brake.Active?"正在演奏 · 滚动滚轮或按中键立即停止，切换窗口中断。":"鼠标控制不可用，按住 Shift 或切换窗口可中断。",!brake.Active);BeginClock();
                    int grouped=await Task.Run(()=>Touch.Play(target,area,pads,song,factor,holdMs,token,shortTaps));
                    Report("已提交 "+song.Hits.Count+" 次触控。"+(grouped>0?"其中 "+grouped+" 个密集音已分组或缩短，原谱不变。":""));
                }else if(test){
                    await Task.Run(()=>Player.Trial(target,keys,holdMs,token));
                    Report("单声为虚拟键，双声为扫描码，三声为窗口消息。");
                }else{
                    BeginClock();
                    await Task.Run(()=>{
                        var watch=System.Diagnostics.Stopwatch.StartNew();
                        Player.Run(song,keys,factor,()=>target.Active()&&!Native.Abort(),(k,d)=>Native.Send(target,method,k,d),
                            ()=>watch.ElapsedMilliseconds,Thread.Sleep,token,holdMs,shortTaps);
                    });
                    Report("Windows 已接受按键，游戏是否响应请以实际声音为准。");
                }
                if(!test)keep=false;
            }catch(OperationCanceledException){
                if(limit!=null && limit.IsCancellationRequested && !cancel.IsCancellationRequested) {
                    interrupted="已到达结束点，播放停止。";keep=false;
                }
                Report(interrupted??(keep?"已暂停，可从当前位置继续。":"已停止"));
            }
            catch(Exception ex){pending=null;Report(ex.Message,true);}
            finally{
                brake.Dispose();
                if(registered)Native.UnregisterHotKey(Handle,9);
                if(limit!=null){limit.Dispose();limit=null;}
                registered=false;clock.Reset();cancel.Dispose();cancel=null;testing=false;
                bool again=pending.HasValue && (listen||target.Active());
                cursor=pending??(keep?Math.Min(cursor,MaxPosition):0);pending=null;
                if(closing)Close();
                else {
                    State();UpdateTime();
                    if(again)Start(listen,false);
                }
            }
        }
    }
}
