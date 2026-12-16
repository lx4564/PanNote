using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;

namespace PanNote
{
    internal sealed partial class MainWindow {
        readonly string[] queries={"","",""};
        bool searched;
        void Switch(int index,Entry wanted=null) {
            queries[tab]=search.Text;
            tab=index;updating=true;
            search.Text=queries[tab];updating=false;
            for(int i=0;i<tabs.Length;i++){
                tabs[i].Surface=i==index?Style.Hex(0x403B68):Style.Card;
                tabs[i].ForeColor=i==index?Style.Ink:Style.Slate;
                tabs[i].Invalidate();
            }
            acquire.Text=tab==0?"删除曲谱":tab==1?"检测并入库":"加入曲库";
            acquire.ForeColor=tab==0?Style.Peach:Style.Mint;
            tips.SetToolTip(search,tab==1?"输入曲名或作者，按 Enter 联网搜索。":"输入曲名或作者即可筛选。");
            Filter(wanted);
        }
        void Filter(Entry wanted) {
            var entries=tab==0?shelf.Items:tab==1?results:demos;
            var list=entries.Where(x=>tab==1||x.Matches(search.Text)).ToList();
            if(byRating)list=list.OrderByDescending(x=>x.Cached==null?-1:x.Cached.Rating).ToList();
            updating=true;catalog.BeginUpdate();
            catalog.Items.Clear();catalog.Items.AddRange(list.Cast<object>().ToArray());
            if(list.Count>0)catalog.SelectedIndex=Math.Max(0,list.IndexOf(wanted));
            catalog.EndUpdate();updating=false;
            empty.Visible=list.Count==0;
            empty.Text=tab==1?searched?"没有找到 MIDI\n\n可以导入本地文件或粘贴键谱":"输入曲名或作者，点击搜索\n\n双击结果获取全谱并检测九音匹配":
                search.Text.Length>0?"没有匹配的曲谱":"曲库还是空的\n\n导入音乐或添加一首示例开始";
            collection.Text=(tab==1?"洛克乐谱":tab==0?"个人收藏":"练习曲")+"   ·   "+list.Count+" 首";
            SelectEntry();
        }
        void SelectEntry() {
            var e=Selected;
            var song=e==null?null:e.Cached;
            board.Song=song;track.SetSong(song);cursor=endAt=0;UpdateTime();
            title.Text=e!=null?e.Title:"等待选曲";
            subtitle.Text=e==null?"导入文件或从曲库选择一首歌":e.Credit;
            tips.SetToolTip(title,title.Text);
            stats.Text=song==null?"":song.Hits.Count+" 音   ·   "+song.Compatibility+"   ·   匹配 "+song.Fit+"%";
            rank.Text=song==null?"尚未检测":song.Recommendation+"   "+song.Rating;
            rank.ForeColor=song==null?Style.Slate:Style.Rank(song.Rating);
            tips.SetToolTip(rank,song==null?"获取全谱后检测":song.Details());
            source.Text=e!=null&&e.Folder!=null?"查看 MIDI":"作品原页";
            Report(song==null?tab==1?"输入曲名搜索，双击结果后下载完整 MIDI 并计算推荐分。":"可导入音乐、粘贴键谱，或从示例加入个人曲库。":
                "拖动音符时间线选择起点，点击推荐分查看匹配详情。"+(song.Credit.Contains("音频")?"  音频仅估算主旋律，建议先试听。":""));
            State();
        }
        async void Search() {
            if(busy||cancel!=null)return;
            if(tab!=1){Filter(Selected);return;}
            string q=search.Text.Trim();
            if(q.Length==0){Report("请先输入曲名或作者。",true);return;}
            busy=true;State();Report("正在搜索洛克乐谱…");
            try{
                results=await Task.Run(()=>Library.Search(q));searched=true;
                if(closing)return;
                foreach(var e in results){
                    var item=shelf.Items.FirstOrDefault(x=>x.Url==e.Url);
                    if(item!=null)e.Cached=item.Cached;
                }
                Filter(null);
                Report(results.Count==0?"没有找到 MIDI。可导入歌曲、本地曲谱或粘贴文本谱。":"双击版本下载整首曲谱，自动检测并加入我的曲库。");
            }catch(Exception ex){Report("搜索失败 · "+ex.Message,true);}
            finally{busy=false;State();}
        }
        async void Acquire() {
            var e=Selected;
            if(e==null||busy||cancel!=null)return;
            busy=true;State();
            try {
                if(tab==0){
                    if(MessageBox.Show(this,"从个人曲库中删除《"+e.Title+"》？\n\n只移走本程序保存的副本，原始文件不受影响。",
                        "删除曲谱",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    shelf.Remove(e); Filter(null);Report("已从个人曲库删除。可在顶部「回收站」恢复。");return;
                }
                if(e.Cached==null){
                    Report("正在获取完整 MIDI，逐音检测九音匹配…");
                    e.Cached=await Task.Run(()=>Library.Download(e));
                }
                if(closing)return;
                var saved=shelf.Add(e.Cached);
                Filter(e);
                Report("已保存到我的曲库  ·  "+saved.Title+"  ·  "+saved.Cached.Compatibility+"  ·  推荐 "+saved.Cached.Rating+" 分");
            }catch(Exception ex){Report(ex.Message+"  也可以直接导入文件。",true);}
            finally{busy=false;State();}
        }
        void Details() {if(board.Song!=null)MessageBox.Show(this,board.Song.Details(),"九音匹配分析",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        void OpenSource() {
            var e=Selected;if(e==null)return;
            try {
                if(e.Folder!=null) Process.Start(new ProcessStartInfo(e.Folder){UseShellExecute=true});
                else if(Library.SafeUrl(e.Url))Process.Start(new ProcessStartInfo(e.Url){UseShellExecute=true});
            }catch(Exception ex){Report(ex.Message,true);}
        }
        void Recycling(){
            try {
                var removed=shelf.Removed();
                using(var d=Dialog("回收站 · 恢复个人曲谱",510,356)) {
                    string heading=removed.Items.Count==0?"回收站是空的":"已移除 "+removed.Items.Count+" 首，选择一首恢复到我的曲库";
                    if(removed.Failed>0)heading+="  ·  无法读取 "+removed.Failed+" 首";
                    TextAt(d,heading,22,12,470,36,10,true,Style.Ink);
                    if(removed.Items.Count==0) {
                        TextAt(d,"这里会保留从个人曲库移除的曲谱和 MIDI。",22,68,468,60,10,false,Style.Slate);
                        DialogButton(d,"关闭",335,294,150,40,d.Close);
                    }else{
                        var list=Put(d,new ListBox{BackColor=Style.Fill,ForeColor=Style.Ink,BorderStyle=BorderStyle.None,
                            IntegralHeight=false,HorizontalScrollbar=true,Font=Style.Face(11)},22,60,466,214);
                        list.Items.AddRange(removed.Items.Cast<object>().ToArray());
                        var info=TextAt(d,"",22,292,298,42,9,false,Style.Slate);
                        list.SelectedIndexChanged+=(s,e)=>{
                            var item=list.SelectedItem as Entry;
                            info.Text=item==null?"":Style.Time(item.Cached.Duration)+"   ·   "+item.Credit;
                        };
                        list.SelectedIndex=0;
                        DialogButton(d,"恢复到曲库",335,294,150,40,()=>{
                            var entry=list.SelectedItem as Entry;
                            if(entry==null)return;
                            try{shelf.Restore(entry);}
                            catch(Exception ex){MessageBox.Show(d,ex.Message,"无法恢复");return;}
                            d.Close();ShowAdded(entry);Report("已恢复到我的曲库  ·  "+entry.Title);
                        });
                    }
                    d.ShowDialog(this);
                }
            }catch(Exception ex){Report(ex.Message,true);}
        }
        void PickFile(){
            using(var d=new OpenFileDialog{Multiselect=true,Title="导入后自动生成九音 MIDI 并加入曲库",
                Filter="所有支持的文件|*.mid;*.midi;*.pan;*.txt;*.mp3;*.wav;*.m4a;*.flac|曲谱|*.mid;*.midi;*.pan;*.txt|音频|*.mp3;*.wav;*.m4a;*.flac"})
                if(d.ShowDialog(this)==DialogResult.OK)ImportFiles(d.FileNames);
        }
        void ShowAdded(Entry e){
            if(tab==0){updating=true;search.Clear();updating=false;}
            queries[0]="";Switch(0,e);
        }
        async void ImportFiles(string[] paths) {
            if(paths==null||busy||cancel!=null)return;
            busy=true;State();var errors=new List<string>();Entry last=null;
            try {
                for(int i=0;i<paths.Length;i++) {
                    string path=paths[i];Report("正在本地转换  "+(i+1)+" / "+paths.Length+"    "+Path.GetFileName(path));
                    try {
                        Song song=await Task.Run(()=>Library.Open(path));
                        if(closing)return;
                        last=shelf.Add(song);
                    }catch(Exception ex){errors.Add(Path.GetFileName(path)+"   "+ex.Message);}
                }
                if(last!=null)ShowAdded(last);
                Report("已处理 "+(paths.Length-errors.Count)+" 份，自动保存九音 MIDI。同名同谱自动去重。"+(errors.Count>0?"  失败 "+errors.Count+" 份。":""),errors.Count>0);
                if(errors.Count>0)MessageBox.Show(this,string.Join("\n",errors.Take(10)),"部分文件未能导入");
            }finally{busy=false;State();}
        }
        void Paste(){
            using(var d=Dialog("粘贴九键谱",524,394)) {
                TextAt(d,"曲名",20,16,60,32,10,true,Style.Ink);
                var name=Put(d,new TextBox{Text=search.Text.Trim(),MaxLength=80},80,20,418,30);
                TextAt(d,"每个字母一拍，- 休止，[BJ] 和弦。可在首行写 BPM=120。",20,59,485,35,9.2f,false,Style.Slate);
                var body=Put(d,new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=400000,
                    BackColor=Style.Fill,ForeColor=Style.Ink,BorderStyle=BorderStyle.FixedSingle,Font=Style.Face(11)},22,102,476,205);
                TextAt(d,"支持 PAN1 和「毫秒 键名」文本",20,321,278,45,9,false,Style.Slate);
                DialogButton(d,"检测并入库",325,326,173,42,()=>{
                    try{
                        var song=Song.ReadKeys(body.Text,name.Text,120);
                        var entry=shelf.Add(song);d.Close();ShowAdded(entry);Report("文本曲谱已转为九音 MIDI，并加入我的曲库。");
                    }catch(Exception ex){MessageBox.Show(d,ex.Message,"请检查曲谱");}
                });d.ShowDialog(this);
            }
        }
        void Export() {
            var song=board.Song;if(song==null)return;
            using(var d=new SaveFileDialog{Filter="九音 MIDI|*.mid|PanNote 九键谱|*.pan",FileName=Shelf.SafeName(song.Title),AddExtension=true}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    if(d.FilterIndex==1)File.WriteAllBytes(d.FileName,Midi.Write(song));
                    else File.WriteAllText(d.FileName,song.Export());
                    Report("已导出整首曲谱。");
                }catch(Exception ex){Report(ex.Message,true);}
            }
        }
    }
}
