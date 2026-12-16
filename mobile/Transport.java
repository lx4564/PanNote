package io.github.lx4564.pannote;

// Times already include the selected tempo. Pausing keeps the next unplayed note,
// even across chords; an explicit seek resets it with a lower-bound search.
final class Transport {
 final int[] times;
 final int duration;
 int cursor,index;
 long base,missing=-1;
 boolean active;
 Transport(int[] timeline){times=timeline;duration=times[times.length-1]+650;}
 void seek(int ms){
  active=false;missing=-1;
  cursor=Math.max(0,Math.min(times[times.length-1],ms));
  int lo=0,hi=times.length;
  while(lo<hi){int mid=(lo+hi)>>>1;if(times[mid]<cursor)lo=mid+1;else hi=mid;}
  index=lo;
 }
 void play(long now,int delay){
  if(index>=times.length)seek(0);
  base=now+delay-cursor;missing=-1;active=true;
 }
 int position(long now){
  if(!active)return cursor;
  int ceiling=index<times.length?times[index]:duration;
  return (int)Math.max(cursor,Math.min(ceiling,(missing<0?now:missing)-base));
 }
 void pause(long now){cursor=position(now);active=false;missing=-1;}
 boolean unknown(long now){if(missing<0)missing=now;return now-missing<1200;}
 void confirmed(long now){if(missing>=0){base+=now-missing;missing=-1;}}
 long waitMs(long now){
  long delta=base+times[index]-now;
  // Let dense chords extend the clock instead of aborting or bursting taps.
  if(delta< -100)base-=delta;
  return Math.max(0,delta);
 }
}
