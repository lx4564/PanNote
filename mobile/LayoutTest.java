package io.github.lx4564.pannote;
import java.util.Arrays;
class LayoutTest {
 public static void main(String[] args){
  int[] expected={1405,904,917,612,1161,612,1405,612,1649,612,1893,612,1161,321,1405,321,1649,321};
  if(!Arrays.equals(expected,Layout.preset(2800,1260)))throw new AssertionError();
  for(int[] screen:new int[][]{{2800,1260},{2400,1080},{1920,1080},{1280,720},{2160,1620}}){
   int w=screen[0],h=screen[1];int[] xy=Layout.preset(w,h);
   if(!Layout.valid(xy,w,h)||xy[1]<=xy[3]||xy[3]<=xy[13]||xy[2]>=xy[10])throw new AssertionError();
   xy[0]=xy[2];xy[1]=xy[3];if(Layout.valid(xy,w,h))throw new AssertionError();
   System.out.println("PASS "+w+"x"+h);
  }
 }
}
