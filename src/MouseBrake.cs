using System;
using System.Runtime.InteropServices;

namespace PanNote
{
    // Mouse only, registered solely during playback. Never suppress or forward OS input.
    internal sealed class MouseBrake : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device { public ushort page,usage; public uint flags; public IntPtr window; }
        [StructLayout(LayoutKind.Sequential)]
        struct Header { public uint type,size; public IntPtr device,parameter; }
        [StructLayout(LayoutKind.Sequential)]
        struct Packet {
            public Header head;
            public ushort motion,padding,buttons,data;
            public uint rawButtons;
            public int dx,dy;
            public uint extra;
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterRawInputDevices(ref Device d,uint count,uint size);
        [DllImport("user32.dll",SetLastError=true)]
        static extern uint GetRawInputData(IntPtr input,uint cmd,out Packet data,ref uint bytes,uint header);
        static readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header));
        static readonly uint packetSize=(uint)Marshal.SizeOf(typeof(Packet));
        public bool Active { get; private set; }
        int start,last;
        long distance;
        public enum Action { None,Pause,Stop }
        public bool Arm(IntPtr hwnd) {
            var d=new Device{page=1,usage=2,flags=0x100,window=hwnd};
            Active=RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device)));
            Reset(Environment.TickCount);
            return Active;
        }
        internal void Reset(int tick) {start=last=tick;distance=0;}
        public void Dispose() {
            if(!Active)return;
            var d=new Device{page=1,usage=2,flags=1,window=IntPtr.Zero};
            RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device)));
            Active=false;
        }
        public Action Read(IntPtr handle,bool pauseOnMove) {
            if(!Active)return Action.None;
            Packet raw;uint size=packetSize;
            if(GetRawInputData(handle,0x10000003,out raw,ref size,headerSize)!=packetSize || raw.head.type!=0)
                return Action.None;
            return Evaluate(raw.motion,raw.buttons,raw.dx,raw.dy,raw.extra,Environment.TickCount,pauseOnMove);
        }
        internal Action Evaluate(ushort flags,ushort buttons,int dx,int dy,uint extra,int now,bool pauseOnMove) {
            // Touch-to-mouse promotion and absolute tablet samples must not pause their own score.
            if((extra&0xffffff00u)==0xff515700u)return Action.None;
            if((buttons&0x410)!=0)return Action.Stop; // vertical wheel or middle-button down
            if(!pauseOnMove || (flags&1)!=0 || unchecked(now-start)<200)return Action.None;
            if(unchecked(now-last)>300){distance=0;last=now;}
            distance+=Math.Abs((long)dx)+Math.Abs((long)dy);
            return distance>=64?Action.Pause:Action.None;
        }
    }

    internal sealed partial class MainWindow
    {
        readonly MouseBrake brake=new MouseBrake();
        readonly System.Diagnostics.Stopwatch resumeDelay=new System.Diagnostics.Stopwatch();
        bool pauseOnMove=true;
        string interrupted;
        void Brake(MouseBrake.Action reason) {
            if(cancel==null || listening || reason==MouseBrake.Action.None)return;
            if(reason==MouseBrake.Action.Stop) {
                interrupted="已通过滚轮或中键停止，进度归零。";
                Stop();
            } else if(!cancel.IsCancellationRequested){
                interrupted="鼠标移动，已暂停并释放触点。可继续演奏或点停止归零。";
                resumeDelay.Restart();
                Pause();
            }
        }
        void WatchMouse() {
            bool active=brake.Arm(Handle);
            if(remote!=null)remote.BrakeHint=active?(pauseOnMove?"移动暂停   ·   滚轮停止":"滚轮停止   ·   切窗中断"):"按住 Shift 或切窗中断";
            if(!active)Report("滚轮控制不可用。按住 Shift 或切换窗口可中断。",true);
        }
    }
}
