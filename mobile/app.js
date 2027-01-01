'use strict'
const $=id=>document.getElementById(id),msg=t=>$('msg').textContent=t
let songs=[]
try{songs=JSON.parse(localStorage.getItem('music')||'[]')}catch{msg('当前浏览器无法保存曲库，请导出备份。')}
const demos={pan:{...parseText('B F G H J K T Y U Y T K J H G F B','pan'),name:'初见 · 九键试音'},
 tian:{...parseText('R T Y U I - F G H J K - C V B N M','tian'),name:'天钿 · 三排定位'}}
let demo=demos.pan
if(!Array.isArray(songs))songs=[]
songs=songs.filter(s=>{try{validate(s.notes,profile(s));return typeof s.name==='string'}catch{return false}})
let song,ctx,playing=false,frame,limit,origin,start,voices=new Set()
const time=t=>Math.floor(t/60000)+':'+String(Math.floor(t/1000)%60).padStart(2,'0')
function sound(k,length=0){
 activateAudio()
 const t=ctx.currentTime,o=ctx.createOscillator(),g=ctx.createGain()
 o.frequency.value=440*2**((pitches[k]-69)/12)
 g.gain.setValueAtTime(.001,t);g.gain.linearRampToValueAtTime(.15,t+.01);if(length)g.gain.setValueAtTime(.12,t+Math.max(.015,length/1000))
 g.gain.exponentialRampToValueAtTime(.001,t+(length?length/1000+.1:.68))
 o.connect(g);g.connect(ctx.destination);o.start();o.stop(t+(length?length/1000+.11:.7))
 voices.add(o);o.onended=()=>voices.delete(o)
 let b=$('pads').children[k];b.className='on';clearTimeout(b.light);b.light=setTimeout(()=>b.className='',Math.max(160,length))
}
function activateAudio(){
 ctx=ctx||new (window.AudioContext||window.webkitAudioContext)()
 if(ctx.state!=='running')ctx.resume()
}
function buildPads(){
 const tian=mode==='tian',root=$('pads')
 root.textContent='';root.className=mode
 for(let i=0;i<keys.length;i++){
  let b=document.createElement('button'),label=modes[mode].digits[i]
  b.textContent=label.slice(-1);b.title=label+' · '+keys[i]
  b.setAttribute("aria-label",b.title)
  if(tian){
   const letter=document.createElement('span');letter.textContent=keys[i];b.append(letter)
   const n='RTYUIFGHJKCVBNM'.indexOf(keys[i])
   b.style.gridArea=(1+Math.floor(n/5))+' / '+(n%5+1)
   b.dataset.range=i>=10?'high':i<3?'low':'middle'
  }
  b.onclick=()=>sound(i,tian?360:0);root.append(b)
 }
 $('body').placeholder=tian?'低5 低6 低7 1 [35] 高1 高5':'低6 3 [46] - 高1 高2 高3'
 $('nine').className=tian?'grow':'mint grow'
 $('fifteen').className=tian?'mint grow':'grow'
 $('find').textContent=tian?'十五音找谱 · 地图工坊 ↗':'九音找谱 · 洛克乐谱 ↗'
 $('query').placeholder=tian?'搜索本机天钿曲库':'搜索九音曲名'
 $('convert').textContent=tian?'转为手碟版':'转为天钿版'
}
function switchMode(type,wanted){
 if(type!==mode&&typeof Phone!=='undefined'&&Phone.changeInstrument&&song)Phone.changeInstrument()
 pause(true);mode=type;keys=modes[type].keys;pitches=modes[type].pitches;demo=demos[type]
 try{localStorage.setItem('instrument',mode)}catch{}
 $('query').value='';buildPads()
 choose(wanted||songs.find(x=>profile(x)===mode)||demo)
 msg('当前乐器 · '+(mode==='tian'?'天钿变声器':'九音手碟')+'，点音区可试音。')
}
$('nine').onclick=()=>switchMode('pan')
$('fifteen').onclick=()=>switchMode('tian')
$('convert').onclick=()=>{
 try{
  let target=mode==='pan'?'tian':'pan'
  add({...fit(song.notes.map(([t,k,d])=>[t,pitches[k],d||0]),target),name:song.name})
  msg('已按现有音符生成另一乐器的副本，原谱保留。')
 }catch(e){msg(e.message)}
}
function seek(t){$('seek').value=t;$('clock').textContent=time(t)}
function pause(reset=false){
 playing=false;cancelAnimationFrame(frame);$('play').textContent='▶ 试听'
 voices.forEach(o=>o.stop());voices.clear()
 for(let b of $('pads').children){clearTimeout(b.light);b.className=''}
 if(reset)seek(0)
}
function choose(s){
 pause(true);song=s;$('title').textContent=s.name;$('score').textContent=rating(s)+' 分'
 $('info').textContent=s.notes.length+' 音　移调 '+(s.shift||0)+'　近似 '+(s.miss||0)+'　合并 '+(s.merged||0)
 $('seek').max=s.notes.reduce((end,[t,k,d])=>Math.max(end,t+(d||0)),s.notes[s.notes.length-1][0]+650);$('end').textContent=time(+$('seek').max)
 render()
}
function persist(arr){
 try{localStorage.setItem('music',JSON.stringify(arr));songs=arr;return true}
 catch{songs=arr;setTimeout(()=>msg('仅保存在当前页面，关闭前请导出备份。'),0);return true}
}
function add(s,name){
 s.name=(s.name||name||'未命名').trim().slice(0,80)
 let old=songs.find(x=>profile(x)===profile(s)&&x.name===s.name&&JSON.stringify(x.notes)===JSON.stringify(s.notes))
 if(old||persist([s,...songs])){$('query').value='';if(profile(s)!==mode)switchMode(profile(s),old||s);else choose(old||s);msg(old?'曲库已有同名同谱。':'已保存到本机，可导出 MIDI。')}
}
let removed
function render(){
 $('list').textContent=''
 for(let s of [...songs,demo]){
  if(profile(s)!==mode||!s.name.toLowerCase().includes($('query').value.trim().toLowerCase()))continue
  let row=document.createElement('div'),b=document.createElement('button')
  row.className='row';b.textContent=s.name+' · '+rating(s)+' 分';if(s===song)b.className='current'
  b.onclick=()=>choose(s);row.append(b)
  if(s!==demo){
   let d=document.createElement('button');d.textContent='删除'
   d.onclick=()=>{if(persist(songs.filter(x=>x!==s))){removed=s;$('undo').hidden=false;if(s===song)choose(demo);render()}}
   row.append(d)
  }
  $('list').append(row)
 }
}
$('undo').onclick=()=>{if(removed){add(removed);$('undo').hidden=true;removed=null}}
$('query').oninput=render
$('paste').onclick=()=>$('editor').hidden=!$('editor').hidden
function numbered(raw,type=mode){
 if(/PAN[12]|[A-Z]/i.test(raw.replace(/^\s*#?\s*(?:BPM|速度)[ :=：\t]+[\d.]+\s*$/gmi,'')))return raw
 return raw.replace(/^(?!\s*#?\s*(?:BPM|速度)[ :=：\t]).*$/gmi,line=>line.replace(/[低高]?[1-7]/g,n=>{
  let idx=modes[type].digits.indexOf(n)
  check(idx>=0,'该乐器没有 '+n+'，请检查高低音标记')
  return modes[type].keys[idx]
 }))
}
$('save').onclick=()=>{try{let grouped=$('groups').checked;add(parseText(grouped?$('body').value:numbered($('body').value),mode,grouped),$('name').value);$('groups').checked=false;$('editor').hidden=true}catch(e){msg(e.message)}}
$('find').onclick=()=>{
 const tian=mode==='tian',q=tian?'':$('query').value.trim()
 if(window.Phone)Phone.openScores(tian,q)
 else window.open(tian?'https://www.mapforge.top/scores?instrument=tiandian-fifteen-v1&sort=newest':'https://rocomusic.cn/library?q='+encodeURIComponent(q),'_blank','noopener')
}
$('file').onchange=async e=>{
 let f=e.target.files[0];if(!f)return
 const type=mode;e.target.value='';pause();msg('正在本机分析…')
 try{
  check(f.size<=20971520,'文件不能超过 20 MB')
  let name=f.name.replace(/\.[^.]+$/,''),s
  if(/\.(pan|txt)$/i.test(f.name))s=parseText(numbered(await f.text(),type),type)
  else if(/\.midi?$/i.test(f.name))s=midi(new Uint8Array(await f.arrayBuffer()),type)
  else{
   let Audio=window.OfflineAudioContext||window.webkitOfflineAudioContext
   let audio=await new Audio(1,1,8000).decodeAudioData(await f.arrayBuffer())
   check(audio.duration<=180,'请裁剪到 3 分钟内')
   s=await melody(audio.getChannelData(0),audio.sampleRate,type)
  }
  add(s,name)
 }catch(err){msg('导入失败 · '+err.message)}
}
function scaled(t,k,d,rate){
 return d?[Math.round(t/rate),k,Math.round(d/rate)]:[Math.round(t/rate),k]
}
function playlist(){
 const rate=+$('speed').value
 return [song,...songs,demo].filter((s,i)=>profile(s)===mode&&(!i||s!==song))
  .map(s=>({mode,name:s.name,notes:s.notes.map(([t,k,d])=>scaled(t,k,d,rate))}))
}
function section(){
 const t=+$('seek').value,rate=+$('speed').value
 return song.notes.filter(([x,k,d])=>x>=t||x+(d||0)>t)
  .map(([x,k,d])=>scaled(Math.max(0,x-t),k,d?d-Math.max(0,t-x):0,rate))
}
$('play').onclick=()=>{
 if(playing){pause();return}
 let notes=section();if(!notes.length){msg('当前位置之后没有音符，请调整起点。');return}
 let n=0,rate=+$('speed').value
 activateAudio()
 origin=+$('seek').value;start=performance.now();playing=true;$('play').textContent='暂停'
 limit=(+$('seek').max-origin)/rate
 function tick(){
  let dt=performance.now()-start
  if(dt>=limit){pause(true);return}
  while(n<notes.length&&notes[n][0]<=dt){let [,key,len]=notes[n++];sound(key,len)}
  seek(Math.round(origin+dt*rate));frame=requestAnimationFrame(tick)
 }
 tick()
}
$('seek').oninput=e=>{pause();seek(+e.target.value)}
$('speed').onchange=()=>pause()
$('stop').onclick=()=>pause(true)
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()})
$('game').onclick=()=>{
 pause()
 if(!window.Phone){msg('游戏演奏需要 Android 安装包，浏览器支持本地试听和导出。');return}
 let notes=section()
 if(!notes.length){msg('位置之后没有音符');return}
 Phone.prepare(JSON.stringify(playlist()),Math.round(+$('seek').value/+$('speed').value))
}
function save(mid){
 let name=song.name.replace(/[\\/:*?"<>|]/g,'_')+(mid?'.mid':'.pan')
 let bytes=mid?writeMidi(song.notes):new TextEncoder().encode(writePan(song))
 if(window.Phone){
  let data='';for(let byte of bytes)data+=String.fromCharCode(byte)
  Phone.exportFile(name,btoa(data));return
 }
 let a=document.createElement('a');a.href=URL.createObjectURL(new Blob([bytes]));a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(a.href),30000)
}
$('mid').onclick=()=>save(true);$('pan').onclick=()=>save(false)
if(typeof Phone==='undefined')$('game').textContent='演奏说明'
if(typeof Phone!=='undefined'&&Phone.panelStatus){
 $('panelState').hidden=false
 function displayStatus(){
  const state=Phone.panelStatus()
  $('panelLabel').textContent='悬浮窗 · '+state
  $('closePanel').hidden=state==='未开启'
 }
 $('closePanel').onclick=()=>{Phone.closePanel();setTimeout(displayStatus,200)}
 document.addEventListener('visibilitychange',()=>{if(!document.hidden)displayStatus()})
 displayStatus()
 setInterval(()=>{if(!document.hidden)displayStatus()},1300)
}
let initial=profile(songs[0]||demo)
try{let x=localStorage.getItem('instrument');if(x==='pan'||x==='tian')initial=x}catch{}
switchMode(initial)
