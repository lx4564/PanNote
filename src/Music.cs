using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;

namespace PanNote
{
    internal sealed class Hit
    {
        public int Time, Pad, Length;
        public Hit(int ms, int pad, int length=0) { Time = ms; Pad = pad; Length=length; }
    }

    internal sealed partial class Song
    {
        public const string DefaultKeys = "BFGHJKTYU";
        public static readonly int[] Pitches = {45,52,53,55,57,59,60,62,64};
        public static readonly string[] Labels = {"A2","E3","F3","G3","A3","B3","C4","D4","E4"};
        public readonly Instrument InstrumentType;
        public string Title, Credit, Url;
        public List<Hit> Hits = new List<Hit>();
        public int Shift, Rounded, Merged;
        int tail;
        public int Duration { get { return Math.Max(tail,Hits[Hits.Count-1].Time + 650); } }
        public Song(string title, string credit, string url = "", Instrument instrument=null)
        {
            InstrumentType=instrument??Instrument.Pan;
            Title = Clean(title); Credit = Clean(credit); Url = Clean(url);
        }
        static string Clean(string s) { return s.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim(); }
        public void Validate()
        {
            if (Hits.Count == 0 || Hits.Count > 20000) throw new InvalidDataException("需要 1 至 20000 个非打击乐音符。");
            int prev = 0;tail=0;
            foreach (Hit h in Hits) {
                if (h.Time < prev || h.Time > 600000 || h.Pad < 0 || h.Pad >= InstrumentType.Count || h.Length<0 || h.Length>600000-h.Time)
                    throw new InvalidDataException("谱面超出十分钟，或时间、键位有误。");
                if(h.Length>0)tail=Math.Max(tail,h.Time+h.Length);
                prev = h.Time;
            }
        }
        public string Export()
        {
            var b = new StringBuilder();
            b.AppendLine(InstrumentType.Header).AppendLine(Title).AppendLine(Credit).AppendLine(Url);
            if(InstrumentType.IsTian) {
                foreach(var h in Hits)b.AppendLine(h.Time+" "+InstrumentType.Keys[h.Pad]+" "+h.Length);
                return b.ToString();
            }
            foreach (var group in Hits.GroupBy(x=>x.Time))
                b.AppendLine(group.Key + " " + new string(group.Select(x=>DefaultKeys[x.Pad]).ToArray()));
            return b.ToString();
        }
        public static Song Import(string text)
        {
            using (var r = new StringReader(text)) {
                var header=r.ReadLine();
                var profile=header==Instrument.Tian.Header?Instrument.Tian:Instrument.Pan;
                if (header!=profile.Header) throw new InvalidDataException("无法识别 PAN 键谱。");
                string title = r.ReadLine(), credit = r.ReadLine(), url = r.ReadLine();
                if (url == null) throw new InvalidDataException("键谱头不完整。");
                var s = new Song(title,credit,Library.SafeUrl(url) ? url : "",profile);
                string line;
                while ((line = r.ReadLine()) != null) {
                    if (String.IsNullOrWhiteSpace(line)) continue;
                    string[] pair = line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                    int t,length=0;
                    if ((pair.Length!=2 && !(profile.IsTian && pair.Length==3 && int.TryParse(pair[2],out length))) || !int.TryParse(pair[0], NumberStyles.None,CultureInfo.InvariantCulture,out t)
                        || pair[1].Length>profile.Count || s.Hits.Count>=20000) throw new InvalidDataException("键谱格式应为毫秒数、空格、键名。");
                    foreach(char key in pair[1].ToUpperInvariant().Distinct()) s.Hits.Add(new Hit(t,profile.Keys.IndexOf(key),length));
                }
                s.MergeUnisons();s.Validate(); return s;
            }
        }

        // Built-in arrangements use relative scale degrees. A dash holds the beat.
        public static Song Demo(string title, int bpm, string notes)
        {
            var song = new Song(title,"内置练习 · PanNote 编配");
            int beat=0;
            foreach(char c in notes) {
                if (c==' ') continue;
                if (c!='-') song.Hits.Add(new Hit((int)Math.Round(beat*60000.0/bpm),c-'0'));
                beat++;
            }
            song.Validate(); return song;
        }
        public static Song[] Demos() {
            return new[]{
                Demo("初见 · 九键试音",112,"012345678- 76543210-"),
                Demo("欢乐颂",116,"4456 6543 2234 433- 4456 6543 2234 322- 3342 34542 34543 231- 4456 6543 2234 322-"),
                Demo("小星星",108,"2266 776- 5544 332- 6655 443- 6655 443- 2266 776- 5544 332-"),
                Demo("两只老虎",132,"2342 2342 456- 456- 676542 676542 212- 212-"),
                Demo("晚风 · 原创",154,"0468 764- 1357 653- 0246 8642 1354 310- 0468 768- 1357 653- 0246 8764 3213 40--")
            };
        }
    }

