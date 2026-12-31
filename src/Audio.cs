using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace PanNote
{
    // Media Foundation source reader. Reserved methods retain the native COM slot order.
    internal static class Audio
    {
        [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Reader {
            void GetSelection(); void SetSelection(int stream,int selected); void NativeType();
            void CurrentType(int stream,out Media media);
            void SetType(int stream,IntPtr reserved,Media media);
            void SetPosition();
            void Read(int stream,int flags,out int actual,out int result,out long time,out Sample sample);
        }
        [ComImport,Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Media {
            void A0();void A1();void A2();void A3();
            void GetInt(ref Guid key,out int value);
            void A5();void A6();void A7();void A8();void A9();void A10();void A11();void A12();void A13();
            void A14();void A15();void A16();void A17();void SetInt(ref Guid key,int value);void A19();void A20();
            void SetGuid(ref Guid key,ref Guid value);
        }
        [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Sample {
            void A0();void A1();void A2();void A3();void A4();void A5();void A6();void A7();void A8();void A9();
            void A10();void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();void A19();
            void A20();void A21();void A22();void A23();void A24();void A25();void A26();void A27();void A28();void A29();
            void S0();void S1();void S2();void S3();void S4();void S5();void S6();void S7();
            void Contiguous(out Buffer buf);
        }
        [ComImport,Guid("045fa593-8799-42b8-bc8d-8968c6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Buffer { void Lock(out IntPtr data,out int max,out int size); void Unlock(); }

        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFStartup(int version,int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFCreateMediaType(out Media media);
        [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
        static extern void MFCreateSourceReaderFromURL(string file,IntPtr attrs,out Reader reader);
        static void Release(object o) { if(o!=null) Marshal.ReleaseComObject(o); }
        public static float[] Decode(string file)
        {
            const int firstAudio=-3;
            Guid major=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), audio=new Guid("73647561-0000-0010-8000-00aa00389b71");
            Guid subtype=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), pcm=new Guid("00000001-0000-0010-8000-00aa00389b71");
            Guid channels=new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), rate=new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
            Guid bits=new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
            Reader reader=null; Media request=null,current=null;
            MFStartup(0x20070,0);
            try {
                MFCreateSourceReaderFromURL(Path.GetFullPath(file),IntPtr.Zero,out reader);
                reader.SetSelection(-2,0); reader.SetSelection(firstAudio,1);
                MFCreateMediaType(out request);
                request.SetGuid(ref major,ref audio); request.SetGuid(ref subtype,ref pcm);
                request.SetInt(ref bits,16);
                reader.SetType(firstAudio,IntPtr.Zero,request);
                reader.CurrentType(firstAudio,out current);
                int hz,count,depth;
                current.GetInt(ref channels,out count); current.GetInt(ref rate,out hz); current.GetInt(ref bits,out depth);
                if(hz<8000 || hz>192000 || count<1 || count>8 || depth!=16)
                    throw new InvalidDataException("请转换为 16 位 PCM WAV 后再试。");
                var mono=new List<float>(); int phase=0, samples=0; double sum=0;
                short[] block=new short[0];
                for(int n=0;n<500000;n++) {
                    Sample s; int stream,flags; long time;
                    reader.Read(firstAudio,0,out stream,out flags,out time,out s);
                    try {
                        if((flags&0x21)!=0) throw new IOException("音轨格式中途改变或解码失败。");
                        if(s!=null) {
                            Buffer buf; s.Contiguous(out buf);
                            try {
                                IntPtr ptr; int cap,len; buf.Lock(out ptr,out cap,out len);
                                try {
                                    if(len<0 || len>16777216 || len%(2*count)!=0) throw new InvalidDataException("音频缓冲区异常。");
                                    if(block.Length<len/2) block=new short[len/2];
                                    Marshal.Copy(ptr,block,0,len/2);
                                    for(int i=0;i<len/2;i+=count) {
                                        for(int j=0;j<count;j++) sum+=block[i+j];
                                        samples+=count; phase+=8000;
                                        if(phase>=hz) {
                                            mono.Add((float)(sum/(samples*32768.0)));
                                            samples=0; sum=0; phase-=hz;
                                        }
                                    }
                                } finally { buf.Unlock(); }
                            } finally { Release(buf); }
                        }
                        if(mono.Count>4800000) throw new IOException("音频最多支持十分钟。");
                        if((flags&2)!=0) return mono.ToArray();
                    } finally { Release(s); }
                }
                throw new IOException("解码超时，请先裁剪音频。");
            } catch(COMException ex) { throw new IOException("系统无法解码该文件，请尝试 16 位 WAV 或 MP3。错误 "+ex.ErrorCode.ToString("X"),ex); }
            finally { Release(current); Release(request); Release(reader); MFShutdown(); }
        }
    }

    // Track a prominent pitch over 80 ms Hann windows, with 20 ms hops.
    internal static class Melody
    {
        const int N=1024, Low=43, High=88, Hop=160;
        static void Spectrum(double[] re,double[] im) {
            for(int i=1,j=0;i<N;i++) {
                int bit=N>>1;
                while((j&bit)!=0) { j^=bit; bit>>=1; }
                j^=bit;
                if(i<j) { double t=re[i]; re[i]=re[j]; re[j]=t; }
            }
            for(int len=2;len<=N;len*=2) {
                double c=Math.Cos(2*Math.PI/len),s=Math.Sin(2*Math.PI/len);
                for(int i=0;i<N;i+=len) {
                    double a=1,b=0;
                    for(int j=i;j<i+len/2;j++) {
                        int k=j+len/2;
                        double x=a*re[k]-b*im[k],y=a*im[k]+b*re[k];
                        re[k]=re[j]-x; im[k]=im[j]-y; re[j]+=x; im[j]+=y;
                        double na=a*c-b*s; b=a*s+b*c; a=na;
                    }
                }
            }
            for(int i=0;i<N/2;i++) re[i]=Math.Sqrt(re[i]*re[i]+im[i]*im[i]);
        }
        static double Bin(double[] spectrum,double bin) {
            int i=(int)bin;
            return i>=N/2-1 ? 0 : spectrum[i]+(spectrum[i+1]-spectrum[i])*(bin-i);
        }
        public static Song Extract(float[] x,string title,Instrument profile=null) {
            double[] re=new double[N],im=new double[N],window=new double[640];
            for(int i=0;i<640;i++) window[i]=.5-.5*Math.Cos(2*Math.PI*i/639);
            double peak=0;
            foreach(float sample in x) peak=Math.Max(peak,Math.Abs(sample));
            int[] frames=new int[x.Length/Hop];
            double[] energies=new double[frames.Length];
            for(int f=0;f<frames.Length;f++) {
                Array.Clear(re,0,N); Array.Clear(im,0,N);
                double power=0;
                for(int i=0;i<640;i++) {
                    int idx=f*Hop+i-320;
                    if(idx<0 || idx>=x.Length) continue;
                    re[i]=x[idx]*window[i]; power+=re[i]*re[i];
                }
                energies[f]=power;
                if(power<Math.Max(1e-9,peak*peak*.045)) continue;
                Spectrum(re,im);
                double best=0;
                for(int p=Low;p<=High;p++) {
                    double bin=440*Math.Pow(2,(p-69)/12.0)*N/8000.0;
                    double fundamental=Bin(re,bin);
                    double score=(fundamental+.43*Bin(re,2*bin)+.26*Bin(re,3*bin)+.15*Bin(re,4*bin))
                        *Math.Min(1,bin/24);
                    if(score>best && fundamental>Math.Sqrt(power)*1.6) { frames[f]=p; best=score; }
                }
            }
            var stable=(int[])frames.Clone();
            for(int i=2;i<frames.Length-2;i++) {
                var group=frames.Skip(i-2).Take(5).GroupBy(v=>v).OrderByDescending(g=>g.Count()).First();
                stable[i]=group.Count()>=3 ? group.Key : stable[i-1];
            }
            var notes=new List<Hit>();
            for(int i=0;i<stable.Length;) {
                int j=i+1;
                while(j<stable.Length && stable[j]==stable[i]) j++;
                if(stable[i]!=0 && j-i>=4) {
                    int last=i;
                    notes.Add(new Hit(i*20,stable[i],(j-i)*20));
                    for(int k=i+7;k<j-3;k++) {
                        if(k-last>=7 && energies[k]>energies[k-2]*5 && energies[k-1]>energies[k-2]*1.5) {
                            notes[notes.Count-1].Length=(k-last)*20;
                            notes.Add(new Hit(k*20,stable[i],(j-k)*20)); last=k;
                        }
                    }
                }
                i=j;
            }
            if(notes.Count==0) throw new InvalidDataException("没有检测到稳定旋律，请尝试清晰的人声或单乐器音频。");
            int start=notes[0].Time;
            return Midi.Map(notes.Select(h=>new Hit(h.Time-start,h.Pad,h.Length)).ToList(),new Song(title,"本地音频 · 估算主旋律","",profile));
        }
    }
}
