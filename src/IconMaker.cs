#if BUILD_ICON
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Build-time icon resource, generated at each size without external assets.
internal static class IconMaker
{
    static void Main(string[] args)
    {
        int[] sizes={16,24,32,48,64,128,256};
        using(var file=new BinaryWriter(File.Create(args[0]))) {
            file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int size in sizes) {
                using(var bmp=new Bitmap(size,size))
                using(var g=Graphics.FromImage(bmp))
                using(var png=new MemoryStream())
                using(var ink=new SolidBrush(Color.FromArgb(25,46,58)))
                using(var mint=new SolidBrush(Color.FromArgb(123,235,202)))
                using(var coral=new SolidBrush(Color.FromArgb(255,184,123))) {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.ScaleTransform(size/128f,size/128f);
                    g.FillEllipse(ink,1,1,126,126);
                    g.FillEllipse(coral,44,44,40,40);
                    for(int k=0;k<8;k++) {
                        double a=k*Math.PI/4;
                        g.FillEllipse(mint,53+(float)Math.Cos(a)*42,53+(float)Math.Sin(a)*42,22,22);
                    }
                    bmp.Save(png,ImageFormat.Png);
                    file.Write((byte)size); file.Write((byte)size); file.Write((short)0);
                    file.Write((short)1); file.Write((short)32);
                    file.Write((int)png.Length); file.Write(offset);
                    long cursor=file.BaseStream.Position;
                    file.BaseStream.Position=offset; file.Write(png.ToArray());
                    offset+=(int)png.Length; file.BaseStream.Position=cursor;
                }
            }
        }
    }
}
#endif
