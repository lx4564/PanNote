'use strict'
const modes={
 pan:{keys:'BFGHJKTYU', pitches:[45,52,53,55,57,59,60,62,64],digits:['低6','3','4','5','6','7','高1','高2','高3']},
 tian:{keys:'BNMFGHJKCVRTYUI', pitches:[55,57,59,60,62,64,65,67,69,71,72,74,76,77,79],digits:['低5','低6','低7','1','2','3','4','5','6','7','高1','高2','高3','高4','高5']}
}
let mode='pan', {keys,pitches}=modes.pan
function profile(s){return s.mode==='tian'?'tian':'pan'}
function check(ok,msg='无法读取曲谱或文件不完整'){if(!ok)throw Error(msg)}
function validate(notes,type=mode){
 check(notes.length>0&&notes.length<=20000,'需要 1 至 20000 个音符')
 let prev=0
 for(let [t,k,d=0] of notes){
  check(Number.isInteger(t)&&t>=prev&&t<=600000&&Number.isInteger(k)&&k>=0&&k<modes[type].keys.length&&Number.isInteger(d)&&d>=0&&t+d<=600000,'音符或时间无效，最长支持 10 分钟')
  prev=t
 }
 return notes
}
function normalized(notes,type){
 validate(notes,type)
 let result=[],last=[]
 for(let [t,k,d=0] of notes){
  let prev=last[k]
  if(prev&&prev[0]===t){
   if(type==='tian'&&d>(prev[2]||0))prev[2]=d
   continue
  }
  if(prev&&prev[2])prev[2]=Math.min(t-prev[0],prev[2])
  let n=type==='tian'&&d?[t,k,d]:[t,k]
  last[k]=n;result.push(n)
 }
 return result
}
function parseText(text,type=mode,groups=false){
 check(text.length<=4194304,'文本曲谱过长')
 let source={}
 let lines=text.trim().replace(/：/g,':').replace(/＠/g,'@').split(/\r?\n/),name='',notes=[],time=0
 const pan=lines[0]==='PAN1'||lines[0]==='PAN2 TIAN15'
 if(pan){
  check(lines.length>=5,'PAN 谱头不完整')
  if(lines[2]&&lines[2]!=='PanNote Mobile')source.credit=lines[2].slice(0,200)
  if(lines[3]&&/^https:\/\/(?:www\.mapforge\.top|rocomusic\.cn)\/scores\/[\w.%-]+$/i.test(lines[3]))source.url=lines[3]
  type=lines[0]==='PAN1'?'pan':'tian';name=lines[1];lines.splice(0,4)}
 let keys=modes[type].keys
 if(pan||/^\d+\s+[A-Z]+(?:\s+\d+)?$/i.test(lines[0]||'')){
  for(let line of lines){
   if(!line.trim())continue
   let m=line.trim().match(/^(\d+)\s+([A-Z]+)(?:\s+(\d+))?$/i);check(m&&m[2].length<=keys.length&&(!m[3]||type==='tian'),'时间谱请使用「毫秒 键名」')
   for(let c of m[2].toUpperCase())notes.push([+m[1],keys.indexOf(c),+(m[3]||0)])
   check(notes.length<=20000)
  }
 }else{
  let bpm=120
  lines=lines.filter(line=>{
   let tempo=line.trim().match(/^#?\s*(?:BPM|速度)[ :=\t]+(\d+(?:\.\d+)?)$/i)
   if(tempo)bpm=Math.round(+tempo[1])
   return !tempo
  })
  check(bpm>=30&&bpm<=400,'速度范围 30 到 400 BPM')
  const unit=60000/bpm
  if(lines.some(l=>/[a-z-]:[\d.]/i.test(l))){
   let index=lines.findIndex(l=>/^\s*[a-z-]:[\d.]/i.test(l))
   check(index>=0&&index<=3,'请粘贴工作台键谱')
   let heading=lines.slice(0,index).join(' ')
   check(!(type==='tian'?/handpan-nine|九音手碟/i:/tiandian|天钿/i).test(heading),'请选择对应的乐器')
   function beats(s){
    check(/^(?:\d+\.?\d*|\.\d+)(?:\/(?:\d+\.?\d*|\.\d+))?$/.test(s),'拍数格式无效')
    let a=s.split('/'),n=+a[0]/(a.length===2?+a[1]:1)
    check(a.length<=2&&n>=0&&n<=4000,'拍数无效');return n
   }
   for(let item of lines.slice(index).join(' ').toUpperCase().split(/[\s|,，]+/).filter(Boolean)){
    let m=item.match(/^([A-Z-]):([\d./]+)(?:@([\d./]+))?$/)
    check(m,'工作台键谱可用 F:1 或 F:0@2 H:1@1')
    if(m[1]!=='-')notes.push([Math.round(time),keys.indexOf(m[1]),Math.round(beats(m[3]||'0')*unit)])
    time+=beats(m[2])*unit;check(notes.length<=20000)
   }
  }else{
   if(groups){
    check(lines.every(line=>/^[a-z0\s,，|-]*$/i.test(line)),'易读按键只用字母和空格，如 FHK R -，其他谱请取消勾选')
    lines=lines.map(line=>line.replace(/[A-Z]{2,}/gi,x=>'['+x+']'))
   }
   let chord=false,start=0
   for(let c of lines.join('').toUpperCase()){
    if(/\s|[|,，]/.test(c))continue
    if(c==='['&&!chord){chord=true;start=notes.length;continue}
    if(c===']'&&chord){check(notes.length>start,'和弦不能为空');chord=false}
    else if(keys.includes(c))notes.push([Math.round(time),keys.indexOf(c)])
    else check(!chord&&(c==='-'||c==='0'),'无法识别按键 '+c)
    if(!chord)time+=unit
    check(notes.length<=20000)
   }
   check(!chord,'和弦缺少 ]')
  }
 }
 return {name,...source,notes:normalized(notes,type),mode:type}
}
function writePan(s){
 let type=profile(s),key=modes[type].keys
 return (type==='tian'?'PAN2 TIAN15':'PAN1')+'\n'+s.name.replace(/[\r\n]/g,' ')+'\n'+(s.credit||'PanNote Mobile').replace(/[\r\n]/g,' ')+'\n'+(s.url||'').replace(/[\r\n]/g,'')+'\n'+s.notes.map(([t,k,d])=>t+' '+key[k]+(type==='tian'?' '+(d||0):'')).join('\n')
}
function fit(events,type=mode){
 const pitches=modes[type].pitches

 let count=Array(128).fill(0)
 for(let [,p] of events){check(p>=0&&p<128);count[p]++}
 let nearest=p=>pitches.reduce((a,b)=>Math.abs(b-p)<Math.abs(a-p)?b:a)
 let best=Infinity,shift=0
 for(let s=-96;s<=96;s++){
  let cost=Math.abs(s)
  count.forEach((n,p)=>{if(n){let d=nearest(p+s)-p-s;if(d)cost+=n*(d*d+2)*200}})
  if(cost<best){best=cost;shift=s}
 }
 let notes=[],last=Array(pitches.length).fill(null),miss=0,merged=0
 for(let [t,p,d=0] of events){
  let v=nearest(p+shift),k=pitches.indexOf(v)
  if(v!==p+shift)miss++
  if(last[k]&&t-last[k][0]<35){if(d)last[k][2]=Math.max(last[k][2]||0,t+d-last[k][0]);merged++;continue}
  last[k]=[t,k,d];notes.push(last[k])
 }
 return {notes:normalized(notes,type),miss,merged,shift,mode:type}
}
function rating(s){
 let close=s.notes.filter(([t],i)=>i&&t-s.notes[i-1][0]<36&&(profile(s)!=='tian'||t!==s.notes[i-1][0])).length
 let merges=s.merged||0
 return Math.max(0,100-Math.ceil(100*((s.miss||0)+merges+.4*close)/(s.notes.length+merges)+(s.shift?3:0)))
}
function midi(a,type=mode){
 let i=0,end=a.length
 function read(n=1){check(i+n<=end);let x=0;while(n--)x=x*256+a[i++];return x}
 function vl(){let v=0;for(let j=0;j<4;j++){let b=read();v=v*128+(b&127);if(b<128)return v}throw Error('MIDI 时间无效')}
 check(read(4)===0x4d546864)
 let header=read(4),fmt=read(2),tracks=read(2),ppq=read(2)
 check(header>=6&&fmt<=1&&tracks<=512&&ppq&&ppq<32768,'仅支持 MIDI 0 / 1 型 PPQ')
 i=8+header
 let events=[]
 while(tracks--){
  end=a.length;check(read(4)===0x4d54726b)
  let len=read(4);end=i+len;check(end<=a.length)
  let tick=0,status=0
  while(i<end){
   tick+=vl()
   if(a[i]>=128)status=read()
   check(status>=128)
   if(status===255){
    let type=read(),size=vl()
    if(type===81&&size===3)events.push([tick,-1,read(3)])
    else i+=size
    status=0
   }else if(status===240||status===247){let n=vl();i+=n;status=0}
   else {
    check(status<240)
    let cmd=status>>4,p=read(),v=cmd===12||cmd===13?0:read()
    check(p<=127&&v<=127);if((cmd===9||cmd===8)&&(status&15)!==9)events.push([tick,p,0,tracks*2048+(status&15)*128+p,cmd===8||!v])
   }
   check(i<=end&&events.length<=50000)
  }
 }
 let tempo=500000,t=0,ms=0,notes=[],held=new Map()
 for(let [at,p,rate,id,off] of events.sort((x,y)=>x[0]-y[0])){
  if(notes.length)ms+=(at-t)*tempo/ppq/1000;t=at
  if(p===-1){check(rate);tempo=rate;continue}
  let prev=held.get(id)
  if(prev){prev[2]=Math.min(600000,Math.round(ms))-prev[0];held.delete(id)}
  if(!off){
   check(ms<=600000,'最长支持 10 分钟')
   let hit=[Math.round(ms),p];held.set(id,hit);notes.push(hit)
  }
 }
 return fit(notes,type)
}
function writeMidi(notes,type=mode){
 const pitches=modes[type].pitches
 let track=[0,255,81,3,7,161,32],last=0,events=[]
 let next=[]
 for(let i=notes.length-1;i>=0;i--){
  let [t,k,d]=notes[i]
  events.push([t,144,pitches[k],90],[Math.min(t+(d||100),next[k]||Infinity),128,pitches[k],0])
  next[k]=t
 }
 for(let [t,...e] of events.reverse().sort((a,b)=>a[0]-b[0]||a[1]-b[1])){
  let dt=t-last,v=[dt&127];while(dt>>=7)v.unshift(128|(dt&127))
  track.push(...v,...e);last=t
 }
 track.push(0,255,47,0)
 let n=track.length
 return Uint8Array.from([77,84,104,100,0,0,0,6,0,0,0,1,1,244,77,84,114,107,n>>>24,n>>>16,n>>>8,n,...track])
}
async function melody(data,rate,type=mode){
 let out=[],prev=-1,run=0
 for(let pos=0;pos+640<data.length;pos+=240){
  if(pos%24000===0)await new Promise(r=>setTimeout(r,0))
  let energy=0
  for(let i=0;i<480;i++)energy+=data[pos+i]**2
  let p=-1
  if(energy>.035){
   let min=1,lag=0
   for(let j=7;j<=144;j++){
    let d=0
    for(let i=0;i<480;i+=2)d+=(data[pos+i]-data[pos+i+j])**2
    d/=energy
    if(d<min){min=d;lag=j}else if(min<.12)break
   }
   if(min<.25)p=Math.round(69+12*Math.log2(rate/lag/440))
  }
  if(type==='tian'&&run>=3&&prev>=0)out[out.length-1][2]=Math.round(pos*1000/rate)-out[out.length-1][0]
  if(p!==prev){prev=p;run=0}
  if(++run===3&&p>=0)out.push([Math.round((pos-480)*1000/rate),p])
 }
 return fit(out,type)
}
