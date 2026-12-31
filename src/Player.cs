using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace PanNote
{
    internal static class Tone
    {
        static readonly double[] Wave=Enumerable.Range(0,1024).Select(i=>Math.Sin(i*Math.PI/512)+.19*Math.Sin(i*Math.PI/256)).ToArray();
        public static MemoryStream Render(Song song,double speed,CancellationToken stop)
        {
            const int rate=16000;
            int length=(int)((song.Duration/speed+900)*16);
            var samples=new float[length];
            var profile=song.InstrumentType;
            var sounds=new float[profile.Count][];
            for(int p=0;p<profile.Count;p++) {
                var sound=sounds[p]=new float[rate];
                double hz=440*Math.Pow(2,(profile.Notes[p]-69)/12.0);
                for(int j=0;j<rate;j++) {
                    double t=j/(double)rate, a=t*hz*2*Math.PI;
                    sound[j]=(float)((Math.Sin(a)+.36*Math.Sin(2.004*a)*Math.Exp(-4*t)+.17*Math.Sin(3*a)*Math.Exp(-9*t))
                        *Math.Min(1,t*220)*Math.Exp(-5.4*t));
                }
            }
            foreach(Hit h in song.Hits) {
                stop.ThrowIfCancellationRequested();
                int off=(int)(h.Time*16/speed);
                if(profile.IsTian && h.Length>0){
                    double step=2*Math.PI*440*Math.Pow(2,(profile.Notes[h.Pad]-69)/12.0)/rate;
                    int gate=(int)(h.Length*16/speed);
                    // Reuse a periodic wavetable for held notes. Keep the release short.
                    for(int j=0;j<gate+1600 && j+off<length;j++){
                        if((j&8191)==0)stop.ThrowIfCancellationRequested();
                        double envelope=Math.Min(1,j/130.0)*Math.Min(1,(gate+1600-j)/1600.0);
                        samples[j+off]+=(float)(envelope*Wave[(int)(j*step*1024/(2*Math.PI))&1023]*.72);
                    }
                }else for(int j=0;j<rate && j+off<length;j++) samples[j+off]+=sounds[h.Pad][j];
            }
            var stream=new MemoryStream(length*2+44);
            var w=new BinaryWriter(stream);
            w.Write(0x46464952); w.Write(36+length*2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate*2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(length*2);
            for(int i=0;i<length;i++) {
                if((i&32767)==0)stop.ThrowIfCancellationRequested();
                float x=samples[i]*.42f;
                w.Write((short)(30000*x/(1+Math.Abs(x))));
            }
            w.Flush(); stream.Position=0; return stream;
        }
    }

    internal sealed class Target
    {
        public IntPtr Handle;
        public uint Pid;
        public string Caption;
        public override string ToString() { return Caption; }
        public bool Active() {
            uint pid;
            return Native.GetForegroundWindow()==Handle && Native.GetWindowThreadProcessId(Handle,out pid)!=0 && pid==Pid;
        }
        public static Target[] Find()
        {
            int self=Process.GetCurrentProcess().Id;
            var windows=new List<Target>();
            foreach(var p in Process.GetProcesses()) using(p) {
                try {
                    IntPtr handle=p.MainWindowHandle;
                    if(handle!=IntPtr.Zero && self!=p.Id && !String.IsNullOrWhiteSpace(p.MainWindowTitle))
                        windows.Add(new Target{Handle=handle,Pid=(uint)p.Id,Caption=p.MainWindowTitle+"  ·  "+p.ProcessName});
                } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
            }
            return windows.OrderByDescending(t=>t.Caption.Contains("洛克王国")).ThenBy(t=>t.Caption).ToArray();
        }
    }

    internal enum KeyMode { VirtualKey, ScanCode, WindowMessage, Touch }
    internal static class Native
    {
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code,uint mode);
        [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n,Input[] inputs,int size);
        [DllImport("user32.dll",SetLastError=true,ExactSpelling=true)] static extern bool PostMessageW(IntPtr hwnd,uint msg,IntPtr key,IntPtr state);
        [StructLayout(LayoutKind.Sequential)]
        struct Keyboard { public ushort vk,scan; public uint flags,time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)]
        struct Mouse { public int x,y; public uint data,flags,time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)]
        struct Payload { [FieldOffset(0)] public Keyboard key; [FieldOffset(0)] public Mouse mouse; }
        [StructLayout(LayoutKind.Sequential)]
        struct Input { public uint type; public Payload data; }
        public static bool Abort() {
            return GetAsyncKeyState(0x78)<0 || GetAsyncKeyState(16)<0 || GetAsyncKeyState(17)<0 ||
                GetAsyncKeyState(18)<0 || GetAsyncKeyState(91)<0 || GetAsyncKeyState(92)<0;
        }
        public static void Send(Target target,KeyMode mode,char key,bool down) {
            if(key<'A'||key>'Z') throw new IOException("按键超出允许范围。");
            if(down && (!target.Active() || Abort())) throw new IOException("已停止 · 请保持目标在前台并松开修饰键。");
            var input=new Input { type=1 };
            input.data.key.scan=(ushort)MapVirtualKey(key,0);
            if(input.data.key.scan==0) throw new IOException("无法在当前键盘布局中找到 "+key);
            if(mode==KeyMode.WindowMessage) {
                uint pid;
                if(GetWindowThreadProcessId(target.Handle,out pid)==0 || pid!=target.Pid) throw new IOException("目标窗口已关闭。");
                int state=1|(input.data.key.scan<<16)|(down?0:unchecked((int)0xc0000000));
                if(!PostMessageW(target.Handle,down ? 0x100u : 0x101u,new IntPtr(key),new IntPtr(state)))
                    throw new IOException("窗口消息提交失败，系统错误 "+Marshal.GetLastWin32Error()+"。请检查权限。");
                return;
            }
            if(mode==KeyMode.VirtualKey) input.data.key.vk=key;
            input.data.key.flags=(mode==KeyMode.ScanCode ? 8u : 0u)|(down ? 0u : 2u);
            if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(Input)))!=1)
                throw new IOException("Windows 未接受按键，系统错误 "+Marshal.GetLastWin32Error()+"。请检查双方权限。");
        }
    }

    internal static class Player
    {
        public static void Trial(Target target,string keys,int hold,CancellationToken token) {
            var sample=new Song("试音","PanNote","",keys.Length==15?Instrument.Tian:Instrument.Pan);
            for(int group=0;group<3;group++)
                for(int n=0;n<=group;n++) sample.Hits.Add(new Hit(group*2400+n*460,sample.InstrumentType.Keys.IndexOf('J')));
            int count=0;
            var watch=Stopwatch.StartNew();
            Run(sample,keys,1,()=>target.Active()&&!Native.Abort(),(key,down)=>{
                Native.Send(target,count<1?KeyMode.VirtualKey:count<3?KeyMode.ScanCode:KeyMode.WindowMessage,key,down);
                if(!down) count++;
            },()=>watch.ElapsedMilliseconds,Thread.Sleep,token,hold);
        }
        public static int[] Releases(Song song,double speed,int hold,bool fixedGate=false)
        {
            int[] next=Enumerable.Repeat(-1,song.InstrumentType.Count).ToArray();
            int[] up=new int[song.Hits.Count];
            for(int i=up.Length-1;i>=0;i--) {
                Hit h=song.Hits[i];
                int down=(int)Math.Round(h.Time/speed);
                if(next[h.Pad]>=0 && next[h.Pad]-down<18) throw new IOException("同键间隔太短，请降低速度或修改谱面。");
                int gate=!fixedGate && h.Length>0 ? Math.Max(24,(int)Math.Round(h.Length/speed)) : hold;
                up[i]=next[h.Pad]<0 ? down+gate : Math.Min(down+gate,next[h.Pad]-Math.Min(20,(next[h.Pad]-down)/4));
                next[h.Pad]=down;
            }
            return up;
        }
        // Clock and output delegates also allow deterministic tests with no global input.
        public static void Run(Song song,string keys,double speed,Func<bool> active,Action<char,bool> send,
            Func<long> elapsed,Action<int> wait,CancellationToken stop,int hold=96,bool fixedGate=false)
        {
            int[] up=Releases(song,speed,hold,fixedGate);
            if(!song.InstrumentType.Valid(keys))throw new IOException("键位数量或设置与曲谱不匹配。");
            int[] held=new int[keys.Length];
            int index=0;
            try {
                while(index<up.Length || held.Any(t=>t!=0)) {
                    stop.ThrowIfCancellationRequested();
                    if(!active()) throw new IOException("已停止 · 目标窗口失焦或按下了停止键、修饰键。");
                    long now=elapsed();
                    for(int k=0;k<held.Length;k++) if(held[k]!=0 && held[k]<=now) {
                        send(keys[k],false); held[k]=0;
                    }
                    while(index<up.Length && Math.Round(song.Hits[index].Time/speed)<=now) {
                        int k=song.Hits[index].Pad;
                        if(held[k]!=0 || up[index]<=now) throw new IOException("按键调度延迟过大，已停止。");
                        stop.ThrowIfCancellationRequested();
                        if(!active()) throw new IOException("目标窗口已切换，演奏停止。");
                        send(keys[k],true); held[k]=up[index++];
                    }
                    wait(2);
                }
            } finally {
                for(int k=0;k<held.Length;k++) if(held[k]!=0) {
                    try { send(keys[k],false); } catch(IOException) { }
                }
            }
        }
    }
}
