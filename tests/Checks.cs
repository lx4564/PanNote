using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;

namespace PanNote
{
    // Compiled only into Checks.exe. The target is always a disposable window in this process.
    internal sealed partial class MainWindow
    {
        async System.Threading.Tasks.Task TestCalibration() {
            var original=Bounds;
            using(var mock=new Form{StartPosition=FormStartPosition.Manual,Text="PanNote · 定位测试",
                Bounds=new System.Drawing.Rectangle(Left+40,Top+50,680,340)}) {
                mock.Show();mock.Activate();
                await System.Threading.Tasks.Task.Delay(300);
                var target=new Target{Handle=mock.Handle,Pid=ownPid};
                if(!target.Active())throw new IOException("Calibration test requires a foreground test window");
                var region=Touch.Area(target);
                if(!original.IntersectsWith(region))throw new IOException("Expected overlapping windows");
                var points=Enumerable.Range(0,9).Select(i=>new System.Drawing.Point(50+i*65,170)).ToArray();
                foreach(bool confirm in new[]{true,false}) {
                    mock.Activate();
                    Exception error=null;
                    using(var overlay=new Calibration(region,keys,confirm?null:points)) {
                        overlay.Shown+=async (s,e)=>{
                            try {
                                await System.Threading.Tasks.Task.Delay(250);
                                if(Visible || !mock.Visible || overlay.Bounds!=region)throw new IOException("Calibration obstructed");
                                if(!confirm)return;
                                var t=new Target{Handle=overlay.Handle,Pid=ownPid};
                                var song=Song.Demo("pads",160,"012345678");
                                await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,region,points,song,1,80,CancellationToken.None));
                                await System.Threading.Tasks.Task.Delay(160);
                                if(Visible || !overlay.Result.SequenceEqual(points))throw new IOException("Missing clicks or raised owner: "+overlay.Result.Length);
                                overlay.DialogResult=DialogResult.OK;
                            }catch(Exception ex){error=ex;}
                            finally{if(overlay.DialogResult==DialogResult.None)overlay.DialogResult=DialogResult.Cancel;}
                        };
                        var result=ShowCalibration(overlay);
                        if(error!=null)throw error;
                        if((result==DialogResult.OK)!=confirm || !Visible || Bounds!=original)throw new IOException("Restore after calibration failed");
                    }
                }
                Console.WriteLine("PASS overlapping windows, nine calibration taps, confirm, cancel and restore");
            }
        }
        internal async System.Threading.Tasks.Task TestRemote() {
            await TestCalibration();
            if(tab!=2||board.Song==null)throw new IOException("Missing demo");
            acquire.PerformClick();
            Switch(0);
            if(catalog.Items.Count!=1 || !File.Exists(Shelf.MidiPath(Selected)))throw new IOException("Library UI failed");
            search.Text="没有此曲";
            if(catalog.Items.Count!=0 || board.Song!=null)throw new IOException("no-match filter failed");
            search.Text="九键";
            if(catalog.Items.Count!=1 || board.Song==null)throw new IOException("personal search failed");
            shelf.Remove(Selected);Filter(null);
            using(var delayed=new System.Windows.Forms.Timer{Interval=300}) {
                delayed.Tick+=(o,z)=>{
                    delayed.Stop();
                    var d=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Owner==this && x.Visible && x.Text.StartsWith("回收站"));
                    if(d==null)d=OwnedForms.FirstOrDefault();
                    if(d==null)return;
                    using(var bmp=new System.Drawing.Bitmap(d.Width,d.Height)){
                        d.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,d.Width,d.Height));
                        bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"restore.png"));
                    }
                    var btn=d.Controls.OfType<Button>().FirstOrDefault(b=>b.Text=="恢复到曲库");
                    if(btn==null)d.Close();else btn.PerformClick();
                };
                delayed.Start();Controls.OfType<Button>().First(b=>b.Text=="回收站").PerformClick();
            }
            if(Selected==null || !File.Exists(Shelf.MidiPath(Selected)) || shelf.Removed().Items.Count!=0)
                throw new IOException("Archive restore failed");
            Console.WriteLine("PASS library tab add, search and recycle bin restore");
            using(var test=new Form{Text="PanNote · 遥控联调",StartPosition=FormStartPosition.CenterScreen,TopMost=true,
                ClientSize=new System.Drawing.Size(830,370)}) {
                int taps=0;
                test.MouseClick+=(s,e)=>taps++;
                var t=new Target{Handle=test.Handle,Pid=(uint)Process.GetCurrentProcess().Id,Caption="测试音区"};
                windows.Items.Add(t);windows.SelectedItem=t;
                var bounds=Touch.Area(t);
                pads=Enumerable.Range(0,9).Select(i=>new System.Drawing.Point(66+i*85,193)).ToArray();
                RememberPads(t,bounds.Size,pads);
                if(!pads.SequenceEqual(ReadPads(t,bounds.Size))||ReadPads(t,new System.Drawing.Size(712,422))!=null)
                    throw new IOException("Layout cache mismatch");
                factor=.9;pauseOnMove=false;SavePreferences();factor=1;pauseOnMove=true;LoadPreferences();
                if(factor!=.9 || pauseOnMove)throw new IOException("Preferences not preserved");
                factor=1;pauseOnMove=true;SavePreferences();
                Console.WriteLine("PASS layout reuse, size check and preferences");
                calibratedSize=bounds.Size;State();test.Show();test.Activate();
                await System.Threading.Tasks.Task.Delay(480);
                if(remote==null || !remote.Presented || !t.Active())throw new IOException("Missing remote");
                Action<int> press=x=>{
                    if(!t.Active()) throw new IOException("Test form not active");
                    Tests.RemoteClick(remote,x);
                };
                press(40);
                await System.Threading.Tasks.Task.Delay(800);
                if(taps<1 || cursor<400 || cancel==null)throw new IOException("Start failed "+status.Text);
                press(40);
                await System.Threading.Tasks.Task.Delay(200);
                if(cancel!=null || cursor==0)throw new IOException("Pause failed");
                int at=cursor;
                press(176);
                if(cursor!=at+5000)throw new IOException("Skip forward failed");
                press(40);
                await System.Threading.Tasks.Task.Delay(620);
                if(cancel==null || cursor<=at+5000)throw new IOException("Resume failed "+status.Text);
                press(112);
                await System.Threading.Tasks.Task.Delay(360);
                if(cancel==null || cursor>=at+4000)throw new IOException("Live seek failed "+status.Text);
                press(242);
                await System.Threading.Tasks.Task.Delay(160);
                if(cancel!=null || cursor!=0 || !t.Active())throw new IOException("Stop failed "+status.Text);
                Console.WriteLine("PASS floating remote, foreground, play, pause, seek, resume, stop. Received "+taps+" notes.");
                var dense=new Song("dense","test");
                for(int i=0;i<100;i++) dense.Hits.Add(new Hit(i*95,i%9));
                board.Song=dense;track.SetSong(dense);cursor=0;holdMs=108;
                Start(false,false);
                await System.Threading.Tasks.Task.Delay(650);
                if(!brake.Active || cancel==null)throw new IOException("Mouse stop did not arm or self-triggered: "+status.Text);
                Brake(brake.Evaluate(0,0,89,0,0,Environment.TickCount,true));
                await System.Threading.Tasks.Task.Delay(200);
                int frozen=taps;
                if(cancel!=null||brake.Active||cursor<200)throw new IOException("Motion pause failed");
                await System.Threading.Tasks.Task.Delay(240);
                if(taps!=frozen)throw new IOException("Contacts after pause");
                Start(false,false);
                await System.Threading.Tasks.Task.Delay(360);
                if(taps<=frozen || cancel==null)throw new IOException("No contacts on resume");
                Brake(brake.Evaluate(0,0x400,0,0,0,Environment.TickCount,true));
                await System.Threading.Tasks.Task.Delay(180);
                frozen=taps;
                if(cancel!=null || cursor!=0 || brake.Active)throw new IOException("Wheel stop failed");
                await System.Threading.Tasks.Task.Delay(220);
                if(taps!=frozen)throw new IOException("Stray touches after wheel stop");
                Console.WriteLine("PASS dense sequence with simulated motion and wheel packets, no stray touches");
                timer.Stop();SetEnd(450);Start(false,false);
                await System.Threading.Tasks.Task.Delay(830);
                if(cancel!=null || cursor!=0 || taps-frozen>5 || taps==frozen)throw new IOException("End marker failed: "+status.Text);
                Console.WriteLine("PASS section auto-stop, received "+(taps-frozen)+" notes.");
                timer.Start();SetEnd(0);
                if(Tests.BackgroundWheel) {
                    remoteOn=false;Tick();
                    var p=Cursor.Position;
                    var work=Screen.FromPoint(p).WorkingArea;
                    test.Location=new System.Drawing.Point(Math.Max(work.Left,Math.Min(work.Right-test.Width,p.X-test.Width/2)),
                        Math.Max(work.Top,Math.Min(work.Bottom-test.Height,p.Y-test.Height/2)));
                    await System.Threading.Tasks.Task.Delay(200);
                    Start(false,false);
                    await System.Threading.Tasks.Task.Delay(690);
                    if(cancel==null||!brake.Active||!Tests.TryWheel(t))throw new IOException("Test cursor not on target, wheel was not sent.");
                    await System.Threading.Tasks.Task.Delay(330);
                    int stopped=taps;
                    if(cancel!=null||cursor!=0||!t.Active()||brake.Active||interrupted==null||!interrupted.Contains("滚轮"))
                        throw new IOException("OS wheel did not stop the background player: "+status.Text);
                    await System.Threading.Tasks.Task.Delay(240);
                    if(taps!=stopped)throw new IOException("Contacts after wheel stop");
                    Console.WriteLine("PASS native wheel in target window stopped background player, no late taps.");
                }
                windows.SelectedIndex=0;test.Close();
            }
        }
    }
    static class Tests
    {
        internal static bool BackgroundWheel;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessageW(IntPtr handle,uint message,IntPtr w,IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern void mouse_event(uint flags,uint x,uint y,int data,UIntPtr extra);
        // Wheel event only, with the cursor and foreground verified on our own test surface.
        static void WheelTest() {
            bool passed=false;
            using(var d=new BrakeCheck()){
                d.StartPosition=FormStartPosition.Manual;d.TopMost=true;
                var p=Cursor.Position;
                d.Location=new System.Drawing.Point(p.X-d.Width/2,p.Y-d.Height/2);
                d.Shown+=async(s,e)=>{
                    d.Activate();
                    var target=new Target{Handle=d.Handle,Pid=(uint)Process.GetCurrentProcess().Id};
                    await System.Threading.Tasks.Task.Delay(1850);
                    if(!d.IsDisposed && target.Active() && Touch.Visible(target,Cursor.Position) &&
                        d.ClientRectangle.Contains(d.PointToClient(Cursor.Position))) {
                        mouse_event(0x800,0,0,-120,UIntPtr.Zero);
                        await System.Threading.Tasks.Task.Delay(500);
                        passed=d.WheelPassed;
                    }
                    if(!d.IsDisposed)d.Close();
                };
                Application.Run(d);
            }
            Check(passed,"Windows mouse wheel routed to stop during touch output");
        }
        internal static bool TryWheel(Target t) {
            if(!t.Active() || !Touch.Visible(t,Cursor.Position) || !Touch.Area(t).Contains(Cursor.Position) ||
                t.Pid!=(uint)Process.GetCurrentProcess().Id)return false;
            mouse_event(0x800,0,0,-120,UIntPtr.Zero);
            return true;
        }
        internal static void RemoteClick(Remote remote,int x) {
            var pt=new System.Drawing.Point(x*remote.Width/394,remote.Height/2);
            var owner=new Target{Handle=remote.Handle};
            if(!Touch.Visible(owner,remote.PointToScreen(pt)))throw new IOException("Remote not on top");
            var packed=new IntPtr(pt.X|(pt.Y<<16));
            SendMessageW(remote.Handle,0x201,new IntPtr(1),packed);
            SendMessageW(remote.Handle,0x202,IntPtr.Zero,packed);
        }
        static void Check(bool good,string label) {
            if(!good) throw new Exception("FAIL: "+label);
            Console.WriteLine("PASS "+label);
        }
        static void Invalid(Action a,string name) {
            try { a(); } catch(InvalidDataException) { Check(true,name); return; }
            Check(false,name);
        }
        static byte[] Hex(string s) { return s.Split(' ').Select(b=>Convert.ToByte(b,16)).ToArray(); }
        static void Core() {
            using(var brake=new MouseBrake()){
                brake.Reset(0);
                Check(brake.Evaluate(0,0,200,0,0,20,true)==MouseBrake.Action.None,"ignore startup movement");
                Check(brake.Evaluate(1,0,30000,2000,0,300,true)==MouseBrake.Action.None,"ignore absolute touches");
                Check(brake.Evaluate(0,0,200,0,0xff515780,300,true)==MouseBrake.Action.None,"ignore synthetic touch movement");
                Check(brake.Evaluate(0,0,38,0,0,400,true)==MouseBrake.Action.None && brake.Evaluate(0,0,0,-42,0,420,true)==MouseBrake.Action.Pause,"mouse motion pause");
                Check(brake.Evaluate(0,0x400,0,0,0,100,false)==MouseBrake.Action.Stop && brake.Evaluate(0,0x10,0,0,0,100,false)==MouseBrake.Action.Stop,"wheel and middle stop instantly");
            }
            var demo=Song.Demos()[0];
            var txt=Song.ReadKeys("BPM=100\nB [FJ] - U","晚风测试",120);
            Check(txt.Hits.Count==4 && txt.Hits.Last().Time==1800,"pasted keys, chord and rests");
            var cut=txt.From(550);
            Check(cut.Hits.Count==3 && cut.Hits[0].Time==50 && cut.Hits[2].Time==1250 && txt.Hits.Count==4,"seek keeps timing and source");
            Check(txt.Rating<100 && demo.Rating==100,"recommendation and chord density");
            Invalid(()=>Song.ReadKeys("B [F", "a",110),"reject invalid pasted score");
            string root=Path.Combine(Path.GetTempPath(),"PanNote-check-"+Guid.NewGuid().ToString("N"));
            var disk=new Shelf(root);
            var saved=disk.Add(txt);
            Check(File.Exists(Shelf.MidiPath(saved)) && Library.Open(Shelf.MidiPath(saved)).Hits.Count==4,"automatic MIDI creation");
            Check(disk.Add(txt)==saved && saved.Matches("晚风") && saved.Matches("文本"),"search and duplicate handling");
            var again=new Shelf(root);
            Check(again.Items.Count==1 && again.Items[0].Cached.Rating==txt.Rating,"persistent local library");
            again.Remove(again.Items[0]);
            Check(new Shelf(root).Items.Count==0 && Directory.GetDirectories(Path.Combine(root,"Removed")).Length==1,"recoverable deletion");
            var recovered=again.Removed().Items.Single();
            again.Restore(recovered);
            Check(new Shelf(root).Items.Single().Cached.Export()==txt.Export() && File.Exists(Shelf.MidiPath(recovered))
                && again.Removed().Items.Count==0,"restore archived score and MIDI");
            again.Remove(recovered);
            Check(Song.Import(demo.Export()).Export()==demo.Export(),"PAN roundtrip");
            Invalid(()=>Song.Import("PAN1\na\nb\n\n0 Q"),"reject arbitrary keys");
            Invalid(()=>Song.Import("PAN1\na\nb\n\n9 T\n0 Y"),"reject unsorted times");
            string midi="4D 54 68 64 00 00 00 06 00 01 00 02 01 E0 4D 54 72 6B 00 00 00 0C 83 60 FF 51 03 0F 42 40 00 FF 2F 00 4D 54 72 6B 00 00 00 18 00 90 2D 70 83 60 34 70 83 60 35 70 00 99 3C 70 00 90 3D 00 00 FF 2F 00";
            var song=Midi.Parse(Hex(midi),"m","local");
            Check(song.Hits.Count==3 && song.Hits[1].Time==500 && song.Hits[2].Time==1500 && song.Shift==0,"MIDI tempo, running status, drum and zero velocity");
            Invalid(()=>Midi.Parse(Hex(midi).Take(50).ToArray(),"m",""),"truncated MIDI");
            var chord=Song.Import("PAN1\na\nb\n\n0 BF\n40 B\n140 H");
            long clock=0; var log="";
            Action<char,bool> send=(c,down)=>log+=down?c:char.ToLowerInvariant(c);
            Player.Run(chord,Song.DefaultKeys,1,()=>true,send,()=>clock,n=>clock+=n,CancellationToken.None);
            Check(log=="BFbBfbHh","chord, re-strike, key up");
            log="";clock=0;
            try { Player.Run(chord,Song.DefaultKeys,1,()=>clock<15,send,()=>clock,n=>clock+=n,CancellationToken.None); }
            catch(IOException) {}
            Check(log=="BFbf","focus loss releases all notes");
            log=""; clock=0;
            using(var cts=new CancellationTokenSource()) {
                try {
                    Player.Run(chord,Song.DefaultKeys,1,()=>true,send,()=>clock,n=>{clock+=n;cts.Cancel();},cts.Token);
                } catch(OperationCanceledException) {}
            }
            Check(log=="BFbf","cancel releases all notes");
            Check(Midi.Parse(Midi.Write(demo),"test","").Hits.Select(h=>h.Time).SequenceEqual(demo.Hits.Select(h=>h.Time)),"MIDI output timing");
            var frames=new List<int>(); clock=0;
            Touch.Sequence(chord,1,108,()=>clock,n=>clock+=n,(previous,next,canceled)=>{
                if(previous!=next) frames.Add(next);
            },()=>true,CancellationToken.None);
            Check(frames.SequenceEqual(new[]{3,2,3,1,9,8,0}),"touch chord, retrigger, overlap and release");
            bool released=false;clock=0;
            try {Touch.Sequence(chord,1,108,()=>clock,n=>clock+=n,(previous,next,canceled)=>{
                released=canceled && previous==3 && next==0;
            },()=>clock<10,CancellationToken.None);}
            catch(IOException) {}
            Check(released,"touch canceled when focus is lost");
            var raised=new List<Hit>();
            for(int i=0;i<9;i++) raised.Add(new Hit(i*200,Song.Pitches[i]+12));
            var transposed=Midi.Map(raised,new Song("octave","test"));
            var fitted=disk.Add(transposed);
            Check(fitted.Cached.OriginalMisses>0 && fitted.Cached.Rating==97 && new Shelf(root).Items.First().Cached.Shift==-12,"complete score assessment persists");
            Check(transposed.Shift==-12 && transposed.Rounded==0,"automatic transposition");
            var src=new Song("test","PanNote");
            for(int i=0;i<9;i++) src.Hits.Add(new Hit(i*500,i));
            string file=Path.Combine(Path.GetTempPath(),"PanNote_"+Guid.NewGuid()+".wav");
            try {
                using(var wav=Tone.Render(src,1,CancellationToken.None)) File.WriteAllBytes(file,wav.ToArray());
                var decoded=Audio.Decode(file);
                Check(decoded.Length>32000,"Windows audio decoder");
                var result=Melody.Extract(decoded,"test");
                var audio=disk.Add(Library.Open(file));
                Check(Library.Open(Shelf.MidiPath(audio)).Hits.Count==9 && File.Exists(file),"audio to shelf to MIDI");
                Console.WriteLine(result.Export());
                Check(result.Hits.Select(h=>h.Pad).SequenceEqual(Enumerable.Range(0,9)),"nine reference tones");
            } finally { File.Delete(file); }
            Invalid(()=>Melody.Extract(new float[8000],"silent"),"reject silence");
        }
        static void Online() {
            var all=Library.Search("小星星");
            Check(all.Count>0,"online search");
            foreach(var e in all.Take(3)) Console.WriteLine(e.Title+" "+e.Credit);
            var song=Library.Download(all[0]);
            Check(song.Hits.Count>0,"online MIDI to nine pads, "+song.Hits.Count+" notes");
        }
        [STAThread] public static int Main(string[] args) {
            try {
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                if(args.Length==0) Core();
                else if(args[0]=="online") Online();
                else if(args[0]=="wave") {
                    var reference=new Song("reference","test");
                    for(int p=0;p<9;p++) reference.Hits.Add(new Hit(p*500,p));
                    using(var wav=Tone.Render(reference,1,CancellationToken.None)) File.WriteAllBytes(args[1],wav.ToArray());
                }
                else if(args[0]=="audio") {
                    var song=Library.Open(args[1]); Console.WriteLine(song.Export());
                    Check(song.Hits.Select(h=>h.Pad).SequenceEqual(Enumerable.Range(0,9)),"encoded reference tones");
                }
                else if(args[0]=="wheel") WheelTest();
                else if(args[0]=="remote") {
                    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                    RemoteWindow();
                }
                else {BackgroundWheel=args[0]=="integration";Window();}
                return 0;
            } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        }
        static void Window() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool mainOk=false;
            using(var main=new MainWindow(Path.Combine(Path.GetTempPath(),"PanNote-ui-"+Guid.NewGuid().ToString("N")))) {
                main.Shown+=async (sender,args)=>{
                    await System.Threading.Tasks.Task.Delay(300);
                    if(main.Visible) {
                        using(var full=new System.Drawing.Bitmap(main.Width,main.Height)) {
                            main.DrawToBitmap(full,new System.Drawing.Rectangle(0,0,main.Width,main.Height));
                            full.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview.png"));
                        }
                        var buttons=main.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).ToList();
                        var listen=buttons.First(b=>b.Text=="本地试听");
                        var stop=buttons.First(b=>b.Text=="停止");
                        listen.PerformClick();
                        await System.Threading.Tasks.Task.Delay(500);
                        var line=main.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Timeline>()).First();
                        Console.WriteLine("Preview position: "+line.Value);
                        bool playing=line.Value>0;line.Seek(3400);
                        await System.Threading.Tasks.Task.Delay(500);
                        Console.WriteLine("After seek: "+line.Value);
                        bool jumped=line.Value>=3400;listen.PerformClick();
                        await System.Threading.Tasks.Task.Delay(150);
                        Console.WriteLine("Paused: "+line.Value);
                        stop.PerformClick();
                        await System.Threading.Tasks.Task.Delay(200);
                        Console.WriteLine("After stop: "+line.Value);
                        mainOk=playing&&jumped&&line.Value==0;
                        foreach(string name in new[]{"参数","粘贴谱","触控自检"}) {
                            var b=buttons.Concat(main.Controls.OfType<Button>()).First(x=>x.Text==name);
                            var delayed=new System.Windows.Forms.Timer{Interval=name=="触控自检"?2200:280};
                            delayed.Tick+=(o,z)=>{
                                delayed.Stop();
                                var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x!=main && x.Visible);
                                if(dialog!=null){
                                    using(var bmp=new System.Drawing.Bitmap(dialog.Width,dialog.Height)){
                                        dialog.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                                        bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));
                                    }
                                    dialog.Close();
                                }
                                delayed.Dispose();
                            };
                            delayed.Start();b.PerformClick();
                        }
                    }
                    try {await main.TestRemote();}
                    catch(Exception ex) {Console.WriteLine(ex);mainOk=false;}
                    main.Close();
                };
                Application.Run(main);
            }
            Check(mainOk,"preview, seek, pause and stop");
            using(var form=new Form { Text="PanNote · 按键验证",KeyPreview=true }) {
                string log="";
                form.KeyDown+=(s,e)=>log+=e.KeyCode.ToString();
                form.KeyUp+=(s,e)=>log+=e.KeyCode.ToString().ToLowerInvariant();
                form.Shown+=async (s,e)=>{
                    try {
                        var t=new Target { Handle=form.Handle,Pid=(uint)Process.GetCurrentProcess().Id };
                        await System.Threading.Tasks.Task.Delay(300);
                        await System.Threading.Tasks.Task.Run(()=>{
                            var score=Song.Import("PAN1\ntest\nself\n\n0 B\n160 FY\n320 U");
                            foreach(KeyMode method in new[]{KeyMode.VirtualKey,KeyMode.ScanCode,KeyMode.WindowMessage}) {
                                var watch=Stopwatch.StartNew();
                                Player.Run(score,Song.DefaultKeys,1,()=>t.Active()&&!Native.Abort(),
                                    (key,down)=>Native.Send(t,method,key,down),()=>watch.ElapsedMilliseconds,Thread.Sleep,CancellationToken.None,150);
                                Thread.Sleep(100);
                            }
                        });
                        await System.Threading.Tasks.Task.Delay(150);
                    } catch(Exception ex) { Console.WriteLine(ex.Message); }
                    form.Close();
                };
                Application.Run(form);
                Check(log=="BbFYfyUuBbFYfyUuBbFYfyUu","Win32 three input modes "+log);
            }
            RemoteWindow();
        }
        static void RemoteWindow() {
            using(var form=new Form { Text="PanNote · 触控验证", TopMost=true, StartPosition=FormStartPosition.CenterScreen,
                ClientSize=new System.Drawing.Size(710,360) }) {
                string received="";
                bool complete=false;
                form.MouseClick+=(s,e)=>received+=Song.DefaultKeys[(e.X-15)/75];
                form.Shown+=async (s,e)=>{
                    try {
                        form.Activate();
                        await System.Threading.Tasks.Task.Delay(400);
                        var t=new Target {Handle=form.Handle,Pid=(uint)Process.GetCurrentProcess().Id};
                        var area=Touch.Area(t);
                        var points=Enumerable.Range(0,9).Select(k=>new System.Drawing.Point(50+k*75,160)).ToArray();
                        using(var overlay=new Calibration(area,Song.DefaultKeys)) {
                            overlay.Shown+=(a,b)=>overlay.BeginInvoke(new Action(()=>{
                                Console.WriteLine("Calibration bounds "+overlay.Bounds+" vs "+area);
                                overlay.DialogResult=DialogResult.Cancel;
                            }));
                            overlay.ShowDialog(form);
                        }
                        form.Activate();
                        await System.Threading.Tasks.Task.Delay(400);
                        using(var remote=new Remote(1.5f)) {
                            string actions="";
                            remote.Toggle=()=>actions+="T";remote.Halt=()=>actions+="S";remote.Jump=ms=>actions+=ms<0?"-":"+";
                            if(!remote.DockTo(area,points)) throw new IOException("remote position failed");
                            Console.WriteLine("before remote: "+t.Active());
                            remote.Present();
                            await System.Threading.Tasks.Task.Delay(250);
                            foreach(int x in new[]{40,112,176,242})RemoteClick(remote,x);
                            Console.WriteLine("actions "+actions+" target active "+t.Active()+" remote foreground "+(Native.GetForegroundWindow()==remote.Handle)+" size "+remote.Size);
                            if(actions!="T-+S"||!t.Active())throw new IOException("remote lost focus or missed button");
                            Console.WriteLine("Remote buttons "+actions+", target still active");
                            using(var bmp=new System.Drawing.Bitmap(remote.Width,remote.Height)){
                                remote.DrawToBitmap(bmp,remote.ClientRectangle);
                                bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"remote.png"));
                            }
                        }
                        var scale=new Song("touch","self");
                        for(int k=0;k<9;k++) scale.Hits.Add(new Hit(240*k,k));
                        await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,area,points,scale,1,108,CancellationToken.None));
                        await System.Threading.Tasks.Task.Delay(160);
                        Console.WriteLine("Touch scale "+received);
                        if(received!=Song.DefaultKeys) throw new IOException("Unexpected contact sequence.");
                        received="";
                        var chords=Song.Import("PAN1\ntest\nself\n\n0 BF\n200 TYU\n340 H\n480 B");
                        await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,area,points,chords,1,108,CancellationToken.None));
                        await System.Threading.Tasks.Task.Delay(160);
                        Console.WriteLine("Touch rolled chords "+received);
                        if(received!="BFTYUHB") throw new IOException("Unexpected chord sequence.");
                        complete=true;
                    } catch(Exception ex) {Console.WriteLine(ex);}
                    form.Close();
                };
                Application.Run(form);
                Check(complete,"Windows touch sequence and rolled chords");
            }
        }
    }
}
