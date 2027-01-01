using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace PanNote
{
    // Read only the public directory. The browser handles the author's page and file selection.
    internal static class MapLibrary
    {
        const string Host="https://www.mapforge.top";
        public static string Page(int page){
            if(page<1)throw new ArgumentOutOfRangeException("page");
            return Host+"/scores?instrument=tiandian-fifteen-v1&sort=newest&page="+page;
        }
        public static bool Valid(string url){
            if(String.IsNullOrEmpty(url)||url.Length>1024||!url.StartsWith(Host+"/scores/",StringComparison.Ordinal))return false;
            string tail=Uri.UnescapeDataString(url.Substring(Host.Length+8));
            return tail.Length<=240 && tail!="." && tail!=".." && Regex.IsMatch(tail,@"\A[\p{L}\p{M}\p{N}._~-]+\z");
        }
        static string Label(string html,string field){
            var value=Regex.Match(html,"class=\"routehub-pack-card__"+field+"[^\"]*\"[^>]*>([^<]*)<").Groups[1].Value;
            return WebUtility.HtmlDecode(value).Trim();
        }
        internal static List<Entry> Parse(string html) {
            var list=new List<Entry>();
            foreach(Match tag in Regex.Matches(html,"<a\\b[^>]*href=\"(/scores/[^\"?#]+)\"[^>]*class=\"routehub-pack-card [^\"]*\"[^>]*>",RegexOptions.IgnoreCase)){
                int i=tag.Index+tag.Length, end=html.IndexOf("</a>",i,StringComparison.OrdinalIgnoreCase);
                if(end<=i || end-i>64000)continue;
                string card=html.Substring(i,end-i);
                // Ignore untagged and handpan cards even when the site ignores filters.
                if(!Regex.IsMatch(card,@"<span\b[^>]*class=""[^""]*\btiandian-tag\b[^""]*""[^>]*>\s*天钿变声器\s*</span>"))continue;
                string href=Host+WebUtility.HtmlDecode(tag.Groups[1].Value);
                string title=Label(card,"title");
                if(!Valid(href)||title.Length==0)continue;
                string author=Regex.Replace(Label(card,"author"),@"^作者\s*","");
                list.Add(new Entry(title,"地图工坊 · "+author,href));
                if(list.Count>=24)break;
            }
            return list;
        }
        internal sealed class DirectoryPage:List<Entry>{
            public bool HasMore;
        }
        internal static bool NextPage(string html,int count){
            var button=Regex.Match(html,@"<button\b[^>]*\baria-label=""next page""[^>]*>",RegexOptions.IgnoreCase);
            return button.Success?!Regex.IsMatch(button.Value,@"\sdisabled\b",RegexOptions.IgnoreCase):count>=8;
        }
        internal static List<Entry> Search(string query,Func<int,DirectoryPage> read){
            var result=new List<Entry>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            for(int page=1;;page++){
                var items=read(page);
                int before=seen.Count;
                foreach(var e in items)if(e.MapForge && seen.Add(e.Url) && e.Matches(query))result.Add(e);
                if(!items.HasMore)break;
                if(before==seen.Count || page>=50)throw new IOException("目录分页异常，请打开地图工坊搜索。");
            }
            return result;
        }
        internal static DirectoryPage Get(int page){
            var html=Encoding.UTF8.GetString(Library.Fetch(Page(page)));
            var items=Parse(html);
            if(items.Count==0 && !html.Contains("暂无") && !html.Contains("没有找到"))
                throw new IOException("无法读取地图工坊目录，可点下方「打开地图工坊」浏览。");
            var result=new DirectoryPage {HasMore=NextPage(html,items.Count)};
            result.AddRange(items);return result;
        }
    }
}
