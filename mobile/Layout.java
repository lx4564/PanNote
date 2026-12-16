package io.github.lx4564.pannote;

// Ordered by pitch, independent of the visual row order.
final class Layout {
 static final String[] names={"低6","3","4","5","6","7","高1","高2","高3"};
 static final int[] x={1405,917,1161,1405,1649,1893,1161,1405,1649};
 static final int[] y={904,612,612,612,612,612,321,321,321};
 static int[] preset(int w,int h){
  int[] p=new int[18];
  double scale=Math.min(w/1800.0,h/1260.0);
  for(int i=0;i<9;i++){
   p[2*i]=(int)Math.round(w*.5+(x[i]-1400)*scale);
   p[2*i+1]=(int)Math.round(h*.5+(y[i]-630)*scale);
  }
  return p;
 }
 static boolean valid(int[] xy,int w,int h){
  if(xy.length!=18)return false;
  for(int i=0;i<18;i+=2){
   if(xy[i]<5||xy[i]>=w-5||xy[i+1]<5||xy[i+1]>=h-5)return false;
   for(int j=0;j<i;j+=2)if(Math.hypot(xy[i]-xy[j],xy[i+1]-xy[j+1])<22)return false;
  }
  return true;
 }
}
