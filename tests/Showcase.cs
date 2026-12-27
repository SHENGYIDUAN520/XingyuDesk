using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Xingyu {
    // Offline animation previews made entirely from synthetic WPF content.
    static class Showcase {
        static string Folder;
        static BitmapSource Render(FrameworkElement source,int w,int h){
            source.Measure(new Size(w,h));source.Arrange(new Rect(0,0,w,h));source.UpdateLayout();
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(source);bmp.Freeze();
            return bmp;
        }
        static BitmapSource Read(string filename){
            using(var fs=File.OpenRead(filename)){
                return new PngBitmapDecoder(fs,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
            }
        }
        static void Png(BitmapSource src,string name){
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(src));
            using(var fs=File.Create(Path.Combine(Folder,name+".png")))enc.Save(fs);
        }
        class GIF:IDisposable {
            int w,h; BinaryWriter output;
            List<Color> tones;
            byte[] cache=new byte[1<<24],last;
            readonly Dictionary<int,int> book=new Dictionary<int,int>(4096);
            readonly List<byte> stream=new List<byte>();
            int width,chunk,pending;
            public GIF(string file,IList<BitmapSource> frames){
                w=frames[0].PixelWidth;h=frames[0].PixelHeight;
                var sample=new DrawingVisual();
                using(var d=sample.RenderOpen()){
                    for(int n=0;n<6;n++)
                        d.DrawImage(frames[n*(frames.Count-1)/5],new Rect(w*(n%2),h*(n/2),w,h));
                }
                var atlas=new RenderTargetBitmap(w*2,h*3,96,96,PixelFormats.Pbgra32);atlas.Render(sample);
                tones=new BitmapPalette(atlas,255).Colors.ToList();
                tones.Insert(0,Colors.Black);
                // Train on exact rendered colors instead of leaving smooth glass gradients
                // at the fixed color precision of the initial WIC palette.
                var demo=new byte[w*2*h*3*4];atlas.CopyPixels(demo,w*8,0);
                for(int pass=0;pass<8;pass++){
                    var total=new int[256,4];
                    for(int j=(pass%4)*4;j<demo.Length;j+=16){
                        int k=Map(demo[j+2],demo[j+1],demo[j]);
                        total[k,0]+=demo[j+2];total[k,1]+=demo[j+1];total[k,2]+=demo[j];total[k,3]++;
                    }
                    for(int i=1;i<tones.Count;i++){
                        int n=total[i,3];if(n==0)continue;
                        tones[i]=Color.FromRgb((byte)((total[i,0]+n/2)/n),(byte)((total[i,1]+n/2)/n),(byte)((total[i,2]+n/2)/n));
                    }
                    Array.Clear(cache,0,cache.Length);
                }
                last=new byte[w*h];
                output=new BinaryWriter(File.Create(file));
                output.Write(Encoding.ASCII.GetBytes("GIF89a"));
                output.Write((ushort)w);output.Write((ushort)h);output.Write(new byte[]{247,0,0});
                for(int i=0;i<256;i++){
                    Color c=i<tones.Count?tones[i]:Colors.Black;
                    output.Write(c.R);output.Write(c.G);output.Write(c.B);
                }
                output.Write(new byte[]{0x21,0xff,11});output.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
                output.Write(new byte[]{3,1,0,0,0});
            }
            byte Map(byte r,byte g,byte b){
                int key=(r<<16)|(g<<8)|b;
                byte v=cache[key];if(v!=0)return v;
                int best=Int32.MaxValue,ind=1;
                for(int n=1;n<tones.Count;n++){
                    Color c=tones[n];
                    int dr=c.R-r,dg=c.G-g,db=c.B-b;
                    int score=dr*dr*3+dg*dg*4+db*db*2;
                    if(score<best){best=score;ind=n;if(score==0)break;}
                }
                return cache[key]=(byte)ind;
            }
            void Code(int value){
                chunk|=value<<pending;pending+=width;
                while(pending>=8){stream.Add((byte)(chunk&255));chunk>>=8;pending-=8;}
            }
            public void Frame(BitmapSource bmp,int delay){
                if(bmp.Format!=PixelFormats.Pbgra32&&bmp.Format!=PixelFormats.Bgra32)bmp=new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0);
                byte[] bytes=new byte[w*h*4],diff=new byte[w*h];bmp.CopyPixels(bytes,w*4,0);
                int l=w,r=-1,t=h,b=-1;
                for(int z=0;z<last.Length;z++){
                    int x=z%w,y=z/w;
                    int noise=((x*13+y*7+x*y*19+(x^y)*31)&7)-3;
                    if((x+y)%2==0)noise=-noise;
                    int rr=bytes[z*4+2],gg=bytes[z*4+1],bb=bytes[z*4];
                    byte wanted=Map((byte)Math.Min(255,Math.Max(0,rr+noise)),(byte)Math.Min(255,Math.Max(0,gg+noise)),(byte)Math.Min(255,Math.Max(0,bb+noise)));
                    if(wanted==last[z])continue;
                    last[z]=diff[z]=wanted;
                    if(l>x)l=x;if(r<x)r=x;if(t>y)t=y;if(b<y)b=y;
                }
                if(r<0)l=r=t=b=0;
                output.Write(new byte[]{33,249,4,5});output.Write((ushort)delay);
                output.Write(new byte[]{0,0,44});
                output.Write((ushort)l);output.Write((ushort)t);
                output.Write((ushort)(r-l+1));output.Write((ushort)(b-t+1));
                output.Write(new byte[]{0,8});
                stream.Clear();book.Clear();pending=chunk=0;width=9;
                int next=258,curr=-1;Code(256);
                for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){
                    int pixel=diff[y*w+x];if(curr<0){curr=pixel;continue;}
                    int code=(curr<<8)|pixel;
                    if(book.TryGetValue(code,out curr))continue;
                    Code(code>>8);
                    if(next==(1<<width)&&width<12)width++;
                    if(next<4096)book.Add(code,next++);
                    else{Code(256);book.Clear();next=258;width=9;}
                    curr=pixel;
                }
                Code(curr);if(next==(1<<width)&&width<12)width++;Code(257);
                if(pending>0)stream.Add((byte)chunk);
                var buf=stream.ToArray();
                for(int n=0;n<buf.Length;n+=255){
                    int count=Math.Min(255,buf.Length-n);
                    output.Write((byte)count);output.Write(buf,n,count);
                }
                output.Write((byte)0);
            }
            public void Dispose(){output.Write((byte)59);output.Dispose();}
        }
        static List<BitmapSource> Demos(){
            const int w=936,h=222,tw=294,th=186,frames=80;
            var sky=new Grid{Background=new SolidColorBrush(UI.Parse("#101B32"))};
            var slides=new List<EffectField>();var loops=new List<EffectField>();
            string[] titles={"冬日飞雪","樱花飘落   ×   萤火森林","极光幻彩   ×   星海幻梦"};
            string[] bottoms={"#416393","#5D3867","#215075"};
            string[] tops={"#14294F","#242042","#0A173E"};
            Fx[] modes={Fx.Snow,Fx.Petals|Fx.Fireflies,Fx.Aurora|Fx.Stars|Fx.Trail|Fx.Ripple|Fx.Burst};
            for(int i=0;i<3;i++){
                var p=new Prefs{Quality=2,Theme=3,Density=58,FxOpacity=96,FxMask=(int)modes[i],ParticleColor=new[]{"#B1EBFF","#FFB6D9","#80E6FF"}[i]};
                foreach(Fx key in new[]{Fx.Aurora,Fx.Snow,Fx.Fireflies,Fx.Petals,Fx.Stars})p.Strengths[key.ToString()]=91;
                var container=new Grid{Width=tw,Height=th,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(18+i*303,0,0,0)};
                var back=new Border{CornerRadius=new CornerRadius(17),Background=new LinearGradientBrush(UI.Parse(tops[i]),UI.Parse(bottoms[i]),35)};
                container.Children.Add(back);
                var a=new EffectField(p,true,1+i);var b=new EffectField(p,true,1+i);
                slides.Add(a);loops.Add(b);
                container.Children.Add(a);container.Children.Add(b);
                container.Children.Add(new Border{Background=new LinearGradientBrush(UI.Parse("#000D163B"),UI.Parse("#B10A1537"),90),CornerRadius=new CornerRadius(0,0,17,17),Height=89,VerticalAlignment=VerticalAlignment.Bottom});
                var caption=new TextBlock{Text=titles[i],Foreground=Brushes.White,FontFamily=UI.Han,FontSize=15,FontWeight=FontWeights.DemiBold,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(19,0,0,17)};
                container.Children.Add(caption);
                container.Children.Add(new Border{CornerRadius=new CornerRadius(17),BorderBrush=new SolidColorBrush(UI.Parse("#434CB9FF")),BorderThickness=new Thickness(1)});
                sky.Children.Add(container);
            }
            var imgs=new List<BitmapSource>();
            for(int n=0;n<frames;n++){
                double t=n*.05;
                double fade=Math.Min(1,Math.Max(0,(n-66)/14d));fade=fade*fade*(3-2*fade);
                for(int i=0;i<3;i++){
                    var a=slides[i];var b=loops[i];
                    a.Opacity=1-fade;b.Opacity=fade;
                    if(n>=13&&n<43&&i==2){
                        double k=(n-13)/29d;
                        a.Pointer(new Point(44+k*194,98-35*Math.Sin(k*3.9)),n==31);
                    }
                    a.Step(.05);a.Still(t+.3);b.Still(t+.3-frames*.05);
                }
                imgs.Add(Render(sky,w,h));
            }
            return imgs;
        }
        static void Save(string name,List<BitmapSource> frames,int step){
            string path=Path.Combine(Folder,name+".gif");
            using(var g=new GIF(path,frames)){
                foreach(var f in frames)g.Frame(f,step);
            }
            using(var fs=File.OpenRead(path)){
                var decoder=new GifBitmapDecoder(fs,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(decoder.Frames.Count!=frames.Count)throw new Exception("Frame count mismatch.");
                int w=frames[0].PixelWidth,h=frames[0].PixelHeight,index=0;
                var rendered=new byte[w*h*4];long colorError=0;
                foreach(var img in decoder.Frames){
                    var meta=(BitmapMetadata)img.Metadata;
                    int x=Convert.ToInt32(meta.GetQuery("/imgdesc/Left")),y=Convert.ToInt32(meta.GetQuery("/imgdesc/Top"));
                    int fw=img.PixelWidth,fh=img.PixelHeight;
                    var pixels=new byte[fw*fh*4];
                    new FormatConvertedBitmap(img,PixelFormats.Bgra32,null,0).CopyPixels(pixels,fw*4,0);
                    for(int v=0;v<fh;v++)for(int u=0;u<fw;u++){
                        int j=4*(v*fw+u);if(pixels[j+3]==0)continue;
                        int k=4*((v+y)*w+x+u);for(int ch=0;ch<4;ch++)rendered[k+ch]=pixels[j+ch];
                    }
                    if(index==frames.Count/2)Png(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,rendered,w*4),name+"-check");
                    var raw=new byte[w*h*4];
                    new FormatConvertedBitmap(frames[index],PixelFormats.Bgra32,null,0).CopyPixels(raw,w*4,0);
                    for(int z=0;z<w*h*4;z++)if(z%4!=3)colorError+=Math.Abs(raw[z]-rendered[z]);
                    index++;
                }
                double mae=(double)colorError/(w*h*3*frames.Count);
                Console.WriteLine("{0} frames={1}, bytes={2}, color MAE={3:0.00}",name,frames.Count,fs.Length,mae);
                if(mae>6)throw new Exception("Color error out of range");
            }
        }
        internal static void Export(string previewPath){
            Folder=previewPath;
            var frames=Enumerable.Range(0,66).Select(i=>Read(Path.Combine(Folder,"frames","frame-"+i.ToString("000")+".png"))).ToList();
            Save("dock",frames,4);
            Save("scenes",Demos(),5);
        }
    }
}
