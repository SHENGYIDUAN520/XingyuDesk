using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Xingyu {
    // Test only. Read our own unpresented render target. No screen or window capture.
    sealed partial class GpuCanvas {
        [StructLayout(LayoutKind.Sequential)]
        struct TextureDesc{
            public uint Width,Height,MipLevels,ArraySize,Format,SampleCount,SampleQuality,Usage,Bind,CpuAccess,Misc;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Mapped{public IntPtr Pixels;public uint Row,Depth;}
        delegate void DeviceOf(IntPtr child,out IntPtr device);
        delegate int CreateTexture(IntPtr device,ref TextureDesc info,IntPtr initial,out IntPtr output);
        delegate void CopyTexture(IntPtr ctx,IntPtr to,IntPtr from);
        delegate int MapBuffer(IntPtr ctx,IntPtr texture,uint index,uint mode,uint flags,out Mapped info);
        delegate void UnmapBuffer(IntPtr ctx,IntPtr texture,uint index);
        [StructLayout(LayoutKind.Sequential)]
        struct Region{public uint Left,Top,Front,Right,Bottom,Back;}
        delegate void CopyRegion(IntPtr ctx,IntPtr to,uint sub,uint x,uint y,uint z,IntPtr from,uint index,ref Region region);
        // Exercise the 240 Hz render budget without inventing a 240 Hz display.
        // Map a single pixel of OUR render target after each draw. The synchronous
        // round trip accounts for GPU completion, without Present or a screen grab.
        internal static void Offscreen240(){
            const int width=1920,height=1080;
            var window=new Window{Width=32,Height=32,WindowStyle=WindowStyle.None,AllowsTransparency=true,
                ShowInTaskbar=false,ShowActivated=false,Background=Brushes.Transparent};
            try{
                var hwnd=new WindowInteropHelper(window).EnsureHandle();
                var p=new Prefs{Quality=4,Speed=55,FxOpacity=100,Density=100,FxMask=(int)Atmosphere.World};
                var batch=new SceneBatch(width,height,0);
                batch.Configure(new SceneOptions(p),100);
                using(var gpu=new GpuCanvas(hwnd,width,height,width,height,batch.Values)){
                    gpu.TimedDraws(batch);
                }
            }finally{window.Close();}
        }
        void TimedDraws(SceneBatch batch){
            const int rate=240,frames=rate*5;
            var times=new double[frames];
            var id=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            IntPtr source=IntPtr.Zero,device=IntPtr.Zero,staging=IntPtr.Zero;
            try{
                Check(Method<BufferGet>(swap,9)(swap,0,ref id,out source));
                Method<DeviceOf>(source,3)(source,out device);
                var desc=new TextureDesc{Width=1,Height=1,MipLevels=1,ArraySize=1,Format=87,SampleCount=1,Usage=3,CpuAccess=0x20000};
                Check(Method<CreateTexture>(device,5)(device,ref desc,IntPtr.Zero,out staging));
                var copy=Method<CopyRegion>(context,46);
                var map=Method<MapBuffer>(context,14);
                var unmap=Method<UnmapBuffer>(context,15);
                var region=new Region{Right=1,Bottom=1,Back=1};
                int late=0,over=0;
                using(var quit=new ManualResetEvent(false))
                using(var delay=new SceneDeadline(quit)){
                    var clock=Stopwatch.StartNew();
                    double due=0;
                    for(int i=-rate/2;i<frames;i++){
                        if(i==0){clock.Restart();due=0;}
                        delay.Delay(due-clock.Elapsed.TotalSeconds);
                        double start=clock.Elapsed.TotalSeconds;
                        batch.Point(960+740*Math.Cos(7*start),540+420*Math.Sin(12*start),i%36==0);
                        Render(batch.Advance(1d/rate));
                        copy(context,staging,0,0,0,0,source,0,ref region);
                        Mapped data;
                        Check(map(context,staging,0,1,0,out data));
                        unmap(context,staging,0);
                        double end=clock.Elapsed.TotalSeconds;
                        due+=1d/rate;
                        if(i>=0){
                            times[i]=(end-start)*1000;
                            if(end>due)late++;
                            if(end-start>1d/rate)over++;
                        }
                        // Never catch up by queuing a burst of missed renders.
                        if(end>due)due=end;
                    }
                    double elapsed=clock.Elapsed.TotalSeconds;
                    Array.Sort(times);
                    Console.WriteLine("Offscreen 1920x1080 240Hz budget, 12 layers + simulated mouse: frames={0} completed/s={1:0.00} draw+readback ms median={2:0.00} p95={3:0.00} p99={4:0.00} over-budget={5} missed-deadline={6} (no display presentation)",
                        frames,(frames-1)/elapsed,times[frames/2],times[frames*95/100],times[frames*99/100],over,late);
                }
            }finally{
                if(staging!=IntPtr.Zero)Marshal.Release(staging);
                if(device!=IntPtr.Zero)Marshal.Release(device);
                if(source!=IntPtr.Zero)Marshal.Release(source);
            }
        }
        const int TestWidth=576,TestHeight=320;
        int InspectPixels(int count,out int painted){
            IntPtr source=IntPtr.Zero,device=IntPtr.Zero,staging=IntPtr.Zero;
            var id=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            painted=0;
            try{
                Render(count);
                Check(Method<BufferGet>(swap,9)(swap,0,ref id,out source));
                Method<DeviceOf>(source,3)(source,out device);
                var desc=new TextureDesc{Width=TestWidth,Height=TestHeight,MipLevels=1,ArraySize=1,Format=87,SampleCount=1,Usage=3,CpuAccess=0x20000};
                Check(Method<CreateTexture>(device,5)(device,ref desc,IntPtr.Zero,out staging));
                Method<CopyTexture>(context,47)(context,staging,source);
                Mapped memory;
                Check(Method<MapBuffer>(context,14)(context,staging,0,1,0,out memory));
                try{
                    var pixels=new byte[TestWidth*4];
                    int hash=17;
                    for(int y=0;y<TestHeight;y++){
                        Marshal.Copy(IntPtr.Add(memory.Pixels,(int)memory.Row*y),pixels,0,pixels.Length);
                        for(int i=0;i<pixels.Length;i+=4){
                            int a=pixels[i+3];
                            if(a>0)painted++;
                            if(pixels[i]>a+1||pixels[i+1]>a+1||pixels[i+2]>a+1)throw new Exception("Alpha is not premultiplied.");
                            hash=unchecked(hash*31+a);
                        }
                    }
                    return hash;
                }finally{Method<UnmapBuffer>(context,15)(context,staging,0);}
            }finally{
                if(staging!=IntPtr.Zero)Marshal.Release(staging);
                if(device!=IntPtr.Zero)Marshal.Release(device);
                if(source!=IntPtr.Zero)Marshal.Release(source);
            }
        }
        internal static void CheckPixels(){
            var window=new Window{Width=TestWidth,Height=TestHeight,WindowStyle=WindowStyle.None,AllowsTransparency=true,
                ShowInTaskbar=false,ShowActivated=false,Background=Brushes.Transparent};
            try{
                var hwnd=new WindowInteropHelper(window).EnsureHandle();
                var batch=new SceneBatch(TestWidth,TestHeight,0);
                using(var gpu=new GpuCanvas(hwnd,TestWidth,TestHeight,TestWidth,TestHeight,batch.Values)){
                    if(!gpu.Ready.WaitOne(1500))throw new Exception("Swap chain unavailable.");
                    int checks=0;
                    foreach(Fx key in Enum.GetValues(typeof(Fx))){
                        if((key&Atmosphere.World)==0)continue;
                        var p=new Prefs{Quality=4,Speed=55,FxOpacity=100,Density=96,FxMask=(int)key};
                        batch.Configure(new SceneOptions(p),100);
                        batch.Forget();batch.Point(208,116,false);batch.Point(220,119,true);
                        int a,b;
                        int first=gpu.InspectPixels(batch.Advance(.034),out a);
                        int second=gpu.InspectPixels(batch.Advance(.12),out b);
                        if(a==0||b==0||first==second)throw new Exception("Empty or static GPU layer "+key+" "+a+"/"+b);
                        p.Strengths[key.ToString()]=0;
                        batch.Configure(new SceneOptions(p),100);
                        gpu.InspectPixels(batch.Advance(.11),out a);
                        if(a!=0)throw new Exception("GPU layer did not clear "+key);
                        checks++;
                    }
                    Console.WriteLine("DXGI readback: "+checks+" animated layers, zero-strength clear, premultiplied alpha OK");
                }
            }finally{window.Close();}
        }
    }
}
