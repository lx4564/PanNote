package io.github.lx4564.pannote;
final class TransportTest {
 static void check(boolean ok){if(!ok)throw new AssertionError();}
 public static void main(String[] args){
  int[] notes={0,250,250,400,10200,35000,61000,72000,90000};
  Transport t=new Transport(notes);
  t.seek(250); check(t.index==1);
  t.play(1000,200);check(t.waitMs(1000)==200);
  t.index++;t.pause(1200);t.play(3000,0);
  check(t.index==2&&t.waitMs(3000)==0);t.index++;
  t.seek(42000);check(t.index==6);t.play(100,0);check(t.waitMs(100)==19000);
  t.pause(400);check(t.cursor==42300);t.play(50000,0);
  check(t.position(50000)==42300);
  check(t.unknown(50100));check(t.unknown(51000));check(t.position(51000)==42400);
  t.confirmed(51000);check(t.position(51000)==42400);
  check(t.unknown(52000));check(!t.unknown(53200));t.pause(53200);check(t.cursor==43400);
  t.seek(0);t.play(0,0);
  for(int note:notes){check(t.waitMs(note)==0);t.index++;}
  check(t.active&&t.position(90500)==90500);
  t.seek(0);check(t.index==0&&!t.active);
  t.seek(Integer.MAX_VALUE);check(t.index==notes.length-1);
  Transport poly=new Transport(new int[]{0,0,500,500,1500},new int[]{900,340,400,550,1100});
  Transport.Frame first=poly.frame(10);
  check(first.notes.length==2&&first.holds[0]==420&&first.holds[1]==340);
  poly.complete(first);check(poly.index==2&&poly.nextTime()==500);
  poly.seek(250);poly.play(2000,200);check(poly.waitMs(2000)==200);
  first=poly.frame(10);check(first.holds[0]==226&&first.holds[1]==90);
  poly.complete(first);check(poly.index==2);
  poly.seek(500);first=poly.frame(10);check(first.notes.length==3&&first.holds[0]==400);
  poly.complete(first);check(poly.index==4);
  poly.seek(2500);check(!poly.done());first=poly.frame(10);check(first.holds[0]==100);
  poly.complete(first);check(poly.done());
  poly.seek(0);first=poly.frame(1);check(first.notes.length==1);poly.complete(first);check(poly.index==1);
  Transport giant=new Transport(new int[15]);first=giant.frame(10);giant.complete(first);
  check(first.notes.length==10&&giant.frame(10).notes.length==5);
  System.out.println("PASS chords, bounded holds, partial seek, fallback and 15-way chord splitting");
  int[] dense=new int[2000];
  for(int i=0;i<dense.length;i++)dense[i]=i/3*85;
  t=new Transport(dense);t.play(0,0);
  long tick=0;
  for(int i=0;i<dense.length;i++){
   tick+=t.waitMs(tick);
   check(t.waitMs(tick)==0&&t.active);
   check(t.position(tick)==dense[i]);
   t.index++;tick+=80;
  }
  check(t.index==2000);
  System.out.println("PASS seek, chord pause, resume, focus gap, 90s whole song and 2000 dense notes");
 }
}
