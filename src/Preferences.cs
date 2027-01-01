using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Diagnostics;

namespace PanNote
{
    internal sealed partial class MainWindow {
        string PreferenceFile {get{return Path.Combine(shelf.Root,profile.IsTian?"preferences-tian.txt":"preferences.txt");}}
        string ActiveFile {get{return Path.Combine(shelf.Root,"instrument.txt");}}
        void LoadInstrument(){
            try{if(File.Exists(ActiveFile) && File.ReadAllText(ActiveFile)=="tian")profile=Instrument.Tian;}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            ApplyProfile();
        }
        void ApplyProfile(){
            keys=profile.Keys;holdMs=108;method=KeyMode.Touch;factor=1;pauseOnMove=remoteOn=true;shortTaps=false;
            speedButton.Text="1.00 ×";board.Mapping=keys;
            LoadPreferences();
            Text="PanNote   ·   "+profile.Name;
            tabs[1].Text=profile.IsTian?"地图工坊 · 15 音":"洛克乐谱 · 九音";
            demos=profile.Examples().Select(s=>new Entry(s)).ToList();
            for(int i=0;i<instruments.Length;i++){
                bool selected=i==(profile.IsTian?1:0);
                instruments[i].ForeColor=selected?Style.Base:Style.Slate;
                instruments[i].Surface=selected?(i==0?Style.Mint:Style.Lilac):Style.Fill;
                instruments[i].Invalidate();
            }
            board.Invalidate();
        }
        void ChangeProfile(Instrument next){
            if(profile==next||busy||cancel!=null)return;
            StopAudition();
            if(remote!=null)remote.Dismiss();
            pads=null;lastArea=Rectangle.Empty;profile=next;results.Clear();mapItems.Clear();mapMatches.Clear();searched=mapSearching=mapHasMore=false;mapPage=0;
            updating=true;search.Clear();updating=false;
            Array.Clear(queries,0,queries.Length);ApplyProfile();
            Switch(shelf.Items.Any(e=>e.Cached.InstrumentType==profile)?0:2);
            try{File.WriteAllText(ActiveFile,profile.IsTian?"tian":"pan");}
            catch(Exception ex){Report("无法记住当前乐器 · "+ex.Message,true);}
        }
        void LoadPreferences(){
            try {
                if(!File.Exists(PreferenceFile))return;
                var data=File.ReadAllLines(PreferenceFile);
                if(data.Length!=6 && data.Length!=7)return;
                var m=int.Parse(data[0]);var h=int.Parse(data[1]);var rate=int.Parse(data[2]);
                var mapping=data[3];
                if(m<0||m>3||!new[]{48,108,150,200}.Contains(h)||!new[]{50,75,90,100,110,125,150}.Contains(rate))return;
                if(!profile.Valid(mapping))return;
                method=(KeyMode)m;holdMs=h;factor=rate/100.0;keys=mapping;board.Mapping=keys;
                shortTaps=profile.IsTian && data.Length>6 && data[6]=="1";
                pauseOnMove=data[4]!="0";remoteOn=data[5]!="0";
                speedButton.Text=factor.ToString("0.00")+" ×";
            }catch(Exception){Report("设置无法读取，已使用默认参数。",true);}
        }
        void SavePreferences(){
            try {
                File.WriteAllLines(PreferenceFile,new[]{((int)method).ToString(),holdMs.ToString(),((int)Math.Round(100*factor)).ToString(),
                    keys,pauseOnMove?"1":"0",remoteOn?"1":"0",shortTaps?"1":"0"});
            } catch(Exception ex){Report("设置未保存 · "+ex.Message,true);}
        }
        string LayoutFile(Target t,Size size){
            using(var app=Process.GetProcessById((int)t.Pid)){
                return Path.Combine(shelf.Root,"layout-"+Shelf.SafeName(app.ProcessName)+"-"+size.Width+"x"+size.Height+"-"+keys+".txt");
            }
        }
        Point[] ReadPads(Target target,Size size){
            try {
                string file=LayoutFile(target,size);
                if(!File.Exists(file))return null;
                var points=File.ReadAllLines(file).Select(line=>{
                    var xy=line.Split(' ');return new Point(int.Parse(xy[0]),int.Parse(xy[1]));
                }).ToArray();
                var rect=new Rectangle(Point.Empty,size);rect.Inflate(-3,-3);
                if(points.Length==profile.Count && points.Distinct().Count()==profile.Count && points.All(p=>rect.Contains(p)))return points;
            }catch(Exception){ }
            return null;
        }
        void RememberPads(Target target,Size size,Point[] locations){
            try {
                File.WriteAllLines(LayoutFile(target,size),locations.Select(p=>p.X+" "+p.Y));
            }catch(Exception){Report("音区已在本次运行生效，未能保存到磁盘。",true);}
        }
    }
}
