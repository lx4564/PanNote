using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PanNote
{
    internal sealed partial class Song
    {
        public int OriginalMisses;
        public int Count {get{return Hits.Count+Merged;}}
        public int Fit {get{return (int)Math.Round(100.0*(Count-Rounded)/Count);}}
        public string Compatibility {
            get {
                if(OriginalMisses==0 && Rounded==0) return "原调匹配";
                return Rounded==0?"移调匹配":"需要近似音";
            }
        }
        public int Tight {
            get {
                int n=0;
                for(int i=1;i<Hits.Count;i++) if(Hits[i].Time-Hits[i-1].Time<36 && (!InstrumentType.IsTian || Hits[i].Time!=Hits[i-1].Time)) n++;
                return n;
            }
        }
        public int Rating {
            get {
                double penalty=100.0*(Rounded+Merged+.4*Tight)/Count+(Shift==0?0:3);
                return Math.Max(0,100-(int)Math.Ceiling(penalty));
            }
        }
        public string Recommendation {
            get {return Rating>=90?"优先推荐":Rating>=70?"适合演奏":"建议试听";}
        }
        public string Details() {
            return Recommendation+"   ·   "+Rating+" / 100\n\n原调直接匹配 "+(Count-OriginalMisses)+" / "+Count+
                " 个音符\n移调 "+Shift+" 个半音后匹配 "+Fit+"%\n近似替换 "+Rounded+" 个，合并 "+Merged+
                " 个\n相邻不足 36 毫秒的音符 "+Tight+" 个"+(InstrumentType.IsTian?"（同拍和弦除外）":"（含和弦）")+"\n\n推荐分衡量与当前乐器的适配程度。按近似、合并和密集音比例扣分，整体移调另扣 3 分。音频转谱分数仅针对提取到的旋律，无法评价识别准确率。"+(InstrumentType.IsTian?"\n\n天钿触控同时保留两个音。更多重叠音会分组或缩短，原谱、试听与导出保留谱面时值。":"");
        }
        public Song From(int ms,int end=0) {
            if(ms<=0 && end==0) return this;
            var part=new Song(Title,Credit,Url,InstrumentType);
            foreach(Hit h in Hits) {
                if(end>0 && h.Time>=end) break;
                if(h.Time<ms && h.Time+h.Length<=ms)continue;
                int a=Math.Max(h.Time,ms),b=h.Time+h.Length;
                if(end>0)b=Math.Min(b,end);
                part.Hits.Add(new Hit(a-ms,h.Pad,Math.Max(0,b-a)));
            }
            if(part.Hits.Count==0) throw new InvalidDataException("当前位置之后没有音符，请往前拖一点。");
            part.MergeUnisons();part.Validate();return part;
        }
        // Two source tracks may play the same pad at the same time.
        public void MergeUnisons(){
            int previous=-1;
            var latest=new Hit[InstrumentType.Count];
            var clean=new List<Hit>(Hits.Count);
            foreach(var h in Hits){
                if(h.Pad<0 || h.Pad>=latest.Length || h.Time<previous || h.Length<0 || h.Time>600000 || h.Length>600000-h.Time)
                    throw new InvalidDataException("音区、时间顺序或按住时长不正确。");
                previous=h.Time;
                var prior=latest[h.Pad];
                if(prior!=null && prior.Time==h.Time){prior.Length=Math.Max(prior.Length,h.Length);Merged++;}
                else {if(prior!=null)prior.Length=Math.Min(prior.Length,h.Time-prior.Time);
                    latest[h.Pad]=h;clean.Add(h);}
            }
            Hits=clean;
        }
        public Song ConvertTo(Instrument target) {
            if(target==InstrumentType)return this;
            return Midi.Map(Hits.Select(h=>new Hit(h.Time,InstrumentType.Notes[h.Pad],h.Length)).ToList(),
                new Song(Title,Credit,Url,target));
        }
        static double Beats(string value){
            var fields=value.Split('/');
            double n,d=1;
            if(fields.Length>2 || !double.TryParse(fields[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)
                || (fields.Length==2 && !double.TryParse(fields[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out d))
                || d<=0 || n/d>4000)throw new InvalidDataException("拍数无效。");
            return n/d;
        }
        static Song Workbench(string text,Song song,int bpm){
            double at=0,unit=60000.0/bpm;
            foreach(string item in Regex.Split(text.ToUpperInvariant(),@"[\s,，|]+")){
                if(item=="")continue;
                var m=Regex.Match(item,@"^([A-Z-]):([\d./]+)(?:@([\d./]+))?$");
                if(!m.Success)throw new InvalidDataException("工作台键谱格式为 F:1 或 F:1@2。请复制按键谱，数字谱的 @ 含义不同。");
                char key=m.Groups[1].Value[0];
                double next=Beats(m.Groups[2].Value);
                double duration=m.Groups[3].Success?Beats(m.Groups[3].Value):0;
                if(key!='-'){
                    int pad=song.InstrumentType.Keys.IndexOf(key);
                    if(pad<0)throw new InvalidDataException("当前乐器没有 "+key+" 键，请检查乐器。");
                    if(song.Hits.Count>=20000||at>600000)throw new InvalidDataException("曲谱过长。");
                    song.Hits.Add(new Hit((int)Math.Round(at),pad,song.InstrumentType.IsTian?(int)Math.Round(duration*unit):0));
                }
                at+=next*unit;
            }
            song.MergeUnisons();song.Validate();return song;
        }
        public static Song ReadKeys(string text,string title,int bpm,Instrument instrument=null,bool groups=false) {
            if(text.Length>4194304) throw new InvalidDataException("键谱过长。");
            var type=instrument??Instrument.Pan;
            text=text.Trim().TrimStart('\uFEFF');
            if(text.StartsWith("PAN1") || text.StartsWith("PAN2 ")) return Import(text);
            if(Regex.IsMatch(text,@"^\d+[ \t]+[a-zA-Z]"))
                return Import(type.Header+"\n"+Clean(title)+"\n文本键谱\n\n"+text);
            var song=new Song(title,"文本键谱","",type);
            text=text.Replace('：',':').Replace('＠','@');
            var tempo=Regex.Match(text,@"(?im)^[ \t]*#?\s*(?:BPM|速度)[ :=\t]+(\d+(?:\.\d+)?)(?=\s|$)");
            if(tempo.Success){
                double rate;
                if(!double.TryParse(tempo.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out rate)||rate<30||rate>400)
                    throw new InvalidDataException("BPM 范围为 30 到 400。");
                bpm=(int)Math.Round(rate);
                text=text.Remove(tempo.Index,tempo.Length).Trim();
            }
            if(bpm<30 || bpm>400) throw new InvalidDataException("BPM 范围为 30 到 400。");
            if(Regex.IsMatch(text,@"(?i)[a-z-]:[0-9.]")){
                var first=Regex.Match(text,@"(?im)^[ \t]*[a-z-]:[0-9.]");
                if(first.Success && first.Index>0){
                    string header=text.Substring(0,first.Index);
                    if(header.Split('\n').Length>4 || Regex.IsMatch(header,@"(?i)[a-z-]:[0-9.]"))
                        throw new InvalidDataException("工作台键谱头无效。");
                    if((type.IsTian && Regex.IsMatch(header,@"(?i)handpan-nine|九音手碟")) ||
                      (!type.IsTian && Regex.IsMatch(header,@"(?i)tiandian|天钿")))throw new InvalidDataException("请切换到谱头标记的乐器。");
                    text=text.Substring(first.Index);
                }
                return Workbench(text,song,bpm);
            }
            if(groups){
                if(!Regex.IsMatch(text,@"\A[A-Za-z0\s,，|\-]*\z"))
                    throw new InvalidDataException("易读按键请只用字母和空格，如 FHK R -。数字谱或方括号谱请取消勾选。");
                text=Regex.Replace(text,"[A-Za-z]{2,}",m=>"["+m.Value+"]");
            }
            if(!Regex.IsMatch(text,"[a-zA-Z]")){
                text=Regex.Replace(text,@"[低高]?[1-7]",m=>{
                    int pad=Array.IndexOf(type.Degrees,m.Value);
                    if(pad<0)throw new InvalidDataException(type.Name+" 没有「"+m.Value+"」，请核对高低音标记。");
                    return type.Keys[pad].ToString();
                });
            }
            int beat=0; bool chord=false; var pads=new HashSet<int>();
            foreach(char c in text.ToUpperInvariant()) {
                if(char.IsWhiteSpace(c)||"|,，".Contains(c)) continue;
                if(c=='[' && !chord) {chord=true;pads.Clear();continue;}
                if(c==']' && chord && pads.Count>0) {chord=false;beat++;continue;}
                if((c=='-'||c=='0') && !chord) {beat++;continue;}
                int k=type.Keys.IndexOf(c);
                if(k<0) throw new InvalidDataException("无法识别「"+c+"」。当前可用 "+type.Keys+"，和弦用 [BJ]，休止用 -。");
                if(!chord || pads.Add(k)) song.Hits.Add(new Hit((int)Math.Round(beat*60000.0/bpm),k));
                if(song.Hits.Count>20000||beat>4000) throw new InvalidDataException("曲谱过长。");
                if(!chord) beat++;
            }
            if(chord) throw new InvalidDataException("和弦缺少右方括号。");
            song.Validate();return song;
        }
    }

    // A directory per item keeps the generated MIDI, analysis and score together.
    internal sealed class Shelf
    {
        public readonly string Root;
        public readonly List<Entry> Items=new List<Entry>();
        public int Failed;
        public Shelf(string path) {
            Root=Path.GetFullPath(path);
            Directory.CreateDirectory(Root);
            foreach(var d in new DirectoryInfo(Root).GetDirectories().OrderByDescending(x=>x.LastWriteTimeUtc)) {
                if(!Regex.IsMatch(d.Name,@"^p[0-9a-f]{32}$") || (d.Attributes&FileAttributes.ReparsePoint)!=0) continue;
                try {
                    var file=new FileInfo(Path.Combine(d.FullName,"score.pn"));
                    if(file.Length>4194304) throw new InvalidDataException();
                    using(var r=file.OpenText()) {
                        var values=r.ReadLine().Split(' ').Select(int.Parse).ToArray();
                        var s=Song.Import(r.ReadToEnd());
                        s.Shift=values[0];s.Merged=values[1];s.Rounded=values[2];s.OriginalMisses=values[3];
                        if(s.Merged<0||s.Merged>20000||s.Rounded<0||s.Rounded>s.Count||s.OriginalMisses<0||s.OriginalMisses>s.Count)
                            throw new InvalidDataException();
                        Items.Add(new Entry(s){Folder=d.FullName});
                    }
                } catch(Exception) {Failed++;}
            }
        }
        public static string SafeName(string title) {
            string s=new string(title.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).Take(56).ToArray()).Trim(' ','.');
            if(s=="" || Regex.IsMatch(s,@"(?i)^(CON|NUL|PRN|AUX|COM\d|LPT\d)(\.|$)")) s="PanNote "+s;
            return s.TrimEnd();
        }
        public static string MidiPath(Entry e) {return Path.Combine(e.Folder,SafeName(e.Title)+".mid");}
        public Entry Add(Song song) {
            song.Validate();
            if(string.IsNullOrWhiteSpace(song.Title)) song.Title="未命名曲谱";
            string score=song.Export();
            var old=Items.FirstOrDefault(x=>x.Title==song.Title && x.Cached.Export()==score);
            if(old!=null) return old;
            string id=Guid.NewGuid().ToString("N");
            string temp=Path.Combine(Root,"writing-"+id),path=Path.Combine(Root,"p"+id);
            Directory.CreateDirectory(temp);
            var entry=new Entry(song){Folder=temp};
            File.WriteAllBytes(MidiPath(entry),Midi.Write(song));
            File.WriteAllText(Path.Combine(temp,"score.pn"),String.Join(" ",song.Shift,song.Merged,song.Rounded,song.OriginalMisses)+"\n"+score);
            Directory.Move(temp,path);
            entry.Folder=path; Items.Insert(0,entry);
            return entry;
        }
        public Shelf Removed() {
            var dir=Directory.CreateDirectory(Path.Combine(Root,"Removed"));
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("回收站路径异常。");
            return new Shelf(dir.FullName);
        }
        public void Restore(Entry e) {
            string archive=Path.Combine(Root,"Removed");
            if(e==null || e.Folder==null || Path.GetDirectoryName(e.Folder)!=archive ||
                !Regex.IsMatch(Path.GetFileName(e.Folder),@"^p[0-9a-f]{32}$") ||
                ((File.GetAttributes(archive)|File.GetAttributes(e.Folder))&FileAttributes.ReparsePoint)!=0)
                throw new IOException("只能恢复回收站中的曲谱。");
            if(Items.Any(x=>x.Title==e.Title && x.Cached.Export()==e.Cached.Export()))
                throw new IOException("曲库内已有同名同谱的作品，已保留回收站副本。");
            var path=Path.Combine(Root,Path.GetFileName(e.Folder));
            Directory.Move(e.Folder,path);
            e.Folder=path;
            Items.Insert(0,e);
        }
        public void Remove(Entry e) {
            if(!Items.Contains(e) || Path.GetDirectoryName(e.Folder)!=Root || !Regex.IsMatch(Path.GetFileName(e.Folder),@"^p[0-9a-f]{32}$"))
                throw new InvalidOperationException("只能移除个人曲库副本。");
            string archive=Path.Combine(Root,"Removed");
            if((Directory.CreateDirectory(archive).Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("回收站路径异常。");
            Directory.Move(e.Folder,Path.Combine(archive,Path.GetFileName(e.Folder)));
            Items.Remove(e);
        }
    }
}
