package io.github.lx4564.pannote;

// Ordered by pitch, independent of the visual row order.
final class Layout {
 static final String[] names={"低6","3","4","5","6","7","高1","高2","高3"};
 static final String[] tianNames={"低5","低6","低7","1","2","3","4","5","6","7","高1","高2","高3","高4","高5"};
 static final int[] grid={10,11,12,13,14,3,4,5,6,7,8,9,0,1,2};
 static final int[] x={1405,917,1161,1405,1649,1893,1161,1405,1649};
 static final int[] y={904,612,612,612,612,612,321,321,321};
 static int[] preset(int w,int h){return preset(w,h,false);}
 static int[] preset(int w,int h,boolean tian){
  if(tian){
   int[] points=new int[30];
   double dx=Math.min(w*.09,h*.16);
   for(int i=0;i<grid.length;i++){
    int index=2*grid[i];
    points[index]=(int)Math.round(w*.5+(i%5-2)*dx);
    points[index+1]=(int)Math.round(h*(.14+i/5*.19));
   }
   return points;
  }
  int[] p=new int[18];
  double scale=Math.min(w/1800.0,h/1260.0);
  for(int i=0;i<9;i++){
   p[2*i]=(int)Math.round(w*.5+(x[i]-1400)*scale);
   p[2*i+1]=(int)Math.round(h*.5+(y[i]-630)*scale);
  }
  return p;
 }
 static boolean valid(int[] xy,int w,int h){
  if(xy==null||(xy.length!=18&&xy.length!=30))return false;
  for(int i=0;i<xy.length;i+=2){
   if(xy[i]<5||xy[i]>=w-5||xy[i+1]<5||xy[i+1]>=h-5)return false;
   for(int j=0;j<i;j+=2)if(Math.hypot(xy[i]-xy[j],xy[i+1]-xy[j+1])<22)return false;
  }
  return true;
 }
}
