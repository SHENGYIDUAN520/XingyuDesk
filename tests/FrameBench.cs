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
    sealed partial class EffectField {
        public List<long> Presents=new List<long>();
        partial void FramePainted(){Presents.Add(Stopwatch.GetTimestamp());}
    }
    class FrameBench {
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Displays.PointI pt);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        static int cases;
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
        [STAThread]public static int Main(string[] args){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};UI.Start();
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
