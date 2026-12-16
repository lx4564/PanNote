package io.github.lx4564.pannote;

/** Does not authorize playback. Only a fresh press on the game panel can start it. */
final class PanelState {
 enum Action {OFF, WAIT, SHOW, KEEP, HIDE, RETRY}
 private boolean enabled,visible;
 private int misses;
 private long retryAt;
 private String candidate;
 void enable(){disable();enabled=true;}
 void disable(){enabled=false;hidden();}
 void hidden(){visible=false;candidate=null;misses=0;retryAt=0;}
 void lost(long now){hidden();retryAt=now+800;}
 Action sample(long now,String target,boolean attached,boolean unknown){
  if(!enabled)return Action.OFF;
  if(target==null){
   if(!visible){candidate=null;return Action.WAIT;}
   if(unknown && attached && ++misses<=2)return Action.KEEP;
   hidden();return Action.HIDE;
  }
  misses=0;
  if(visible){
   if(!target.equals(candidate)){hidden();return Action.HIDE;}
   if(attached)return Action.KEEP;
   lost(now);return Action.RETRY;
  }
  if(now<retryAt)return Action.WAIT;
  if(!target.equals(candidate)){candidate=target;return Action.WAIT;}
  visible=true;return Action.SHOW;
 }
}
