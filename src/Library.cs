using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PanNote
{
    internal sealed class Entry
    {
        public string Title, Credit, Url;
        public Song Cached;
        public string Folder;
        public bool MapForge {get{return MapLibrary.Valid(Url);}}
        public bool Matches(string q) {
            return (Title+" "+Credit).IndexOf(q.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
        }
        public Entry(Song song) { Cached=song; Title=song.Title; Credit=song.Credit; Url=song.Url; }
        public Entry(string title,string credit,string url) { Title=title; Credit=credit; Url=url; }
        public override string ToString() { return Title; }
    }

    internal static class Library
    {
        const string Host="https://rocomusic.cn";
        public static bool SafeUrl(string url) {
            return MapLibrary.Valid(url) || Regex.IsMatch(url??"",@"\Ahttps://rocomusic\.cn/scores/[0-9a-fA-F-]{36}\z");
        }
        internal static byte[] Fetch(string url,bool allowStorage=false)
        {
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.UserAgent="PanNote/3.0.1 (Windows; personal score lookup)";
            req.Timeout=15000; req.ReadWriteTimeout=10000;
            req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            req.AllowAutoRedirect=false;
            using(var res=(HttpWebResponse)req.GetResponse())
            using(var input=res.GetResponseStream())
            using(var output=new MemoryStream()) {
                if(allowStorage && (int)res.StatusCode>=300 && (int)res.StatusCode<400) {
                    Uri dest;
                    if(Uri.TryCreate(res.Headers["Location"],UriKind.Absolute,out dest) && dest.Scheme=="https"
                        && dest.IsDefaultPort && dest.UserInfo.Length==0 &&
                        dest.Host=="c9b792ad002485adae47482f4dba6a72.r2.cloudflarestorage.com")
                        return Fetch(dest.AbsoluteUri);
                }
                if(res.StatusCode!=HttpStatusCode.OK) throw new IOException("曲库暂不支持直接下载，请访问原页。");
                byte[] buf=new byte[16384]; int n;
                while((n=input.Read(buf,0,buf.Length))>0) {
                    if(output.Length+n>4194304) throw new IOException("曲库响应超过 4 MB。");
                    output.Write(buf,0,n);
                }
                return output.ToArray();
            }
        }
        public static List<Entry> Search(string q,Instrument instrument)
        {
            if(instrument!=Instrument.Pan)throw new InvalidOperationException("洛克乐谱仅用于九音手碟。");
            string html=Encoding.UTF8.GetString(Fetch(Host+"/library?q="+Uri.EscapeDataString(q)));
            return Results(html);
        }
        public static List<Entry> Results(string html)
        {
            var list=new List<Entry>();
            var cards=Regex.Split(html,"<a [^>]*class=\"score-art [^\"]*\"");
            foreach(string card in cards) {
                var title=Regex.Match(card,@"class=""score-title""[^>]*href=""(/scores/[0-9a-f-]{36})[^""]*"">([^<]+)</a>");
                if(!title.Success || !card.Contains(">MIDI</span>")) continue;
                var who=Regex.Match(card,@"class=""badge-user-name"">([^<]*)<");
                var name=WebUtility.HtmlDecode(title.Groups[2].Value);
                string author=who.Success ? WebUtility.HtmlDecode(who.Groups[1].Value) : "见作品页";
                list.Add(new Entry(name,"洛克乐谱 · "+author,Host+title.Groups[1].Value));
                if(list.Count>=24) break;
            }
            return list;
        }
        public static Song Download(Entry e,Instrument profile=null)
        {
            if(profile!=Instrument.Pan || e.MapForge || !SafeUrl(e.Url)) throw new InvalidDataException("来源链接无效。");
            var html=Encoding.UTF8.GetString(Fetch(e.Url)).Replace(@"\u0026","&").Replace("&amp;","&");
            var link=Regex.Match(html,"/api"+e.Url.Substring(Host.Length)+@"/file\?download=1(?:&version=[0-9a-f-]{36})?");
            if(!link.Success) throw new IOException("作品页没有公开的 MIDI 下载链接，请查看原页。");
            return Midi.Parse(Fetch(Host+link.Value,true),e.Title,e.Credit,e.Url,profile);
        }
        public static Song Open(string path,Instrument profile=null)
        {
            string title=Path.GetFileNameWithoutExtension(path);
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(new FileInfo(path).Length>104857600) throw new IOException("文件需小于 100 MB。");
            if(ext==".wav" || ext==".mp3" || ext==".m4a" || ext==".flac")
                return Melody.Extract(Audio.Decode(path),title,profile);
            if(new FileInfo(path).Length>4194304) throw new IOException("谱面需小于 4 MB。");
            if(ext==".pan") return Song.Import(File.ReadAllText(path));
            if(ext==".txt") return Song.ReadKeys(File.ReadAllText(path),title,120,profile);
            return Midi.Parse(File.ReadAllBytes(path),title,"本地 MIDI","",profile);
        }
    }
}
