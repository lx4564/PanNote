'use strict'
const keys='BFGHJKTYU', pitches=[45,52,53,55,57,59,60,62,64]
function check(ok,msg='无法读取曲谱或文件不完整'){if(!ok)throw Error(msg)}
function validate(notes){
 check(notes.length>0&&notes.length<=20000,'需要 1 至 20000 个音符')
 let prev=0
 for(let [t,k] of notes){
  check(Number.isInteger(t)&&t>=prev&&t<=600000&&Number.isInteger(k)&&k>=0&&k<9,'音符或时间无效，最长支持 10 分钟')
  prev=t
 }
 return notes
}
function parseText(text){
 let lines=text.trim().split(/\r?\n/),name='',notes=[],time=0
 if(lines[0]==='PAN1'){name=lines[1];lines.splice(0,4)}
 if(/^\d+\s+[BFGHJKTYU]+$/i.test(lines[0]||'')&&(name||!lines[0].startsWith('0 ')||lines.length>1)){
  for(let line of lines){
   if(!line.trim())continue
   let m=line.trim().match(/^(\d+)\s+([BFGHJKTYU]+)$/i);check(m,'时间谱请使用「毫秒 键名」')
   for(let c of m[2].toUpperCase())notes.push([+m[1],keys.indexOf(c)])
  }
 }else{
  let bpm=120
  if(/^BPM=/i.test(lines[0]))bpm=+lines.shift().slice(4)
  check(bpm>=30&&bpm<=400,'速度范围 30 到 400 BPM')
  let chord=false
  for(let c of lines.join('').toUpperCase()){
   if(/\s|[|,，]/.test(c))continue
   if(c==='['&&!chord){chord=true;continue}
   if(c===']'&&chord)chord=false
   else if(keys.includes(c))notes.push([Math.round(time),keys.indexOf(c)])
   else check(c==='-'||c==='0','无法识别按键 '+c)
   if(!chord)time+=60000/bpm
  }
  check(!chord,'和弦缺少 ]')
 }
 return {name,notes:validate(notes)}
}
function fit(events){
 let count=Array(128).fill(0)
 for(let [,p] of events){check(p>=0&&p<128);count[p]++}
 let nearest=p=>pitches.reduce((a,b)=>Math.abs(b-p)<Math.abs(a-p)?b:a)
 let best=Infinity,shift=0
 for(let s=-72;s<=60;s++){
  let cost=Math.abs(s)
  count.forEach((n,p)=>{if(n){let d=nearest(p+s)-p-s;if(d)cost+=n*(d*d+2)*200}})
  if(cost<best){best=cost;shift=s}
 }
 let notes=[],last=Array(9).fill(-100),miss=0,merged=0
 for(let [t,p] of events){
  let v=nearest(p+shift),k=pitches.indexOf(v)
  if(v!==p+shift)miss++
  if(t-last[k]<35){merged++;continue}
  notes.push([t,k]);last[k]=t
 }
 return {notes:validate(notes),miss,merged,shift}
}
function rating(s){
 let close=s.notes.filter(([t],i)=>i&&t-s.notes[i-1][0]<36).length
 let merges=s.merged||0
 return Math.max(0,100-Math.ceil(100*((s.miss||0)+merges+.4*close)/(s.notes.length+merges)+(s.shift?3:0)))
}
function midi(a){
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
    if(cmd===9&&v&&status!==153)events.push([tick,p])
   }
   check(i<=end&&events.length<=50000)
  }
 }
 let tempo=500000,t=0,ms=0,notes=[]
 for(let [at,p,rate] of events.sort((x,y)=>x[0]-y[0])){
  ms+=(at-t)*tempo/ppq/1000;t=at
  if(p===-1){check(rate);tempo=rate}else notes.push([Math.round(ms),p])
 }
 return fit(notes)
}
function writeMidi(notes){
 let track=[0,255,81,3,7,161,32],last=0,events=[]
 for(let [t,k] of notes)events.push([t,144,pitches[k],90],[t+32,128,pitches[k],0])
 for(let [t,...e] of events.sort((a,b)=>a[0]-b[0])){
  let dt=t-last,v=[dt&127];while(dt>>=7)v.unshift(128|(dt&127))
  track.push(...v,...e);last=t
 }
 track.push(0,255,47,0)
 let n=track.length
 return Uint8Array.from([77,84,104,100,0,0,0,6,0,0,0,1,1,244,77,84,114,107,n>>>24,n>>>16,n>>>8,n,...track])
}
async function melody(data,rate){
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
  if(p!==prev){prev=p;run=0}
  if(++run===3&&p>=0)out.push([Math.round((pos-480)*1000/rate),p])
 }
 return fit(out)
}