    // Standard MIDI Files, format 0/1. All tracks share one tempo map.
    internal sealed class Midi
    {
        static void Delta(BinaryWriter writer,int value) {
            for(int shift=21;shift>0;shift-=7)
                if(value>=(1<<shift)) writer.Write((byte)(128|((value>>shift)&127)));
            writer.Write((byte)(value&127));
        }
        public static byte[] Write(Song song) {
            song.Validate();
            // At 120 bpm, 500 ticks per quarter note gives one millisecond per tick.
            using(var file=new MemoryStream())
            using(var writer=new BinaryWriter(file)) {
                writer.Write(new byte[]{77,84,104,100,0,0,0,6,0,0,0,1,1,244,77,84,114,107,0,0,0,0});
                writer.Write(new byte[]{0,255,81,3,7,161,32});
                byte[] credit=Encoding.UTF8.GetBytes(song.Title+" / "+song.Credit+" "+song.Url);
                writer.Write(new byte[]{0,255,1}); Delta(writer,credit.Length); writer.Write(credit);
                var events=new List<Hit>();
                var next=Enumerable.Repeat(int.MaxValue,song.InstrumentType.Count).ToArray();
                for(int i=song.Hits.Count-1;i>=0;i--) {
                    var h=song.Hits[i];
                    if(next[h.Pad]==h.Time) continue;
                    events.Add(new Hit(h.Time,song.InstrumentType.Notes[h.Pad]));
                    events.Add(new Hit(Math.Min(h.Time+(h.Length>0?h.Length:100),next[h.Pad]),-song.InstrumentType.Notes[h.Pad]));
                    next[h.Pad]=h.Time;
                }
                int at=0;
                events.Reverse(); // Restore input order within a chord. Release before retriggering the same key.
                foreach(var h in events.OrderBy(x=>x.Time).ThenBy(x=>x.Pad>0)) {
                    Delta(writer,h.Time-at); at=h.Time;
                    writer.Write((byte)(h.Pad>0?144:128)); writer.Write((byte)Math.Abs(h.Pad)); writer.Write((byte)(h.Pad>0?90:0));
                }
                writer.Write(new byte[]{0,255,47,0});
                int len=(int)file.Length-22; file.Position=18;
                for(int b=24;b>=0;b-=8) writer.Write((byte)(len>>b));
                return file.ToArray();
            }
        }
        struct Ev { public long Tick; public int Note,Tempo,Track,Channel; public bool Off; }
        readonly byte[] data;
        int pos, end;
        readonly List<Ev> events = new List<Ev>();
        Midi(byte[] input) { data=input; end=input.Length; }
        int Read() {
            if(pos>=end) throw new InvalidDataException("MIDI 数据不完整。");
            return data[pos++];
        }
        int U16() { return Read()*256+Read(); }
        int Length() {
            long n=(long)U16()*65536+U16();
            if(n>end-pos) throw new InvalidDataException("MIDI 块长度有误。");
            return (int)n;
        }
        int Var() {
            int v=0;
            for(int i=0;i<4;i++){
                int b=Read(); v=v*128+(b&127);
                if(b<128) return v;
            }
            throw new InvalidDataException("MIDI 变长数值错误。");
        }
        void Tag(string tag) { foreach(char c in tag) if(Read()!=c) throw new InvalidDataException("需要标准 MIDI 文件（MThd / MTrk）。"); }
        void Skip(int n) {
            if(n<0 || n>end-pos) throw new InvalidDataException("MIDI 事件长度有误。");
            pos+=n;
        }
        void Track(int track)
        {
            long tick=0; int status=0;
            while(pos<end) {
                tick+=Var();
                int b=Read();
                if(b==255) {
                    int type=Read(), len=Var();
                    if(type==81 && len==3) {
                        int us=Read()*65536+U16();
                        if(us==0) throw new InvalidDataException("MIDI 速度不能为零。");
                        events.Add(new Ev{Tick=tick, Tempo=us});
                    } else Skip(len);
                    if(type==47) { pos=end; break; }
                } else if(b==240 || b==247) { Skip(Var()); status=0; }
                else {
                    if(b>=128) status=b; else pos--;
                    if(status<128 || status>=240) throw new InvalidDataException("不支持的 MIDI 事件。");
                    int cmd=status>>4, note=Read(), velocity=(cmd==12 || cmd==13) ? 0 : Read();
                    if(note>127 || velocity>127) throw new InvalidDataException("音符数据错误。");
                    if((cmd==8||cmd==9) && (status&15)!=9)
                        events.Add(new Ev{Tick=tick,Note=note,Off=cmd==8||velocity==0,Track=track,Channel=status&15});
                }
                if(events.Count>50000) throw new InvalidDataException("事件过多，请先裁剪曲谱。");
            }
        }
        static int Nearest(int pitch,int[] pitches) {
            int best=0;
            for(int k=1;k<pitches.Length;k++) if(Math.Abs(pitches[k]-pitch)<Math.Abs(pitches[best]-pitch)) best=k;
            return best;
        }
        static int Transpose(List<Hit> notes,int[] pitches) {
            int[] counts=new int[128];
            foreach(var n in notes) counts[n.Pad]++;
            long min=long.MaxValue; int shift=0;
            for(int s=-96;s<=96;s++) {
                long cost=Math.Abs(s);
                for(int p=0;p<128;p++) if(counts[p]!=0) {
                    int d=pitches[Nearest(p+s,pitches)]-p-s;
                    if(d!=0) cost+=(long)counts[p]*(d*d+2)*200;
                }
                if(cost<min) { min=cost; shift=s; }
            }
            return shift;
        }
        public static Song Parse(byte[] bytes,string title,string credit,string url="",Instrument instrument=null)
        {
            var m=new Midi(bytes);
            m.Tag("MThd"); int size=m.Length();
            int fmt=m.U16(), tracks=m.U16(), ppq=m.U16();
            if(size<6 || fmt>1 || tracks<1 || tracks>512 || ppq==0 || ppq>=32768)
                throw new InvalidDataException("支持 MIDI 0、1 型，需使用每拍脉冲计时。");
            m.Skip(size-6);
            for(int i=0;i<tracks;i++) {
                m.Tag("MTrk"); int len=m.Length();
                m.end=m.pos+len; m.Track(i); m.end=bytes.Length;
            }
            var notes=new List<Hit>();
            var active=new Dictionary<int,Hit>();
            long prev=0; double time=0; int tempo=500000;
            foreach(var e in m.events.OrderBy(x=>x.Tick)) {
                if(notes.Count!=0) time+=(e.Tick-prev)*(double)tempo/(1000.0*ppq);
                prev=e.Tick;
                if(e.Tempo!=0) { tempo=e.Tempo; continue; }
                int key=(e.Track*16+e.Channel)*128+e.Note;
                Hit prior;
                if(active.TryGetValue(key,out prior)) {
                    if(instrument==Instrument.Tian)prior.Length=Math.Max(0,(int)Math.Round(Math.Min(600000,time))-prior.Time);
                    active.Remove(key);
                }
                if(e.Off)continue;
                if(time>600000) throw new InvalidDataException("请使用不超过十分钟的曲谱。");
                var hit=new Hit((int)Math.Round(time),e.Note);
                active[key]=hit;notes.Add(hit);
            }
            return Map(notes,new Song(title,credit,url,instrument));
        }
        public static Song Map(List<Hit> notes,Song song)
        {
            if(notes.Count>20000) throw new InvalidDataException("超过 20000 个音符，请裁剪后导入。");
            var pitches=song.InstrumentType.Notes;
            song.Shift=Transpose(notes,pitches);
            song.OriginalMisses=notes.Count(n=>Array.IndexOf(pitches,n.Pad)<0);
            var last=new Hit[pitches.Length];
            foreach(var e in notes) {
                int ms=e.Time, pitch=e.Pad+song.Shift, pad=Nearest(pitch,pitches);
                if(pitches[pad]!=pitch) song.Rounded++;
                if(last[pad]!=null && ms-last[pad].Time<35) {
                    if(e.Length>0 && song.InstrumentType.IsTian)last[pad].Length=Math.Max(last[pad].Length,e.Time+e.Length-last[pad].Time);
                    song.Merged++;continue;
                }
                last[pad]=new Hit(ms,pad,song.InstrumentType.IsTian?e.Length:0);
                song.Hits.Add(last[pad]);
            }
            song.MergeUnisons();song.Validate(); return song;
        }
    }
}
