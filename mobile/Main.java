package io.github.lx4564.pannote;
import android.app.*;
import android.content.*;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.io.*;
import org.json.*;

public class Main extends Activity {
 WebView web;
 ValueCallback<Uri[]> selected;
 byte[] export;
 void tip(String s){Toast.makeText(this,s,Toast.LENGTH_LONG).show();}
 public void onCreate(Bundle b){
  super.onCreate(b);
  web=new WebView(this);
  web.setBackgroundColor(0xff10121d);
  web.setOnApplyWindowInsetsListener((v,in)->{
   v.setPadding(in.getSystemWindowInsetLeft(),in.getSystemWindowInsetTop(),in.getSystemWindowInsetRight(),in.getSystemWindowInsetBottom());return in;
  });
  setContentView(web);
  WebSettings w=web.getSettings();
  w.setJavaScriptEnabled(true);w.setDomStorageEnabled(true);
  w.setAllowFileAccess(false);w.setAllowContentAccess(false);w.setBlockNetworkLoads(true);
  web.setWebViewClient(new WebViewClient(){
   public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest r){return true;}
  });
  web.setWebChromeClient(new WebChromeClient(){
   public boolean onShowFileChooser(WebView v,ValueCallback<Uri[]> cb,FileChooserParams p){
    if(selected!=null)selected.onReceiveValue(null);
    selected=cb;pick(new Intent(Intent.ACTION_OPEN_DOCUMENT),10);return true;
   }
  });
  web.addJavascriptInterface(new Bridge(),"Phone");
  try(InputStream in=getAssets().open("index.html")){
   ByteArrayOutputStream data=new ByteArrayOutputStream();byte[] buf=new byte[8192];int n;
   while((n=in.read(buf))>0)data.write(buf,0,n);
   web.loadDataWithBaseURL("https://pannote.invalid/",data.toString("UTF-8"),"text/html","UTF-8",null);
  }catch(Exception e){tip("界面加载失败");}
 }
 void pick(Intent i,int code){
  try{startActivityForResult(i.addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"),code);}
  catch(Exception e){tip("没有可用的文件管理器");if(selected!=null){selected.onReceiveValue(null);selected=null;}}
 }
 protected void onActivityResult(int code,int result,Intent data){
  super.onActivityResult(code,result,data);
  Uri u=result==RESULT_OK&&data!=null?data.getData():null;
  if(u!=null&&!"content".equals(u.getScheme()))u=null;
  if(code==10&&selected!=null){selected.onReceiveValue(u==null?null:new Uri[]{u});selected=null;}
  if(code==11){
   if(export!=null&&u!=null)try(OutputStream out=getContentResolver().openOutputStream(u,"wt")){
    out.write(export);tip("已导出");
   }catch(Exception e){tip("导出失败");}
   export=null;
  }
 }
 public class Bridge{
  @JavascriptInterface public String panelStatus(){return Play.status;}
  @JavascriptInterface public void changeInstrument(){
   runOnUiThread(()->{if(Play.instance!=null)Play.instance.stop();else Play.forget(Main.this);});
  }
  @JavascriptInterface public void closePanel(){
   runOnUiThread(()->{
    if(Play.instance!=null)Play.instance.stop();
    else Play.forget(Main.this);
    tip("已关闭游戏悬浮窗");
   });
  }
  @JavascriptInterface public void mapForge(boolean tian){
   String instrument=tian?"tiandian-fifteen-v1":"handpan-nine-v1";
   Uri uri=Uri.parse("https://www.mapforge.top/scores?instrument="+instrument+"&sort=newest");
   runOnUiThread(()->{try{startActivity(new Intent(Intent.ACTION_VIEW,uri));}catch(Exception e){tip("请安装浏览器");}});
  }
  @JavascriptInterface public void search(String q){
   runOnUiThread(()->{try{startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse("https://rocomusic.cn/library?q="+Uri.encode(q))));}catch(Exception e){tip("请安装浏览器");}});
  }
  @JavascriptInterface public void exportFile(String name,String base){
   if(base.length()>2000000)return;
   runOnUiThread(()->{export=android.util.Base64.decode(base,0);pick(new Intent(Intent.ACTION_CREATE_DOCUMENT).putExtra(Intent.EXTRA_TITLE,name),11);});
  }
  @JavascriptInterface public void prepare(String text,int position){
   runOnUiThread(()->{
    if(Play.instance==null){
     new AlertDialog.Builder(Main.this).setTitle("启用乐器演奏").setMessage("该可选功能需要无障碍服务，具备查看窗口和执行手势的权限。PanNote 只核对前台应用并在校准位置触控，不读取文字。请确认游戏规则允许。启用后返回，再点一次游戏演奏。")
      .setNegativeButton("取消",null).setPositiveButton("系统设置",(d,i)->startActivity(new Intent(android.provider.Settings.ACTION_ACCESSIBILITY_SETTINGS))).show();return;
    }
    try{
     Play.instance.arm(new JSONArray(text),position);
     tip("悬浮窗已开启。切回横屏游戏即可显示。");
    }catch(Exception e){tip("曲谱格式或长度有误");}
   });
  }
 }
 protected void onResume(){super.onResume();if(Play.instance!=null)Play.instance.leave();}
 protected void onDestroy(){web.destroy();super.onDestroy();}
}
