package io.github.lx4564.pannote;
import android.accessibilityservice.*;
import android.app.KeyguardManager;
import android.content.*;
import android.graphics.*;
import android.os.*;
import android.view.*;
import android.view.accessibility.*;
import android.widget.*;
import org.json.*;

public class Play extends AccessibilityService {
 static volatile Play instance;
 static volatile String status="服务未连接";
 Transport clock;
 SeekBar seek;
 TextView elapsed;
 Button toggle;
 boolean dragging,resumeDrag;
 long checkpoint;
 String reason="";
 static void forget(Context c){
  c.getSharedPreferences("session",0).edit().clear().apply();
  c.getSharedPreferences("position",0).edit().clear().apply();
 }
 void savePosition(){
  if(queue==null||clock==null)return;
  checkpoint=SystemClock.uptimeMillis();
  getSharedPreferences("position",0).edit().putInt("track",selected)
   .putInt("cursor",clock.position(checkpoint)).apply();
 }
 final PanelState state=new PanelState();
 final Runnable monitor=this::poll;
 String lastTarget;
 boolean retrying;
 long shownAt;
 final Handler h=new Handler(Looper.getMainLooper());
 WindowManager wm;
 View overlay;
 String game;
 int[] times,pads;
 boolean tian;
 int epoch,selected;
 JSONArray queue;
 boolean ready,mini;
 String title;
 int[] xy;
 final Handler player=new Handler(Looper.getMainLooper());


 int width,height,rotation;
 boolean running;

