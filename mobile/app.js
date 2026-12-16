'use strict'
const $=id=>document.getElementById(id),msg=t=>$('msg').textContent=t
let songs=[]
try{songs=JSON.parse(localStorage.getItem('music')||'[]')}catch{msg('当前浏览器无法保存曲库，请导出备份。')}
const demo={...parseText('B F G H J K T Y U Y T K J H G F B'),name:'初见 · 九键试音'}
let song,ctx,playing=false,frame,limit,origin,start,voices=new Set()
const time=t=>Math.floor(t/60000)+':'+String(Math.floor(t/1000)%60).padStart(2,'0')
function sound(k){
 activateAudio()
 const t=ctx.currentTime,o=ctx.createOscillator(),g=ctx.createGain()
 o.frequency.value=440*2**((pitches[k]-69)/12)
 g.gain.setValueAtTime(.001,t);g.gain.linearRampToValueAtTime(.15,t+.01);g.gain.exponentialRampToValueAtTime(.001,t+.68)
 o.connect(g);g.connect(ctx.destination);o.start();o.stop(t+.7)
 voices.add(o);o.onended=()=>voices.delete(o)
 let b=$('pads').children[k];b.className='on';setTimeout(()=>b.className='',160)
}
function activateAudio(){
 ctx=ctx||new (window.AudioContext||window.webkitAudioContext)()
 if(ctx.state!=='running')ctx.resume()
}
const digits=['6','3','4','5','6','7','1','2','3']
for(let i=0;i<9;i++){
 let b=document.createElement('button');b.textContent=digits[i]
 b.title=(i===0?'低音':i>=6?'高音':'中音')+digits[i]
 b.onclick=()=>sound(i);$('pads').append(b)
}
function seek(t){$('seek').value=t;$('clock').textContent=time(t)}
function pause(reset=false){
 playing=false;cancelAnimationFrame(frame);$('play').textContent='▶ 试听'
 voices.forEach(o=>o.stop());voices.clear()
 if(reset)seek(0)
}
function choose(s){
 pause(true);song=s;$('title').textContent=s.name;$('score').textContent=rating(s)+' 分'
 $('info').textContent=s.notes.length+' 音　移调 '+(s.shift||0)+'　近似 '+(s.miss||0)+'　合并 '+(s.merged||0)
 $('seek').max=s.notes[s.notes.length-1][0]+650;$('end').textContent=time(+$('seek').max)
 render()
}
function persist(arr){
 try{localStorage.setItem('music',JSON.stringify(arr));songs=arr;return true}
 catch{songs=arr;setTimeout(()=>msg('仅保存在当前页面，关闭前请导出备份。'),0);return true}
}
function add(s,name){
 s.name=(s.name||name||'未命名').trim().slice(0,80)
 let old=songs.find(x=>x.name===s.name&&JSON.stringify(x.notes)===JSON.stringify(s.notes))
 if(old||persist([s,...songs])){$('query').value='';choose(old||s);msg(old?'曲库已有同名同谱。':'已保存到本机，可导出 MIDI。')}
}
let removed
function render(){
 $('list').textContent=''
 for(let s of [...songs,demo]){
  if(!s.name.toLowerCase().includes($('query').value.trim().toLowerCase()))continue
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
$('undo').onclick=()=>{add(removed);$('undo').hidden=!songs.includes(removed)}
$('query').oninput=render
$('paste').onclick=()=>$('editor').hidden=!$('editor').hidden
function numbered(raw){
 if(/PAN1|[BFGHJKTYU]/i.test(raw.replace(/^BPM=\d+\s*/i,'')))return raw
 return raw.replace(/^(?!BPM=).*$/gmi,line=>line.replace(/低6|高[123]|[1234567]/g,n=>{
  let idx=['低6','3','4','5','6','7','高1','高2','高3'].indexOf(n)
  return idx<0?n:keys[idx]
 }))
}
$('save').onclick=()=>{try{add(parseText(numbered($('body').value)),$('name').value);$('editor').hidden=true}catch(e){msg(e.message)}}
$('find').onclick=()=>{
 let q=$('query').value.trim()
 if(window.Phone)Phone.search(q)
 else window.open('https://rocomusic.cn/library?q='+encodeURIComponent(q),'_blank','noopener')
}
$('file').onchange=async e=>{
 let f=e.target.files[0];if(!f)return
 e.target.value='';pause();msg('正在本机分析…')
 try{
  check(f.size<=20971520,'文件不能超过 20 MB')
  let name=f.name.replace(/\.[^.]+$/,''),s
  if(/\.(pan|txt)$/i.test(f.name))s=parseText(numbered(await f.text()))
  else if(/\.midi?$/i.test(f.name))s=midi(new Uint8Array(await f.arrayBuffer()))
  else{
   let Audio=window.OfflineAudioContext||window.webkitOfflineAudioContext
   let audio=await new Audio(1,1,8000).decodeAudioData(await f.arrayBuffer())
   check(audio.duration<=180,'请裁剪到 3 分钟内')
   s=await melody(audio.getChannelData(0),audio.sampleRate)
  }
  add(s,name)
 }catch(err){msg('导入失败 · '+err.message)}
}
function playlist(){
 const rate=+$('speed').value
 const queue=[{name:song.name,notes:song.notes.map(([t,k])=>[Math.round(t/rate),k])}]
 for(let s of [...songs,demo]){
  if(s!==song)queue.push({name:s.name,notes:s.notes.map(([t,k])=>[Math.round(t/rate),k])})
 }
 return queue
}
function section(){
 let t=+$('seek').value,rate=+$('speed').value
 return song.notes.filter(([x])=>x>=t).map(([x,k])=>[Math.round((x-t)/rate),k])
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
  while(n<notes.length&&notes[n][0]<=dt)sound(notes[n++][1])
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
 let bytes=mid?writeMidi(song.notes):new TextEncoder().encode('PAN1\n'+song.name+'\nPanNote Mobile\n\n'+song.notes.map(([t,k])=>t+' '+keys[k]).join('\n'))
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
choose(songs[0]||demo)
