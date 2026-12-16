using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Diagnostics;

namespace PanNote
{
    internal sealed partial class MainWindow {
        string PreferenceFile {get{return Path.Combine(shelf.Root,"preferences.txt");}}
        void LoadPreferences(){
            try {
                if(!File.Exists(PreferenceFile))return;
                var data=File.ReadAllLines(PreferenceFile);
                if(data.Length!=6)return;
                var m=int.Parse(data[0]);var h=int.Parse(data[1]);var rate=int.Parse(data[2]);
                var mapping=data[3];
                if(m<0||m>3||!new[]{48,108,150,200}.Contains(h)||!new[]{50,75,90,100,110,125,150}.Contains(rate))return;
                if(mapping.Length!=9||mapping.Distinct().Count()!=9||mapping.Any(c=>c<'A'||c>'Z'))return;
                method=(KeyMode)m;holdMs=h;factor=rate/100.0;keys=mapping;board.Mapping=keys;
                pauseOnMove=data[4]!="0";remoteOn=data[5]!="0";
                speedButton.Text=factor.ToString("0.00")+" ×";
            }catch(Exception){Report("设置无法读取，已使用默认参数。",true);}
        }
        void SavePreferences(){
            try {
                File.WriteAllLines(PreferenceFile,new[]{((int)method).ToString(),holdMs.ToString(),((int)Math.Round(100*factor)).ToString(),
                    keys,pauseOnMove?"1":"0",remoteOn?"1":"0"});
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
                if(points.Length==9 && points.Distinct().Count()==9 && points.All(p=>rect.Contains(p)))return points;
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
