using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
                for(int i=1;i<Hits.Count;i++) if(Hits[i].Time-Hits[i-1].Time<36) n++;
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
                " 个\n相邻不足 36 毫秒的音符 "+Tight+" 个（含和弦）\n\n推荐分衡量九音适配程度。按近似、合并和密集音比例扣分，整体移调另扣 3 分。音频转谱分数仅针对提取到的旋律，无法评价识别准确率。";
        }
        public Song From(int ms,int end=0) {
            if(ms<=0 && end==0) return this;
            var part=new Song(Title,Credit,Url);
            foreach(Hit h in Hits) if(h.Time>=ms && (end==0||h.Time<end)) part.Hits.Add(new Hit(h.Time-ms,h.Pad));
            if(part.Hits.Count==0) throw new InvalidDataException("当前位置之后没有音符，请往前拖一点。");
            return part;
        }
        public static Song ReadKeys(string text,string title,int bpm) {
            if(text.Length>4194304) throw new InvalidDataException("键谱过长。");
            text=text.Trim().TrimStart('\uFEFF');
            if(text.StartsWith("PAN1")) return Import(text);
            if(Regex.IsMatch(text,@"^\d+\s+[BFGHJKTYUbfghjktyu]"))
                return Import("PAN1\n"+Clean(title)+"\n文本键谱\n\n"+text);
            var song=new Song(title,"文本键谱");
            var head=Regex.Match(text,@"(?i)^BPM\s*=\s*(\d+)\s+");
            if(head.Success) {bpm=int.Parse(head.Groups[1].Value);text=text.Substring(head.Length);}
            if(bpm<30 || bpm>400) throw new InvalidDataException("BPM 范围为 30 到 400。");
            int beat=0; bool chord=false; var pads=new HashSet<int>();
            foreach(char c in text.ToUpperInvariant()) {
                if(char.IsWhiteSpace(c)||"|,，".Contains(c)) continue;
                if(c=='[' && !chord) {chord=true;pads.Clear();continue;}
                if(c==']' && chord && pads.Count>0) {chord=false;beat++;continue;}
                if((c=='-'||c=='0') && !chord) {beat++;continue;}
                int k=DefaultKeys.IndexOf(c);
                if(k<0) throw new InvalidDataException("无法识别「"+c+"」。请用 B F G H J K T Y U，和弦用 [BJ]，休止用 -。");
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
