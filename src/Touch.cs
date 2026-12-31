using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace PanNote
{
    internal static class Touch
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Pointer {
            public uint type,id,frame,flags;
            public IntPtr source,window;
            public Point point,metric,raw,rawMetric;
            public uint time,history,data,keys;
            public ulong counter;
            public uint button;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Contact {
            public Pointer pointer;
            public uint flags,mask;
            public int l,t,r,b,rl,rt,rr,rb;
            public uint orientation,pressure;
        }
        [DllImport("user32.dll",SetLastError=true)] static extern bool InitializeTouchInjection(uint count,uint mode);
        [DllImport("user32.dll",SetLastError=true)] static extern bool InjectTouchInput(uint count,[In] Contact[] contacts);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point pt);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rectangle bounds);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);

        public static Rectangle Area(Target t) {
            Point origin=Point.Empty;
            Rectangle client;
            // A native client RECT always starts at (0,0), so right and bottom are width and height.
            if(!GetClientRect(t.Handle,out client)||!ClientToScreen(t.Handle,ref origin)||client.Width<=0||client.Height<=0)
                throw new IOException("无法获取游戏区域，请刷新窗口。");
            return new Rectangle(origin,client.Size);
        }
        public static bool Visible(Target t,Point screen) {
            return GetAncestor(WindowFromPoint(screen),2)==t.Handle;
        }
        const uint Down=0x10006,Update=0x20006,Up=0x40000,Cancel=0x48000;
        static bool initialized;
        static void Frame(Point[] points,int oldMask,int newMask,bool cancel) {
            var list=new List<Contact>();
            for(int k=0;k<points.Length;k++) {
                int bit=1<<k;
                if(((oldMask|newMask)&bit)==0) continue;
                var pt=points[k];
                uint action=cancel?Cancel:(oldMask&bit)==0?Down:(newMask&bit)==0?Up:Update;
                list.Add(new Contact {pointer=new Pointer {type=2,id=(uint)k+1,flags=action,point=pt},
                    mask=7,l=pt.X-2,t=pt.Y-2,r=pt.X+2,b=pt.Y+2,orientation=90,pressure=512});
            }
            var contacts=list.ToArray();
            if(!InjectTouchInput((uint)contacts.Length,contacts))
                throw new IOException("触控提交失败，Windows 错误 "+Marshal.GetLastWin32Error()+"（触点 "+oldMask+" → "+newMask+"）。请检查窗口及权限。");
        }

        // Each frame includes every active finger, including unchanged notes in a chord.
        internal static void Sequence(Song song,double speed,int hold,Func<long> elapsed,Action<int> wait,
            Action<int,int,bool> submit,Func<bool> allowed,CancellationToken token,bool oneFinger=false) {
            var until=new int[song.InstrumentType.Count];
            var releases=Player.Releases(song,speed,hold);
            if(oneFinger) for(int i=0;i<releases.Length-1;i++)
                releases[i]=Math.Min(releases[i],song.Hits[i+1].Time-12);
            int mask=0,index=0;
            long last=-20;
            try {
                while(index<song.Hits.Count||mask!=0) {
                    token.ThrowIfCancellationRequested();
                    if(!allowed()) throw new IOException("触控已停止 · 窗口失焦、区域变化或按下了停止键。");
                    long now=elapsed();
                    int next=mask;
                    for(int k=0;k<until.Length;k++) if(until[k]<=now) next&=~(1<<k);
                    while(index<song.Hits.Count && Math.Round(song.Hits[index].Time/speed)<=now) {
                        int pad=song.Hits[index].Pad;
                        if((mask&~next)!=0 || (mask&(1<<pad))!=0 || (oneFinger && (mask|next)!=0)) break;
                        if(releases[index]<=now) throw new IOException("触控调度延迟过大，请降低速度。");
                        next|=1<<pad;
                        until[pad]=releases[index++];
                    }
                    if(mask!=next || (mask!=0 && now-last>=15)) {
                        token.ThrowIfCancellationRequested();
                        submit(mask,next,false);
                        mask=next; last=now;
                    }
                    wait(2);
                }
            } finally {
                if(mask!=0) {
                    wait(3);
                    submit(mask,0,true);
                }
            }
        }

        // Keep touch gestures out of the performance. Roll simultaneous notes into short taps.
        public static Song Roll(Song song,double speed) {
            Song output=new Song(song.Title,song.Credit,song.Url,song.InstrumentType);
            int last=-100;
            for(int i=0;i<song.Hits.Count;) {
                int j=i+1;
                while(j<song.Hits.Count && song.Hits[j].Time==song.Hits[i].Time) j++;
                int at=(int)Math.Round(song.Hits[i].Time/speed);
                int span=j<song.Hits.Count?(int)Math.Round(song.Hits[j].Time/speed)-at:55*(j-i);
                int step=Math.Max(36,Math.Min(55,span/(j-i)));
                for(int k=i;k<j;k++) {
                    last=Math.Max(last+36,at+(k-i)*step);
                    if(last-at>500) throw new IOException("此段和弦过密，请先降低速度。");
                    output.Hits.Add(new Hit(last,song.Hits[k].Pad));
                }
                i=j;
            }
            return output;
        }
        // Windows may accept three or more contacts yet deliver none to the target.
        // Limit the physical touch plan to two voices. Preserve original score and MIDI.
        internal static Song TwoVoices(Song source,double speed,int hold,out int adjusted){
            var result=new Song(source.Title,source.Credit,source.Url,source.InstrumentType);
            var slots=new Hit[2];
            var latest=new Hit[source.InstrumentType.Count];
            var releases=Player.Releases(source,speed,hold);
            int last=0;
            adjusted=0;
            for(int i=0;i<source.Hits.Count;i++) {
                Hit h=source.Hits[i];
                int planned=(int)Math.Round(h.Time/speed);
                int start=Math.Max(last,planned);
                bool changed=start!=planned;
                Hit same=latest[h.Pad];
                if(same!=null && same.Time+same.Length>start-5){
                    start=Math.Max(start,same.Time+Math.Min(same.Length,42)+16);
                    same.Length=Math.Min(same.Length,start-same.Time-16);
                    changed=true;
                }
                int slot=0;
                // Pick a free voice or shorten the note that has had most time to sound.
                for(int j=0;j<slots.Length;j++){
                    Hit prior=slots[j];
                    if(prior==null || prior.Time+prior.Length<=start){slot=j;break;}
                    if(prior.Time+Math.Min(42,prior.Length)<slots[slot].Time+Math.Min(42,slots[slot].Length))slot=j;
                }
                var old=slots[slot];
                if(old!=null && old.Time+old.Length>start){
                    start=Math.Max(start,old.Time+Math.Min(old.Length,42)+16);
                    old.Length=Math.Min(old.Length,start-old.Time-16);
                    changed=true;
                }
                if(start-planned>500)throw new IOException("这一段持续和弦过密，请降低速度或切换到较简单的谱面。");
                var note=new Hit(start,h.Pad,Math.Max(start!=planned?42:24,releases[i]-start));
                result.Hits.Add(note);slots[slot]=latest[h.Pad]=note;last=start;
                if(changed)adjusted++;
            }
            return result;
        }
        public static int Play(Target target,Rectangle region,Point[] pads,Song song,double speed,int hold,CancellationToken token,bool shortTaps=false) {
            if(!initialized) {
                if(!InitializeTouchInjection(16,1)) throw new IOException("无法启动系统触控，Windows 错误 "+Marshal.GetLastWin32Error());
                initialized=true;
            }
            if(pads==null || pads.Length!=song.InstrumentType.Count || pads.Distinct().Count()!=pads.Length || pads.Any(p=>!new Rectangle(Point.Empty,region.Size).Contains(p)))
                throw new IOException("请重新校准音区。");
            var points=pads.Select(p=>new Point(region.X+p.X,region.Y+p.Y)).ToArray();
            bool single=!song.InstrumentType.IsTian||shortTaps;
            int adjusted=0;
            var taps=single?Roll(song,speed):TwoVoices(song,speed,hold,out adjusted);
            var watch=Stopwatch.StartNew();
            Func<bool> ok=()=>target.Active()&&!Native.Abort()&&Area(target)==region;
            Sequence(taps,1,hold,()=>watch.ElapsedMilliseconds,Thread.Sleep,(before,after,cancel)=>{
                if(!cancel) {
                    for(int k=0;k<points.Length;k++) if(((after&~before)&(1<<k))!=0 && !Visible(target,points[k]))
                        throw new IOException(song.InstrumentType.Keys[k]+" 音区被遮挡，触控已停止。");
                    if(!ok()) throw new IOException("窗口位置或焦点已变化，触控已停止。");
                }
                Frame(points,before,after,cancel);
            },ok,token,single);
            return adjusted;
        }
    }
}
