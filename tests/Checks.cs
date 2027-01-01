using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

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
                mock.Activate();
                Exception failure=null;
                using(var overlay=new Calibration(region,Instrument.Tian.Keys)){
                    overlay.Shown+=async (s,e)=>{
                        try {
                            await System.Threading.Tasks.Task.Delay(250);
                            var owner=new Target{Handle=overlay.Handle,Pid=ownPid};
                            if(Visible||!owner.Active()||overlay.Result.Length!=15)throw new IOException("Tian calibration obscured");
                            var r=new System.Drawing.Point(103,48);
                            var m=new System.Drawing.Point(region.Width-95,region.Height-128);
                            var expected=Instrument.GridFrom(r,m);
                            var taps=(System.Drawing.Point[])points.Clone();
                            taps[0]=new System.Drawing.Point(region.Width/2+96,region.Height-78);
                            taps[1]=r;taps[2]=m;taps[3]=expected[0];
                            expected[0].Offset(26,0);taps[4]=expected[0];
                            var series=Song.Demo("grid",180,"01234");
                            await System.Threading.Tasks.Task.Run(()=>Touch.Play(owner,region,taps,series,1,80,CancellationToken.None));
                            await System.Threading.Tasks.Task.Delay(180);
                            if(Visible||!overlay.Result.SequenceEqual(expected))throw new IOException("Tian alignment failed");
                            overlay.DialogResult=DialogResult.OK;
                        }catch(Exception ex){failure=ex;}
                        finally{if(overlay.DialogResult==DialogResult.None)overlay.DialogResult=DialogResult.Cancel;}
                    };
                    var outcome=ShowCalibration(overlay);
                    if(failure!=null)throw failure;
                    if(outcome!=DialogResult.OK || !Visible || Bounds!=original)throw new IOException("Tian owner restore failed");
                }
                Console.WriteLine("PASS native Tian calibration overlay, two anchors, B correction and main window restoration");
            }
        }
        internal async System.Threading.Tasks.Task TestRemote() {
            await TestCalibration();
            ChangeProfile(Instrument.Tian);
            if(keys.Length!=15||board.Song.InstrumentType!=profile||pads!=null)throw new IOException("Tian selection failed");
            using(var bmp=new System.Drawing.Bitmap(Width,Height)){
                DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,Width,Height));
                bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tian.png"));
            }
            using(var overlay=new Calibration(new System.Drawing.Rectangle(0,0,960,600),keys)){
                overlay.BeginCorners();
                if(overlay.Corner(new System.Drawing.Point(210,140)) || overlay.Corner(new System.Drawing.Point(110,140)) ||
                   !overlay.Corner(new System.Drawing.Point(810,400)) || overlay.Result[0]!=new System.Drawing.Point(510,400))
                    throw new IOException("Two-corner grid failed");
                pads=overlay.Result;
            }
            mapItems.Add(new Entry("目录自检","地图工坊 · 自检","https://www.mapforge.top/scores/test"));
            mapPage=1;mapHasMore=true;
            var roco=new Entry("手碟目录测试","九音","https://rocomusic.cn/scores/12345678-1111-2222-3333-123456789abc");
            mapItems.Add(roco);
            Switch(1);
            if(!IsMapTab || IsRocoTab || !tabs[1].Text.Contains("地图工坊") || tabs.Length!=3)throw new IOException("Tian online route wrong");
            if(catalog.Items.Count!=1 || !mapNext.Enabled || mapPrev.Enabled || convert.Visible ||
                !mapOpen.Visible || !source.Enabled || play.Enabled || preview.Enabled || !acquire.Enabled)
                throw new IOException("Directory state incorrect");
            search.Text="没有此曲";if(catalog.Items.Count!=0||!source.Enabled)throw new IOException("Directory filter incorrect");
            search.Text="自检";if(catalog.Items.Count!=1||!Selected.MapForge)throw new IOException("Directory credit matching incorrect");
            ChangeProfile(Instrument.Pan);
            if(mapItems.Count!=0 || mapPage!=0 || !convert.Visible || mapNext.Visible)
                throw new IOException("Directory not reset");
            results.Add(roco);
            results.Add(new Entry("错误网站","天钿","https://www.mapforge.top/scores/other"));
            Switch(1);
            if(IsMapTab||!IsRocoTab||mapOpen.Visible||!tabs[1].Text.Contains("洛克乐谱")||catalog.Items.Count!=1||Selected!=roco||search.Text!="")
                throw new IOException("Handpan online route wrong");
            results.Clear();Switch(2);
            Console.WriteLine("PASS separate online tabs, mixed-source rejection, filters and profile reset");
            if(pads!=null||keys.Length!=9)throw new IOException("Leaked grid across instrument switch");
            Console.WriteLine("PASS two-corner calibration and instrument switching");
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
            var old=Selected;
            string file=Path.Combine(shelf.Root,"test.pan");
            File.WriteAllText(file,Instrument.Tian.Examples().First().Export());
            ImportFiles(new[]{file});
            for(int i=0;i<100 && busy;i++)await System.Threading.Tasks.Task.Delay(25);
            if(busy||tab!=0||profile!=Instrument.Tian||catalog.Items.Count!=1||board.Song==null||board.Song.Hits.Count!=15)
                throw new IOException("PAN2 drag/import did not select correct profile.");
            ChangeProfile(Instrument.Pan);
            if(Selected!=old||catalog.Items.Count!=1||board.Song!=old.Cached) throw new IOException("Nine pad library not restored.");
            Console.WriteLine("PASS automatic PAN2 profile selection and original PAN1 shelf isolation");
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
        static void TianCore() {
            var inst=Instrument.Tian;
            var rows=inst.Examples().ElementAt(1);
            Check(new string(rows.Hits.Select(h=>inst.Keys[h.Pad]).ToArray())=="RTYUIFGHJKCVBNM","Tian three rows in game order");
            Check(rows.Hits.Select(h=>inst.Notes[h.Pad]).SequenceEqual(new[]{72,74,76,77,79,60,62,64,65,67,69,71,55,57,59}),"Tian MIDI pitches including bottom row");
            var numbers=Song.ReadKeys("BPM=60\n低5 低6 低7 1 2 3 4 5 6 7 高1 高2 高3 高4 高5","test",120,inst);
            Check(numbers.Hits.Select(h=>h.Pad).SequenceEqual(Enumerable.Range(0,15))&&numbers.Hits.Last().Time==14000,"15 numbered degrees and BPM");
            Check(Song.ReadKeys("低6 3 4 5 6 7 高1 高2 高3","test",120).Hits.Select(h=>h.Pad).SequenceEqual(Enumerable.Range(0,9)),"9 numbered degrees");
            Invalid(()=>Song.ReadKeys("低4 低5","invalid",120,inst),"invalid low digit rejected");
            var easy=Song.ReadKeys("BPM=120\nFHK R - I","test",120,inst,true);
            Check(easy.Hits.Select(h=>h.Time).SequenceEqual(new[]{0,0,0,500,1500}) &&
                Song.ReadKeys("FHK","legacy",120,inst).Hits.Last().Time==1000,"explicit MapForge chord groups vs legacy sequential letters");
            Invalid(()=>Song.ReadKeys("F[HK]","bad",120,inst,true),"readable mode rejects ambiguous brackets");
            Check(!MapLibrary.NextPage("<button disabled aria-label=\"next page\">",8) &&
                MapLibrary.NextPage("<button aria-label=\"next page\">",5),"MapForge pagination obeys next button");
            var unsorted=Song.ReadKeys("[UTF]","chord",120);
            Check(Midi.Parse(Midi.Write(unsorted),"a","b").Hits.Select(h=>h.Pad).SequenceEqual(unsorted.Hits.Select(h=>h.Pad)),"preserve rolled chord key order in MIDI");
            var grid=Instrument.Estimate(new System.Drawing.Size(2560,1440));
            Check(Math.Abs(grid[10].X-820)<5 && Math.Abs(grid[10].Y-200)<5 && Math.Abs(grid[2].X-1740)<5 &&
                Math.Abs(grid[2].Y-748)<5 && grid.Distinct().Count()==15,"15 estimated screenshot positions");
            var keys=Song.ReadKeys("BPM=120\nF:0@2 H:1@1 -:1/2 I:1@1/2","Duration",100,inst);
            Check(keys.Hits.Count==3 && keys.Hits[2].Time==750 && keys.Hits[0].Length==1000 && keys.Hits[2].Length==250,"workbench chord, rest and held notes");
            var round=Song.Import(keys.Export());
            Check(round.InstrumentType==inst && round.Export()==keys.Export(),"PAN2 preserves profile and lengths");
            var midi=Midi.Parse(Midi.Write(rows),"reloaded","test","",inst);
            Check(midi.Hits.Select(h=>h.Pad).SequenceEqual(rows.Hits.Select(h=>h.Pad)) && midi.Hits.All(h=>h.Length==260),"15-note MIDI timing round trip");
            var passage=keys.From(600,890);
            Check(passage.Hits.Count==2 && passage.Hits[0].Length==290 && passage.Hits[1].Length==140,"seek into sustained chord and crop both ends");
            var longNote=Song.ReadKeys("F:2@6","long",120,inst);
            Check(longNote.Duration==3000 && Player.Releases(longNote,1.5,108)[0]==2000 && Player.Releases(longNote,1.5,108,true)[0]==108,"sustain tail and fixed length switch");
            var split=Song.ReadKeys("I:1@5 I:1@1","same",120,inst);
            Check(Player.Releases(split,1,80)[0]==480,"retrigger before long note ends");
            var chord=Song.ReadKeys("[BI] N R","test",120,inst);
            var duplicate=Song.Import("PAN2 TIAN15\na\nb\n\n0 I 500\n0 I 800\n0 B 200");
            Check(duplicate.Hits.Count==2 && duplicate.Hits[0].Length==800,"merge duplicate notes and preserve longest gate");
            long tick=0;var masks=new List<int>();
            Touch.Sequence(duplicate,1,108,()=>tick,n=>tick+=n,(before,after,cancel)=>{if(before!=after)masks.Add(after);},()=>true,CancellationToken.None);
            Check(masks.SequenceEqual(new[]{16385,16384,0}),"independent high / low touch releases");
            bool released=false;tick=0;
            try { Touch.Sequence(duplicate,1,108,()=>tick,n=>tick+=n,(a,b,c)=>released=c&&a==16385&&b==0,()=>tick<50,CancellationToken.None); }
            catch(IOException){}
            Check(released,"Tian focus loss releases entire chord");
            int adjusted;
            var voicePlan=Touch.TwoVoices(duplicate,1,108,out adjusted);
            Check(adjusted==0 && voicePlan.Hits[0].Length==800 && voicePlan.Hits[1].Length==200,"untouched two-voice hold timing");
            var giant=Song.ReadKeys("["+inst.Keys+"]","full",120,inst);
            string original=giant.Export();
            voicePlan=Touch.TwoVoices(giant,1,108,out adjusted);
            Check(adjusted>0 && giant.Export()==original && voicePlan.Hits.Count==15 && voicePlan.Hits.Last().Time<=500,
                  "very large chord grouped without losing keys or changing source");
            tick=0;int pressed=0;
            Touch.Sequence(voicePlan,1,108,()=>tick,n=>tick+=n,(a,b,c)=>{
                if(Enumerable.Range(0,15).Count(k=>(b&(1<<k))!=0)>2)throw new Exception("touch exceeded 2 fingers");
                pressed|=b;
            },()=>true,CancellationToken.None);
            Check(pressed==32767,"all 15 chord pads received with <=2 fingers");
            var overlap=Song.ReadKeys("0 B 800\n0 I 900\n110 R 500\n180 T 500\n270 I 100","overlap",120,inst);
            voicePlan=Touch.TwoVoices(overlap,1.5,108,out adjusted);
            Check(adjusted!=0&&voicePlan.Hits.Count==5 && voicePlan.Hits[0].Length<voicePlan.Hits[2].Time,"overlapping retriggers at faster tempo");
            string shown="";tick=0;
            Player.Run(rows,inst.Keys,1,()=>true,(key,down)=>{if(down)shown+=key;},()=>tick,n=>tick+=n,CancellationToken.None);
            Check(shown=="RTYUIFGHJKCVBNM","15 key dispatch");
            Invalid(()=>Song.ReadKeys("I","bad",120),"9-note mode rejects Tian-only key");
            Invalid(()=>Song.ReadKeys("F:0@1/0","bad",120,inst),"reject invalid fraction");
            Invalid(()=>Song.ReadKeys("F:1@4000","bad",120,inst),"bound gate length");
            Invalid(()=>Song.Import("PAN2 TIAN15\nx\ny\n\n100 I -8"),"reject negative length");
            var converted=chord.ConvertTo(Instrument.Pan);
            Check(converted.Hits.All(h=>h.Pad<9) && converted.InstrumentType==Instrument.Pan && chord.InstrumentType==inst,"conversion leaves original untouched");
            var path=Path.Combine(Path.GetTempPath(),"PanNote-15-"+Guid.NewGuid().ToString("N"));
            var store=new Shelf(path);store.Add(chord);store.Add(converted);
            var saved=new Shelf(path);
            Check(saved.Items.Count==2 && saved.Failed==0 && saved.Items.Any(e=>e.Cached.InstrumentType==inst && e.Cached.Export()==chord.Export()),"mixed profiles and reload");
            var fixture="<a href=\"/scores/练习-1\" class=\"routehub-pack-card group\"><h3 class=\"routehub-pack-card__title\">A &amp; B</h3><span class=\"routehub-pack-card__author\">作者 abc</span><span class=\"routehub-card-chip tiandian-tag\">天钿变声器</span></a>";
            Check(MapLibrary.Parse(fixture.Replace("tiandian-tag","handpan-tag")).Count==0 &&
                MapLibrary.Parse(fixture.Replace("天钿变声器","九音手碟")).Count==0,"reject non-Tian and unverified cards");
            Check(MapLibrary.Page(2)=="https://www.mapforge.top/scores?instrument=tiandian-fifteen-v1&sort=newest&page=2","Tian scope kept on page two");
            var matches=MapLibrary.Search("测试作者",n=>{var p=new MapLibrary.DirectoryPage{HasMore=n==1};p.Add(new Entry("曲"+n,n==1?"甲":"测试作者","https://www.mapforge.top/scores/"+n));return p;});
            Check(matches.Count==1 && matches[0].Url.EndsWith("/2"),"search reaches second page in Tian directory");
            Check(MapLibrary.Parse(fixture).Single().Title=="A & B" && !MapLibrary.Valid("https://www.mapforge.top/scores/%2Fetc") &&
                !MapLibrary.Valid("https://www.mapforge.top.example/scores/1"),"MapForge catalog and URL constraints");
            using(var audio=Tone.Render(rows,1,CancellationToken.None)){
                var f=Path.Combine(path,"test.wav");File.WriteAllBytes(f,audio.ToArray());
                var back=Library.Open(f,inst);
                Check(back.InstrumentType==inst&&back.Hits.Count>=15&&back.Hits.Any(h=>h.Pad==14),"Tian WAV recognition");
            }
        }
        static void Core() {
            TianCore();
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
            var all=Library.Search("小星星",Instrument.Pan);
            Check(all.Count>0,"online search");
            Check(all.All(e=>!e.MapForge && Library.SafeUrl(e.Url)),"validated community directory entries");
            MapDirectory();
        }
        static void MapDirectory(){
            var page=MapLibrary.Search("",MapLibrary.Get);
            Check(page.Count>0&&page.All(x=>x.MapForge),"MapForge Tian-only directory, entries="+page.Count);
        }
        [STAThread] public static int Main(string[] args) {
            try {
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                if(args.Length==0) Core();
                else if(args[0]=="online") Online();
                else if(args[0]=="map")MapDirectory();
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
        // Register only our test form as a WM_TOUCH receiver. Mouse promotion exposes just the first finger.
        sealed class TouchReceiver:Form {
            [StructLayout(LayoutKind.Sequential)]
            struct Data {
                public int X,Y;
                public IntPtr Source;
                public uint Id,Flags,Mask,Time;
                public UIntPtr Extra;
                public uint Width,Height;
            }
            [DllImport("user32.dll")] static extern bool RegisterTouchWindow(IntPtr h,uint flags);
            [DllImport("user32.dll")] static extern bool GetTouchInputInfo(IntPtr h,int n,[Out] Data[] data,int size);
            [DllImport("user32.dll")] static extern bool CloseTouchInputHandle(IntPtr h);
            public readonly List<string> FingerLog=new List<string>();
            public readonly Dictionary<char,long> Hold=new Dictionary<char,long>();
            readonly Dictionary<char,long> down=new Dictionary<char,long>();
            System.Drawing.Point[] pads;
            public void Listen(System.Drawing.Point[] grid){
                pads=grid;
                if(!RegisterTouchWindow(Handle,2))throw new IOException("Cannot register test receiver");
            }
            protected override void WndProc(ref Message m){
                if(m.Msg!=0x240 || pads==null){base.WndProc(ref m);return;}
                int count=(int)(m.WParam.ToInt64()&65535);
                var data=new Data[count];
                try{
                    if(!GetTouchInputInfo(m.LParam,count,data,Marshal.SizeOf(typeof(Data)))){FingerLog.Add("error");return;}
                    foreach(var contact in data){
                        var pt=PointToClient(new System.Drawing.Point(contact.X/100,contact.Y/100));
                        int k=Array.FindIndex(pads,p=>Math.Abs(pt.X-p.X)<10 && Math.Abs(pt.Y-p.Y)<10);
                        if(k<0)continue;
                        // WM_TOUCH may batch multiple frames in a single message. Compare contact timestamps.
                        char key=Instrument.Tian.Keys[k];long now=contact.Time;
                        if((contact.Flags&2)!=0){down[key]=now;FingerLog.Add("+"+key);}
                        if((contact.Flags&4)!=0){FingerLog.Add("-"+key);if(down.ContainsKey(key))Hold[key]=unchecked((uint)(now-down[key]));down.Remove(key);}
                    }
                }finally{CloseTouchInputHandle(m.LParam);m.Result=IntPtr.Zero;}
            }
        }
        static void RemoteWindow() {
            using(var form=new TouchReceiver { Text="PanNote · 触控验证", TopMost=true, StartPosition=FormStartPosition.CenterScreen,
                ClientSize=new System.Drawing.Size(710,360) }) {
                string received="";
                bool complete=false;
                bool tian=false;var grid=Instrument.GridFrom(new System.Drawing.Point(85,70),new System.Drawing.Point(625,300));
                form.MouseClick+=(s,e)=>{
                    if(tian) {
                        int k=Array.FindIndex(grid,p=>Math.Abs(p.X-e.X)<12 && Math.Abs(p.Y-e.Y)<12);
                        received+=k<0?'?':Instrument.Tian.Keys[k];
                    }else if(e.X>=15 && e.X<690)received+=Song.DefaultKeys[(e.X-15)/75];
                };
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
                        tian=true;received="";
                        var rows=Instrument.Tian.Examples().ElementAt(1);
                        await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,area,grid,rows,1.5,108,CancellationToken.None));
                        await System.Threading.Tasks.Task.Delay(150);
                        Console.WriteLine("Tian contacts "+received);
                        if(received!="RTYUIFGHJKCVBNM")throw new IOException("Unexpected Tian contact sequence.");
                        form.Listen(grid);
                        var simultaneous=Song.ReadKeys("B:0@1 I:1@1/2","test",120,Instrument.Tian);
                        await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,area,grid,simultaneous,1,108,CancellationToken.None));
                        await System.Threading.Tasks.Task.Delay(180);
                        Console.WriteLine("WM_TOUCH "+String.Join(" ",form.FingerLog)+" "+String.Join(" ",form.Hold.Select(p=>p.Key+"="+p.Value+"ms")));
                        if(form.FingerLog.Count!=4 || !form.Hold.ContainsKey('B') || !form.Hold.ContainsKey('I') ||
                            form.Hold['B']-form.Hold['I']<100 || form.Hold['I']<120 || form.FingerLog.Last()!="-B")
                            throw new IOException("Missing simultaneous finger or wrong release time");
                        Console.WriteLine("PASS native two-contact chord including pad 15 with independent hold durations");
                        foreach(int size in new[]{3,5,15}){
                            form.FingerLog.Clear();form.Hold.Clear();
                            var all=Song.ReadKeys("["+Instrument.Tian.Keys.Substring(0,size)+"]","test",120,Instrument.Tian);
                            await System.Threading.Tasks.Task.Run(()=>Touch.Play(t,area,grid,all,1,150,CancellationToken.None));
                            await System.Threading.Tasks.Task.Delay(450);
                            Console.WriteLine("WM_TOUCH "+size+" notes "+form.FingerLog.Count+" packets "+form.Hold.Count+" holds "+String.Join(" ",form.FingerLog));
                            if(form.FingerLog.Count!=size*2||form.Hold.Count!=size)
                                throw new IOException("Missing grouped chord events for "+size+" pads");
                        }
                        Console.WriteLine("PASS three, five and fifteen notes delivered and released in pairs");
                        form.FingerLog.Clear();form.Hold.Clear();
                        using(var stop=new CancellationTokenSource()){
                            var held=Song.ReadKeys("B:0@8 I:1@8","cancel",120,Instrument.Tian);
                            bool canceled=false;
                            try{
                                await System.Threading.Tasks.Task.Run(()=>{
                                    stop.CancelAfter(260);
                                    Touch.Play(t,area,grid,held,1,108,stop.Token);
                                });
                            }catch(OperationCanceledException){canceled=true;}
                            await System.Threading.Tasks.Task.Delay(350);
                            Console.WriteLine("WM_TOUCH cancel "+String.Join(" ",form.FingerLog));
                            if(!canceled||form.Hold.Count!=2||form.FingerLog.Count!=4||form.Hold.Values.Max()>1300)
                                throw new IOException("Unexpected contacts after cancel");
                        }
                        Console.WriteLine("PASS interrupt long chord, both native contacts released");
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
