package io.github.lx4564.pannote;

// Times already include the selected tempo. Pausing keeps the next unplayed note,
// even across chords; an explicit seek resets it with a lower-bound search.
final class Transport {
 final int[] times;
 final int duration,latest;
 final int[] lengths;
 int[] tail=new int[0];int offset;
 int cursor,index;
 long base,missing=-1;
 boolean active;
 Transport(int[] timeline){this(timeline,new int[timeline.length]);}
 Transport(int[] timeline,int[] holds){
  times=timeline;lengths=holds;
  int last=times[times.length-1],end=last;
  for(int i=0;i<times.length;i++)end=Math.max(end,times[i]+lengths[i]);
  latest=Math.max(last,end-1);duration=Math.max(last+650,end);
 }
 void seek(int ms){
  active=false;missing=-1;
  cursor=Math.max(0,Math.min(latest,ms));
  int lo=0,hi=times.length;
  while(lo<hi){int mid=(lo+hi)>>>1;if(times[mid]<cursor)lo=mid+1;else hi=mid;}
  index=lo;offset=0;
  // Resume only the still sounding part of each note crossing the seek point.
  int count=0;
  for(int i=0;i<lo;i++)if(times[i]+lengths[i]>cursor)count++;
  tail=new int[count];
  for(int i=lo-1;i>=0;i--)if(times[i]+lengths[i]>cursor)tail[--count]=i;
 }
 void play(long now,int delay){
  if(done())seek(0);
  base=now+delay-cursor;missing=-1;active=true;
 }
 int position(long now){
  if(!active)return cursor;
  int ceiling=done()?duration:nextTime();
  return (int)Math.max(cursor,Math.min(ceiling,(missing<0?now:missing)-base));
 }
 void pause(long now){cursor=position(now);active=false;missing=-1;}
 boolean unknown(long now){if(missing<0)missing=now;return now-missing<1200;}
 void confirmed(long now){if(missing>=0){base+=now-missing;missing=-1;}}
 boolean done(){return offset>=tail.length&&index>=times.length;}
 int nextTime(){return offset<tail.length?cursor:times[index];}
 static final class Frame{
  final int[] notes,holds;
  final int next,consumed;
  Frame(int size,int index,int n){notes=new int[size];holds=new int[size];next=index;consumed=n;}
 }
 Frame frame(int maxStrokes){
  int at=nextTime(),carry=Math.min(maxStrokes,tail.length-offset);
  int end=index;
  while(end<times.length&&times[end]==at&&end-index+carry<maxStrokes)end++;
  Frame f=new Frame(end-index+carry,end,carry);
  // Bound any single OS gesture so a stop or a focus change stays responsive.
  int bound=end==times.length?420:Math.min(420,Math.max(28,times[end]-at-24));
  for(int i=0;i<f.notes.length;i++){
   int n=i<carry?tail[offset+i]:index+i-carry;
   f.notes[i]=n;
   f.holds[i]=lengths[n]==0?48:Math.max(28,Math.min(bound,times[n]+lengths[n]-at));
  }
  return f;
 }
 void complete(Frame f){index=f.next;offset+=f.consumed;}
 long waitMs(long now){
  long delta=base+nextTime()-now;
  // Let dense chords extend the clock instead of aborting or bursting taps.
  if(delta< -100)base-=delta;
  return Math.max(0,delta);
 }
}
