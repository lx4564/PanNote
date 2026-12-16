package io.github.lx4564.pannote;
import static io.github.lx4564.pannote.PanelState.Action.*;
final class PanelStateTest {
 static PanelState s=new PanelState();
 static long t;
 static void check(PanelState.Action want,String target,boolean attached,boolean unknown){
  PanelState.Action result=s.sample(t+=250,target,attached,unknown);
  if(result!=want)throw new AssertionError("expected "+want+" got "+result+" at "+t);
 }
 static void enter(){
  check(WAIT,"game",false,false);check(SHOW,"game",false,false);check(KEEP,"game",true,false);
 }
 public static void main(String[] args){
  check(OFF,"game",false,false);s.enable();t+=90000;enter();
  for(int i=0;i<100;i++){
   check(KEEP,null,true,true);check(KEEP,null,true,true);check(KEEP,"game",true,false);
   check(HIDE,null,true,false);t+=360000;enter();
   s.hidden();check(WAIT,null,false,false);enter();
  }
  check(RETRY,"game",false,false);check(WAIT,"game",false,false);t+=1500;enter();
  check(HIDE,"rotated",true,false);enter();
  check(KEEP,null,true,true);check(KEEP,null,true,true);check(HIDE,null,true,true);enter();
  check(HIDE,null,true,false);s.disable();check(OFF,"game",true,false);
  s.enable();enter();s.lost(t);check(WAIT,"game",false,false);t+=1000;enter();
  s.disable();t+=10000000;check(OFF,"game",false,false);
  System.out.println("PASS 100 returns, long wait, transient loss, rotation, detach, retry, explicit exit");
 }
}