 protected void onServiceConnected(){
  super.onServiceConnected();
  wm=getSystemService(WindowManager.class);
  instance=this;
  String snapshot=getSharedPreferences("session",0).getString("queue",null);
  if(snapshot==null){status="未开启";return;}
  try{
   queue=new JSONArray(snapshot);
   SharedPreferences pos=getSharedPreferences("position",0);
   selected=pos.getInt("track",0);loadSong();clock.seek(pos.getInt("cursor",0));
   reason="已恢复 · 请点继续";state.enable();leave();
  }catch(Exception ignored){stop();}
 }
 public void onDestroy(){
  if(instance==this){instance=null;status="服务未连接";}
  state.disable();resetWindow();super.onDestroy();
 }
 public void onInterrupt(){if(running)reason="服务被系统中断";leave();}
 void cancelPlayer(){
  if(clock!=null&&running){clock.pause(SystemClock.uptimeMillis());savePosition();}
  epoch++;running=false;player.removeCallbacksAndMessages(null);
 }
 void resetWindow(){
  cancelPlayer();dragging=resumeDrag=false;game=null;h.removeCallbacksAndMessages(null);clear();
 }
 void stop(){
  state.disable();resetWindow();times=null;queue=null;clock=null;forget(this);
  mini=false;retrying=false;lastTarget=null;status="未开启";
 }
 void clear(){
  if(overlay!=null){try{wm.removeViewImmediate(overlay);}catch(Exception ignored){}overlay=null;}
 }
 void arm(JSONArray a,int position)throws Exception{
  stop();
  queue=a;selected=0;loadSong();
  clock.seek(position);
  getSharedPreferences("session",0).edit().putString("queue",queue.toString()).apply();
  savePosition();
  state.enable();leave();
 }
 void loadSong()throws Exception{
  JSONObject item=queue.getJSONObject(selected);
  String type=item.optString("mode","pan");
  if(!type.equals("tian")&&!type.equals("pan"))throw new Exception();
  if(!type.equals(queue.getJSONObject(0).optString("mode","pan")))throw new Exception();
  tian=type.equals("tian");
  title=(tian?"天钿 · ":"手碟 · ")+item.getString("name");
  JSONArray a=item.getJSONArray("notes");
  if(a.length()<1||a.length()>20000)throw new Exception();
  times=new int[a.length()];pads=new int[a.length()];int[] lengths=new int[a.length()];
  for(int i=0;i<a.length();i++){
   times[i]=a.getJSONArray(i).getInt(0);pads[i]=a.getJSONArray(i).getInt(1);
   lengths[i]=tian?a.getJSONArray(i).optInt(2,0):0;
   if(times[i]<0||times[i]>1200000||pads[i]<0||pads[i]>=(tian?15:9)||(i>0&&times[i]<times[i-1])
      ||lengths[i]<0||lengths[i]>1200000-times[i])throw new Exception();
  }
  clock=new Transport(times,lengths);reason="";
 }
 boolean unlocked(){
  return getSystemService(PowerManager.class).isInteractive()&&!getSystemService(KeyguardManager.class).isKeyguardLocked();
 }
 String foreground(){
  if(!unlocked())return "";
  try{
   AccessibilityNodeInfo node=getRootInActiveWindow();
   if(node==null)return "";
   CharSequence pkg=node.getPackageName();node.recycle();
   return pkg==null?"":pkg.toString();
  }catch(RuntimeException ignored){return "";}
 }
 Point size(){Point p=new Point();wm.getDefaultDisplay().getRealSize(p);return p;}
 boolean valid(){
  return game!=null&&game.equals(foreground())&&rotation==wm.getDefaultDisplay().getRotation()&&size().equals(width,height);
 }
 boolean matches(String pkg){
  if(pkg.isEmpty()||getPackageName().equals(pkg))return false;
  if(pkg.equals(lastTarget))return true;
  try{
   String label=getPackageManager().getApplicationLabel(getPackageManager().getApplicationInfo(pkg,0)).toString();
   if(label.contains("洛克王国")||label.contains("洛克王國")){lastTarget=pkg;return true;}
  }catch(Exception ignored){}
  return false;
 }
 void schedule(int ms){
  h.removeCallbacks(monitor);
  if(queue!=null&&instance==this)h.postDelayed(monitor,ms);
 }
 void poll(){
  if(queue==null||instance!=this)return;
  long now=SystemClock.uptimeMillis();
  boolean awake=unlocked();
  String pkg=awake?foreground():"";
  Point p=size();int turn=wm.getDefaultDisplay().getRotation();
  boolean match=matches(pkg);
  String target=match&&p.x>p.y?pkg+"/"+p.x+"/"+p.y+"/"+turn:null;
  boolean attached=overlay!=null&&overlay.isAttachedToWindow()&&(overlay.isShown()||now-shownAt<500);
  if(running){
   if(!awake||!p.equals(width,height)||turn!=rotation||!attached){reason="窗口变化";leave();return;}
   if(pkg.isEmpty()){
    if(!clock.unknown(now)){reason="前台识别中断";leave();return;}
    schedule(120);return;
   }
   if(!pkg.equals(game)){reason="已切出游戏";leave();return;}
   clock.confirmed(now);
  }
  PanelState.Action action=state.sample(now,target,attached,awake&&pkg.isEmpty());
  switch(action){
   case SHOW:
    game=pkg;width=p.x;height=p.y;rotation=turn;restore();menu();break;
   case HIDE:
   case RETRY:
    resetWindow();retrying=action==PanelState.Action.RETRY;break;
   case OFF:return;
   default:break;
  }
  if(game!=null)status=running?"演奏中":"已显示";
  else if(!awake)status="等待解锁";
  else if(match&&p.x<=p.y)status="等待游戏横屏";
  else if(retrying&&match)status="正在重建";
  else status="已开启，等待横屏游戏";
  if(!reason.isEmpty()&&!running)status+=" · "+reason;
  schedule(game!=null||match?250:awake?1100:3000);
 }
 void leave(){
  if(queue==null||instance!=this)return;
  state.hidden();resetWindow();status="已开启，等待横屏游戏";schedule(250);
 }
 public void onAccessibilityEvent(AccessibilityEvent e){
  if(queue==null||instance!=this)return;
  if(running&&e.getPackageName()!=null&&!game.contentEquals(e.getPackageName())&&!getPackageName().contentEquals(e.getPackageName())){
   // Events can describe transient popups. Verify the active window instead.
   schedule(25);return;
  }
  // Never tear down the idle panel on an unconfirmed system event.
  if(game==null&&unlocked()&&e.getPackageName()!=null&&matches(e.getPackageName().toString())){h.removeCallbacks(monitor);h.post(monitor);}
 }
 void show(View view,boolean full){
  clear();
  int z=full?-1:-2;
  WindowManager.LayoutParams params=new WindowManager.LayoutParams(z,z,WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY,
    WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE|WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL|WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,PixelFormat.TRANSLUCENT);
  params.gravity=(!full&&tian?Gravity.BOTTOM:Gravity.TOP)|Gravity.CENTER_HORIZONTAL;
  try{
   wm.addView(view,params);overlay=view;shownAt=SystemClock.uptimeMillis();retrying=false;
  }catch(RuntimeException e){
   resetWindow();state.lost(SystemClock.uptimeMillis());retrying=true;
   status="悬浮窗挂载失败，正在重试";schedule(1000);
  }
 }
 int dp(int x){return Math.round(x*getResources().getDisplayMetrics().density);}
 Button button(String name,Runnable task){
  Button b=new Button(this);b.setText(name);b.setTextSize(14);b.setTextColor(Color.WHITE);
  b.setMinWidth(0);b.setMinimumWidth(dp(43));b.setMinHeight(0);b.setMinimumHeight(dp(44));
  b.setPadding(dp(10),0,dp(10),0);b.setSingleLine(true);
  b.setBackgroundColor(0xf222253d);b.setOnClickListener(v->task.run());return b;
 }
 String config(){return (tian?"tiandian15.":"digits.")+game+"."+width+"."+height+"."+rotation;}
 void restore(){
  ready=false;xy=Layout.preset(width,height,tian);
  try{
   JSONArray a=new JSONArray(getSharedPreferences("pads",0).getString(config(),""));
   if(a.length()!=xy.length)return;
   int[] saved=new int[xy.length];for(int i=0;i<saved.length;i++)saved[i]=a.getInt(i);
   if(Layout.valid(saved,width,height)){xy=saved;ready=true;}
  }catch(Exception ignored){}
 }
 void change(int delta){
  if(delta==0){menu();return;}
  selected=(selected+delta+queue.length())%queue.length();
  try{loadSong();savePosition();menu();}catch(Exception e){stop();}
 }
 String stamp(int ms){return String.format(java.util.Locale.ROOT,"%02d:%02d",ms/60000,ms/1000%60);}
 void refresh(){
  if(seek==null||clock==null||dragging)return;
  int t=clock.position(SystemClock.uptimeMillis());
  seek.setProgress(t);elapsed.setText(stamp(t));
  toggle.setText(!ready?"核对":running?"暂停":clock.cursor>0?"继续":"演奏");
  toggle.setBackgroundColor(running?0xff973d55:0xff207b73);
 }
 void pause(String why){
  cancelPlayer();reason=why;refresh();
 }
 void menu(){
  if(game==null)return;
  LinearLayout bar=new LinearLayout(this);
  bar.setBackgroundColor(0xfa1b1e30);bar.setGravity(Gravity.CENTER_VERTICAL);
  if(mini){bar.addView(button("♫ 展开",()->{mini=false;menu();}));show(bar,false);return;}
  int total=Math.min(width-dp(32),dp(670));
  Button song=button("♫ "+title,()->{pause(reason);library();});
  song.setEllipsize(android.text.TextUtils.TruncateAt.END);
  bar.addView(song,Math.min(dp(114),total/5),dp(44));
  toggle=button("",()->{if(!ready)calibrate();else if(running)pause("");else begin();});
  toggle.setOnTouchListener((v,e)->{
   if(e.getActionMasked()==MotionEvent.ACTION_DOWN&&running){pause("");return true;}
   return false;
  });
  bar.addView(toggle,dp(60),dp(44));
  elapsed=label();bar.addView(elapsed,dp(47),dp(44));
  seek=new SeekBar(this);seek.setMax(clock.duration);
  seek.setOnTouchListener((v,e)->{
   if(e.getActionMasked()==MotionEvent.ACTION_DOWN){
    resumeDrag=running;pause("");dragging=true;
   }else if(e.getActionMasked()==MotionEvent.ACTION_CANCEL){
    resumeDrag=false;dragging=false;refresh();
   }
   return false;
  });
  seek.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
   public void onStartTrackingTouch(SeekBar b){
    if(!dragging){resumeDrag=running;pause("");dragging=true;}
   }
   public void onProgressChanged(SeekBar b,int value,boolean user){
    if(!user)return;
    if(running)pause("");
    clock.seek(value);elapsed.setText(stamp(clock.cursor));
    if(!dragging){savePosition();refresh();}
   }
   public void onStopTrackingTouch(SeekBar b){
    if(!dragging)return;
    dragging=false;boolean go=resumeDrag;resumeDrag=false;
    clock.seek(b.getProgress());savePosition();refresh();
    if(go)begin();
   }
  });
  bar.addView(seek,new LinearLayout.LayoutParams(0,dp(44),1));
  TextView duration=label();duration.setText(stamp(clock.duration));bar.addView(duration,dp(47),dp(44));
  bar.addView(button("归零",()->{pause("");clock.seek(0);savePosition();refresh();}),dp(58),dp(44));
  bar.addView(button("更多",()->{pause(reason);library();}),dp(58),dp(44));
  FrameLayout host=new FrameLayout(this);
  host.addView(bar,new FrameLayout.LayoutParams(total,dp(44)));
  refresh();show(host,false);
 }
 TextView label(){
  TextView v=new TextView(this);v.setTextColor(0xff6be9d0);v.setTextSize(12);
  v.setGravity(Gravity.CENTER);v.setSingleLine(true);return v;
 }
 void library(){
  if(!valid()){leave();return;}
  LinearLayout panel=new LinearLayout(this);
  panel.setOrientation(LinearLayout.VERTICAL);
  panel.setBackgroundColor(0xff171d31);
  LinearLayout controls=new LinearLayout(this);
  controls.addView(button("返回",this::menu));
  controls.addView(button("微调",this::calibrate));
  controls.addView(button("收起",()->{mini=true;menu();}));
  controls.addView(button("退出",this::stop));panel.addView(controls);
  if(!reason.isEmpty()){TextView info=label();info.setText(reason);panel.addView(info);}
  String[] names=new String[queue.length()];
  for(int i=0;i<names.length;i++)names[i]=(i==selected?"▶  ":"     ")+queue.optJSONObject(i).optString("name");
  ListView list=new ListView(this);
  list.setAdapter(new ArrayAdapter<String>(this,android.R.layout.simple_list_item_1,names){
   public View getView(int pos,View reused,ViewGroup parent){
    TextView v=(TextView)super.getView(pos,reused,parent);
    v.setTextColor(pos==selected?0xff64ebcf:Color.WHITE);v.setSingleLine(true);
    v.setEllipsize(android.text.TextUtils.TruncateAt.END);return v;
   }
  });
  list.setOnItemClickListener((parent,row,pos,id)->change(pos-selected));
  list.setSelection(selected);
  panel.addView(list,new LinearLayout.LayoutParams(Math.min(dp(380),width-dp(24)),Math.min(height/2,dp(224))));
  show(panel,false);
 }
 void calibrate(){
  if(!valid()){leave();return;}
  FrameLayout layout=new FrameLayout(this);
  View layer=new View(this){
   int moving=-1;
   int[] before;
   protected void onDraw(Canvas c){
    c.drawColor(0x70101624);
    Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);pen.setTextAlign(Paint.Align.CENTER);pen.setTextSize(dp(14));
    int[] off=new int[2];getLocationOnScreen(off);
    for(int i=0;i<xy.length/2;i++){
     float x=xy[2*i]-off[0],y=xy[2*i+1]-off[1];
     pen.setColor(moving==i?0xffffbe80:0xdf64ebcf);c.drawCircle(x,y,dp(17),pen);
     pen.setColor(Color.BLACK);c.drawText((tian?Layout.tianNames:Layout.names)[i],x,y+dp(5),pen);
    }
   }
   public boolean onTouchEvent(MotionEvent e){
    int x=(int)e.getRawX(),y=(int)e.getRawY();
    if(e.getActionMasked()==MotionEvent.ACTION_DOWN){
     double best=dp(32);moving=-1;before=xy.clone();
     for(int j=0;j<xy.length/2;j++){
      double dist=Math.hypot(xy[2*j]-x,xy[2*j+1]-y);
      if(dist<best){moving=j;best=dist;}
     }
    }
    if(moving>=0){
     if(e.getActionMasked()==MotionEvent.ACTION_MOVE){xy[moving*2]=x;xy[moving*2+1]=y;}
     if(e.getActionMasked()==MotionEvent.ACTION_UP||e.getActionMasked()==MotionEvent.ACTION_CANCEL){
      if(!Layout.valid(xy,width,height)||e.getActionMasked()==MotionEvent.ACTION_CANCEL||(tian?xy[moving*2+1]>height-dp(52):xy[moving*2+1]<dp(52)))xy=before;
      moving=-1;
     }
     invalidate();
    }
    return true;
   }
  };
  layout.addView(layer);LinearLayout bar=new LinearLayout(this);
  bar.addView(button("拖动数字对准音区",()->{}));
  bar.addView(button("恢复预设",()->{xy=Layout.preset(width,height,tian);layer.invalidate();}));
  Button save=button("保存",()->{
   if(!Layout.valid(xy,width,height)||!valid())return;
   JSONArray a=new JSONArray();for(int n:xy)a.put(n);
   getSharedPreferences("pads",0).edit().putString(config(),a.toString()).apply();
   ready=true;menu();
  });
  save.setBackgroundColor(0xff207b73);bar.addView(save);
  bar.addView(button("取消",()->{restore();menu();}));
  layout.addView(bar,new FrameLayout.LayoutParams(-2,-2,(tian?Gravity.BOTTOM:Gravity.TOP)|Gravity.CENTER_HORIZONTAL));show(layout,true);
 }
 void begin(){
  if(running||dragging)return;
  if(!ready||!valid()){leave();return;}
  reason="";running=true;epoch++;
  clock.play(SystemClock.uptimeMillis(),clock.cursor==0?600:200);
  refresh();player.post(this::tick);player.post(this::next);
 }
 void tick(){
  if(!running)return;
  refresh();
  if(SystemClock.uptimeMillis()-checkpoint>4000)savePosition();
  player.postDelayed(this::tick,160);
 }
 void problem(String why){
  pause(why);
  Toast.makeText(this,why+"，进度已保留",Toast.LENGTH_SHORT).show();
 }
 void next(){
  if(!running||dragging)return;
  if(clock.done()){
   pause("");clock.seek(0);savePosition();refresh();return;
  }
  if(!unlocked()||game==null||rotation!=wm.getDefaultDisplay().getRotation()||
     !size().equals(width,height)||overlay==null||!overlay.isAttachedToWindow()||!overlay.isShown()){
   reason="窗口变化";leave();return;
  }
  String pkg=foreground();
  long now=SystemClock.uptimeMillis();
  if(pkg.isEmpty()){
   if(clock.unknown(now))player.postDelayed(this::next,80);
   else{reason="前台识别中断";leave();}
   return;
  }
  if(!game.equals(pkg)){reason="已切出游戏";leave();return;}
  clock.confirmed(now);
  long delay=clock.waitMs(now);
  if(delay>0){player.postDelayed(this::next,Math.min(250,delay));return;}
  final Transport.Frame frame=clock.frame(tian?Math.min(10,GestureDescription.getMaxStrokeCount()):1);
  int[] origin=new int[2];overlay.getLocationOnScreen(origin);
  Rect bounds=new Rect(origin[0],origin[1],origin[0]+overlay.getWidth(),origin[1]+overlay.getHeight());
  int id=epoch;
  Runnable timeout=()->{if(epoch==id)problem("系统触控未返回");};
  try{
   GestureDescription.Builder builder=new GestureDescription.Builder();
   for(int j=0;j<frame.notes.length;j++){
    int key=pads[frame.notes[j]];
    Point p=new Point(xy[key*2],xy[key*2+1]);
    if(bounds.contains(p.x,p.y)){problem("音区被悬浮窗遮挡");return;}
    Path path=new Path();path.moveTo(p.x,p.y);
    builder.addStroke(new GestureDescription.StrokeDescription(path,0,frame.holds[j]));
   }
   if(!valid()){reason="窗口变化";leave();return;}
   boolean accepted=dispatchGesture(builder.build(),new GestureResultCallback(){
    public void onCompleted(GestureDescription g){
     if(epoch!=id)return;
     player.removeCallbacks(timeout);clock.complete(frame);player.postDelayed(Play.this::next,24);
    }
    public void onCancelled(GestureDescription g){
     if(epoch==id)problem("系统取消了触控");
    }
   },h);
   if(accepted)player.postDelayed(timeout,1800);
   else problem("触控请求未被接受");
  }catch(RuntimeException e){problem("无法发送触控");}
 }
}
