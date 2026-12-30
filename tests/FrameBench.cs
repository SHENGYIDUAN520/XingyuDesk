using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Threading;
namespace Xingyu {
    sealed partial class SceneWorker {
        internal readonly List<long> Samples=new List<long>(4096);
        internal GpuCanvas.Statistics FirstStats,LastStats;
        internal bool Recording,HaveStats;
        internal bool Finished{get{lock(sync)return completed;}}
        partial void Presented(long time,GpuCanvas canvas){
            lock(Samples){
                if(!Recording)return;
                Samples.Add(time);
                GpuCanvas.Statistics s;
                if(Samples.Count%16!=1||!canvas.TryStatistics(out s))return;
                if(!HaveStats){FirstStats=s;HaveStats=true;}
                LastStats=s;
            }
        }
    }
    sealed partial class DesktopLayer {
        internal SceneWorker Engine {get{return worker;}}
    }
    sealed partial class EffectField {
        public List<long> Presents=new List<long>();
        partial void FramePainted(){Presents.Add(Stopwatch.GetTimestamp());}
    }
    class FrameBench {
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Displays.PointI pt);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        static int cases;
        static void PreviewRate(Prefs p,Fx mask){
            p.FxMask=(int)mask;p.FxOpacity=82;p.Quality=EffectField.HighRefresh;UI.ApplyLook(p);
            var field=new EffectField(p,true,0);
            var holder=new Window{Height=204,Width=864,ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
                ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Opacity=.025,Background=Brushes.Transparent,
                IsHitTestVisible=false,Content=UI.Layers(new SceneArt(0),field)};
            var handle=new WindowInteropHelper(holder).EnsureHandle();
            Displays.SetWindowLong(handle,-20,(Displays.GetWindowLong(handle,-20)|DesktopLayer.StyleMask)&~0x40000);
            var pulse=new FramePacer();
            try{
                holder.Show();
                Displays.SetWindowPos(handle,new IntPtr(1),0,0,0,0,0x13);
                int hz=Motion.RateFor(holder);
                pulse.Tick+=field.Step;
                pulse.Start(hz,true);Pump(600);field.Presents.Clear();
                var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;
                var clock=Stopwatch.StartNew();Pump(2800);
                pulse.Stop();double t=clock.Elapsed.TotalSeconds;
                double load=(process.TotalProcessorTime-cpu).TotalSeconds*100/t/Environment.ProcessorCount;
                Console.WriteLine("WPF preview target={0} paint-Hz={1:0.00} CPU={2:0.00}% mask={3}",hz,field.Presents.Count/t,load,mask);
                if(field.Presents.Count==0)throw new Exception("No preview frames");
            }finally{pulse.Stop();holder.Close();}
        }
        static void Pump(int ms){
            var timer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(ms)};
            var frame=new DispatcherFrame();
            timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static void Hardware(DesktopLayer layer,Prefs p,Fx mask,bool desktop,int ms,int cap=240,int density=100){
            p.FxMask=(int)mask;p.Density=100;p.FxOpacity=3;p.Quality=EffectField.HighRefresh;
            UI.ApplyLook(p);
            Exception failure=null;
            layer.Accelerate(new SceneOptions(p),desktop,(long)layer.Bounds.Width*layer.Bounds.Height,
                error=>failure=error,cap,density);
            var engine=layer.Engine;
            Pump(900);
            if(failure!=null)throw failure;
            if(!engine.Initialized)throw new InvalidOperationException("GPU initialization timeout");
            var proc=Process.GetCurrentProcess();
            var cpu=proc.TotalProcessorTime;
            var time=Stopwatch.StartNew();
            lock(engine.Samples){engine.HaveStats=false;engine.Samples.Clear();engine.Recording=true;}
            Pump(ms);
            lock(engine.Samples){engine.Recording=false;}
            double seconds=time.Elapsed.TotalSeconds;
            if(failure!=null)throw failure;
            var stamps=engine.Samples;
            if(stamps.Count<10)throw new InvalidOperationException("Not enough hardware samples.");
            var intervals=new List<double>();
            for(int i=1;i<stamps.Count;i++)intervals.Add((stamps[i]-stamps[i-1])*1000.0/Stopwatch.Frequency);
            intervals.Sort();
            double load=(proc.TotalProcessorTime-cpu).TotalSeconds*100/seconds/Environment.ProcessorCount;
            double rate=(stamps.Count-1)*1000/intervals.Sum();
            if(cap<240&&(engine.Target>cap||engine.Density>density||rate>cap*1.15||rate<cap*.80))throw new InvalidOperationException("Smart budget not honored: "+cap+" got "+rate);
            var a=engine.FirstStats;var b=engine.LastStats;
            string sync=b.SyncTime<=a.SyncTime?"unavailable":((b.Presents-a.Presents)*(double)Stopwatch.Frequency/(b.SyncTime-a.SyncTime)).ToString("F2");
            Console.WriteLine("GPU {0}x{1} desktop={2} target={3} density={4} frames={5} submit-Hz={6:0.00} DXGI-Hz={7} median={8:0.00} p95={9:0.00} p99={10:0.00} cpu={11:0.00}% WS={12:0.0}MiB layers={13}",
                engine.Width,engine.Height,desktop,engine.Target,engine.Density,stamps.Count,rate,sync,
                intervals[intervals.Count/2],intervals[intervals.Count*95/100],intervals[intervals.Count*99/100],load,proc.WorkingSet64/1048576d,mask);
        }
        static void Measure(DesktopLayer layer,Prefs p,int q,Fx mask,double secs){
            p.Quality=q;p.FxMask=(int)mask;UI.ApplyLook(p);
            bool sync=q==EffectField.HighRefresh;
            int fps=EffectField.Fps(q,sync?Displays.RefreshRate(System.Windows.Forms.Screen.PrimaryScreen):0);
            var field=layer.Field;
            var process=Process.GetCurrentProcess();var intervals=new List<double>();double working=0,peak=0;
            var timer=new FramePacer();
            var timeout=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromSeconds(secs)};
            var frame=new DispatcherFrame();
            double cpu=process.TotalProcessorTime.TotalMilliseconds;
            var sw=Stopwatch.StartNew();
            int ticks=0,samples=0;
            field.Presents.Clear();
            timer.Tick+=delegate(double dt){
                field.Step(dt);ticks++;
                if(ticks%10==0){process.Refresh();working+=process.WorkingSet64;peak=Math.Max(peak,process.WorkingSet64);samples++;}
            };
            timeout.Tick+=delegate{frame.Continue=false;};timer.Start(fps,sync);timeout.Start();Dispatcher.PushFrame(frame);timeout.Stop();timer.Stop();sw.Stop();
            double time=sw.Elapsed.TotalSeconds;
            process.Refresh();double load=(process.TotalProcessorTime.TotalMilliseconds-cpu)*.1/time/Environment.ProcessorCount;
            for(int i=1;i<field.Presents.Count;i++)intervals.Add((field.Presents[i]-field.Presents[i-1])*1000d/Stopwatch.Frequency);
            if(intervals.Count<5)throw new Exception("Insufficient paint samples.");
            intervals.Sort();
            Console.WriteLine("profile={0} req={1} duration={2:0.00}s ticks={3} renders={4} render-Hz={5:0.00} median-ms={6:0.00} p95-ms={7:0.00} cpu-system={8:0.00}% WS-avg-MiB={9:0.0} peak-MiB={10:0.0} layers={11}",q,fps,time,ticks,field.Presents.Count,field.Presents.Count/time,intervals[intervals.Count/2],intervals[(int)(intervals.Count*.95)],load,working/Math.Max(1,samples)/1048576,peak/1048576,mask);
            cases++;
        }
        static int VisualProbe(){
            Files.Data=Path.Combine(Path.GetTempPath(),"Xingyu-visual-probe-"+Guid.NewGuid().ToString("N"));
            var screen=System.Windows.Forms.Screen.PrimaryScreen;var area=screen.WorkingArea;
            double dpi=Displays.Scale(screen);
            var holder=new Window{Title="星屿桌面 · 可见特效验证",Width=480,Height=260,WindowStartupLocation=WindowStartupLocation.Manual,
                Left=(area.Left+110)/dpi,Top=(area.Top+110)/dpi,ShowInTaskbar=false,Background=Brushes.White,
                Content=new TextBlock{Text="正在验证普通窗口满帧与最大化暂停（测试窗口将自动关闭）",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(38),FontSize=18}};
            using(var hub=new Hub(true)){
                hub.P=Files.Validate(new Prefs{Theme=3,Quality=EffectField.HighRefresh,EffectsEnabled=true,PerformanceMode=PerformancePolicy.Visual,
                    Density=100,Speed=100,FxOpacity=3,FxMask=(int)(Fx.Snow|Fx.Rain),IslandEnabled=false});
                UI.ApplyLook(hub.P);
                try{
                    holder.Show();holder.Activate();Pump(600);
                    var root=Displays.DesktopRoot();
                    var normalCovered=Displays.CoversWorkArea(area,Displays.MaximizedCoverage(root));
                    if(normalCovered)throw new InvalidOperationException("Another maximized window already covers the primary working area; do not change it for the test.");
                    hub.Air=new Atmosphere(hub);Pump(3800);
                    int hz=Displays.RefreshRate(screen);int expected=EffectField.Fps(EffectField.HighRefresh,hz);
                    Console.WriteLine("NORMAL foreground={0} desktop={1} target={2} submitted={3} density={4} gpu={5}",GetForegroundWindow()==new WindowInteropHelper(holder).Handle,Displays.DesktopActive(),hub.Air.EffectiveFps,hub.Air.SubmittedFps,hub.Air.EffectiveDensity,hub.Air.Accelerated);
                    if(Displays.DesktopActive()||hub.Air.EffectiveFps!=expected||hub.Air.EffectiveDensity!=100||!hub.Air.Accelerated||hub.Air.SubmittedFps<expected*.85)
                        throw new InvalidOperationException("Ordinary focus did not maintain the native refresh/density.");
                    holder.WindowState=WindowState.Maximized;Pump(1300);hub.Air.Update();
                    bool cover=Displays.CoversWorkArea(area,Displays.MaximizedCoverage(Displays.DesktopRoot()));
                    Console.WriteLine("MAXIMIZED covered={0} fullscreen={1} target={2} submitted={3} reason={4}",cover,Displays.Fullscreen(),hub.Air.EffectiveFps,hub.Air.SubmittedFps,hub.Air.Budget.Label);
                    if(!cover||System.Windows.Forms.Screen.AllScreens.Length==1&&(hub.Air.EffectiveFps!=0||hub.Air.SubmittedFps!=0||hub.Air.Budget.Label!="最大化暂停"))
                        throw new InvalidOperationException("Maximized native window did not suspend covered effects.");
                    holder.WindowState=WindowState.Normal;Pump(3800);
                    Console.WriteLine("RESTORE target={0} submitted={1} density={2} gpu={3}",hub.Air.EffectiveFps,hub.Air.SubmittedFps,hub.Air.EffectiveDensity,hub.Air.Accelerated);
                    if(hub.Air.EffectiveFps!=expected||hub.Air.EffectiveDensity!=100||hub.Air.SubmittedFps<expected*.85)
                        throw new InvalidOperationException("Normal window did not restore the native render budget.");
                    holder.WindowStyle=WindowStyle.None;holder.ResizeMode=ResizeMode.NoResize;
                    holder.Width=screen.Bounds.Width/dpi;holder.Height=screen.Bounds.Height/dpi;
                    Displays.Position(holder,screen.Bounds,dpi);holder.Activate();Pump(1300);hub.Air.Update();
                    bool fullscreen=Displays.Fullscreen();
                    Console.WriteLine("FULLSCREEN recognized={0} target={1} submitted={2} paused={3}",fullscreen,hub.Air.EffectiveFps,hub.Air.SubmittedFps,Motion.Suspended);
                    if(!fullscreen||hub.Air.EffectiveFps!=0||hub.Air.SubmittedFps!=0||!Motion.Suspended)
                        throw new InvalidOperationException("Borderless fullscreen did not pause effects.");
                    return 0;
                }finally{if(hub.Air!=null){hub.Air.Dispose();hub.Air=null;}holder.Close();}
            }
        }
        [STAThread]public static int Main(string[] args){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};UI.Start();
            if(args.Contains("--visual")){try{return VisualProbe();}finally{app.Shutdown();}}
            var p=new Prefs{EffectsEnabled=true,Theme=3,Quality=2};UI.ApplyLook(p);
            var layer=new DesktopLayer(p,System.Windows.Forms.Screen.PrimaryScreen,0);
            // A low-opacity test surface exercises the WPF compositor without switching windows.
            layer.Opacity=.025;var fg=GetForegroundWindow();
            try{
                layer.Reveal();
                layer.UpdateLayout();
                var h=new WindowInteropHelper(layer).Handle;
                int flags=Displays.GetWindowLong(h,-20);
                int ignored=0;
                foreach(int x in new[]{1,2,3})foreach(int y in new[]{1,2,3}){
                    var pt=new Displays.PointI(layer.Bounds.X+layer.Bounds.Width*x/4,layer.Bounds.Y+layer.Bounds.Height*y/4);
                    if(WindowFromPoint(pt)!=h)ignored++;
                }
                Console.WriteLine("bounds={0}x{1} protected={2} missed={3}/9 noActivation={4} topmost={5} tier={6} clientArea={7} powerSave={8}",layer.Bounds.Width,layer.Bounds.Height,layer.IsProtected,ignored,GetForegroundWindow()==fg,(flags&8)!=0,RenderCapability.Tier>>16,SystemParameters.ClientAreaAnimation,Displays.PowerSaving);
                if(!layer.IsProtected||ignored!=9||(flags&8)!=0) return 2;
                if(args.Contains("--smart")){
                    Console.WriteLine("Monitor Hz="+Displays.RefreshRate(System.Windows.Forms.Screen.PrimaryScreen));
                    var modes=new[]{PerformancePolicy.Select(0,true,false,0),PerformancePolicy.Select(0,false,false,0),
                        PerformancePolicy.Select(0,true,false,45000),PerformancePolicy.Select(0,true,false,300000),PerformancePolicy.Select(0,true,false,0)};
                    for(int n=0;n<modes.Length;n++){
                        var budget=modes[n];
                        Console.WriteLine("Policy stage "+n+" cap="+budget.Frames+" density="+budget.Density+" reason="+budget.Label);
                        Hardware(layer,p,Atmosphere.World,n!=1,3600,budget.Frames,budget.Density);
                    }
                    var worker=layer.Engine;layer.ReleaseGraphics();layer.Hide();
                    for(int n=0;n<40&&!worker.Finished;n++)Pump(50);
                    if(!worker.Finished)throw new Exception("Smart worker did not release graphics.");
                    Console.WriteLine("Smart budgets and restoration exercised on same protected window.");
                    return 0;
                }
                if(args.Contains("--gpu")){
                    Console.WriteLine("Monitor Hz="+Displays.RefreshRate(System.Windows.Forms.Screen.PrimaryScreen));
                    GpuCanvas.CheckPixels();
                    Hardware(layer,p,Fx.Stars,true,5400);
                    Hardware(layer,p,Atmosphere.World,true,args.Contains("--sustain")?90000:6400);
                    Hardware(layer,p,Fx.Stars|Fx.Rain|Fx.Silk,false,3600);
                    if(args.Contains("--sustain"))Hardware(layer,p,Atmosphere.World,true,9000);
                    Console.WriteLine("protected="+layer.IsProtected+" clickThrough="+(WindowFromPoint(new Displays.PointI(layer.Bounds.Left+85,layer.Bounds.Top+85))!=h));
                    var worker=layer.Engine;
                    layer.ReleaseGraphics();layer.Hide();
                    for(int n=0;n<40&&!worker.Finished;n++)Pump(50);
                    if(!worker.Finished)throw new Exception("Scene worker did not release the display.");
                    Console.WriteLine("GPU worker stopped, swap chain released.");
                    GpuCanvas.Offscreen240();
                    PreviewRate(p,Fx.Stars);
                    PreviewRate(p,Atmosphere.World);
                    return 0;
                }
                Measure(layer,p,1,Fx.Stars,10);
                Measure(layer,p,2,Fx.Stars,10);
                Measure(layer,p,3,Fx.Stars|Fx.Snow|Fx.Petals|Fx.Aurora|Fx.Fireflies,10);
                Measure(layer,p,EffectField.HighRefresh,Fx.Stars,10);
                layer.Hide();
                return cases==4?0:1;
            }finally{layer.Close();app.Shutdown();}
        }
    }
}
