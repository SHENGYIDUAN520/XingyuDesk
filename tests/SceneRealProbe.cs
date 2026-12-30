using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
namespace Xingyu {
    sealed partial class EffectField {
        internal static Action<EffectField> PreviewPaint;
        internal int SnowCacheCount{get{return snowFillCache.Count(b=>b!=null)+snowPenCache.Count(p=>p!=null);}}
        internal bool FrozenSnowCache{get{return snowFillCache.Where(b=>b!=null).All(b=>b.IsFrozen)&&snowPenCache.Where(p=>p!=null).All(p=>p.IsFrozen);}}
        internal object SnowCacheFirst{get{return snowFillCache.FirstOrDefault(b=>b!=null);}}
        internal object PreviewClipIdentity{get{return previewClip;}}
        partial void FramePainted(){if(PreviewPaint!=null)PreviewPaint(this);}
    }
    sealed partial class ScenePreview {
        internal static Action<ScenePreview> ProbePulse;
        internal int ProbeTarget{get{return governor.Target;}}
        internal int ProbeLevel{get{return governor.Level;}}
        partial void PulseObserved(){if(ProbePulse!=null)ProbePulse(this);}
    }
    sealed partial class Library {
        internal EffectField ProbeField {get{return preview==null?null:preview.Field;}} internal ScenePreview ProbeScene{get{return preview;}}
    }
    partial class Preview {
        static void SceneRealProbe(bool stress=false){
            using(var h=new Hub(true)){
                Populate(h);
                h.P.Theme=8;h.P.Quality=4;h.P.MotionLevel=0;h.P.PerformanceMode=1;
                h.P.FxMask=(int)(Fx.Snow|Fx.Dock|Fx.Shine|Fx.Sky);h.P.Strengths["Snow"]=100;
                h.P.Density=100;h.P.Speed=100;h.P.FxOpacity=100;h.P.ParticleColor="#86FFE1";
                h.P.EffectsEnabled=true;UI.ApplyLook(h.P);
                var w=new Library(h);h.Window=w;w.Title="星屿 · 预览性能测试";
                w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
                w.Navigate("特效中心");
                try{
                    w.Show();w.Activate();Pump(1600);
                    if(!w.IsActive||w.ProbeField==null)throw new InvalidOperationException("Preview test window not active");
                    w.RefreshPreviewDisplay();
                    var field=w.ProbeField;
                    var screen=Displays.ScreenOf(w);
                    Console.WriteLine("Window {0}x{1}, preview {2}x{3}, refresh={4}, tier={5}, transparency={6}",w.ActualWidth,w.ActualHeight,field.ActualWidth,field.ActualHeight,Displays.RefreshRate(screen),RenderCapability.Tier>>16,w.AllowsTransparency);
                    Pump(6000);
                    if(stress){
                        var disturbance=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
                        int stalls=0;disturbance.Tick+=delegate{stalls++;System.Threading.Thread.Sleep(22);};
                        disturbance.Start();Pump(5600);disturbance.Stop();
                        Console.WriteLine("Injected UI congestion ended ("+stalls+" stalls); measuring recovery after 2s");
                        Pump(2000);
                    }
                    var stamps=new List<long>(3000);var pulses=new List<long>(3000);var limits=new List<int>();var sw=Stopwatch.StartNew();var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;
                    EffectField.PreviewPaint=f=>{if(f==field&&w.IsActive)stamps.Add(Stopwatch.GetTimestamp());}; ScenePreview.ProbePulse=v=>{if(v==w.ProbeScene&&w.IsActive){pulses.Add(Stopwatch.GetTimestamp());limits.Add(v.ProbeTarget);}};
                    var inputIntervals=new List<double>();double previous=sw.Elapsed.TotalMilliseconds;
                    var inputTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(50)};
                    inputTimer.Tick+=delegate{double now=sw.Elapsed.TotalMilliseconds;inputIntervals.Add(now-previous);previous=now;};
                    inputTimer.Start();Pump(10000);inputTimer.Stop();sw.Stop();EffectField.PreviewPaint=null;ScenePreview.ProbePulse=null;
                    inputIntervals.Sort();
                    if(inputIntervals.Count>0)Console.WriteLine("Synthetic input-priority pulse interval count="+inputIntervals.Count+" p95="+inputIntervals[(int)(inputIntervals.Count*.95)].ToString("F2")+" ms max="+inputIntervals.Max().ToString("F2")+" ms");
                    if(!w.IsActive||stamps.Count<20)throw new InvalidOperationException("Preview lost focus or no rendering");
                    var intervals=new List<double>();for(int i=1;i<stamps.Count;i++)intervals.Add((stamps[i]-stamps[i-1])*1000d/Stopwatch.Frequency);
                    long first=stamps[0];
                    for(int n=0;n<10;n++){
                        var count=stamps.Count(t=>(t-first)/(double)Stopwatch.Frequency>=n&&(t-first)/(double)Stopwatch.Frequency<n+1);
                        var ticks=pulses.Count(t=>(t-first)/(double)Stopwatch.Frequency>=n&&(t-first)/(double)Stopwatch.Frequency<n+1); var targetRates=pulses.Select((t,i)=>new {t,i}).Where(z=>(z.t-first)/(double)Stopwatch.Frequency>=n&&(z.t-first)/(double)Stopwatch.Frequency<n+1).Select(z=>limits[z.i]).Distinct();Console.WriteLine("Second "+(n+1)+": "+count+" draws / "+ticks+" pulses target="+String.Join(",",targetRates));
                    }
                    intervals.Sort();
                    Console.WriteLine("REAL WPF paints={0} seconds={1:F2} FPS={2:F2} median={3:F2} p95={4:F2} p99={5:F2} density={6} CPU={7:F3}% WS={8:F1}MiB",stamps.Count,sw.Elapsed.TotalSeconds,stamps.Count/sw.Elapsed.TotalSeconds,intervals[intervals.Count/2],intervals[(int)(intervals.Count*.95)],intervals[(int)(intervals.Count*.99)],field.EffectiveDensity,(process.TotalProcessorTime-cpu).TotalSeconds*100/sw.Elapsed.TotalSeconds/Environment.ProcessorCount,process.WorkingSet64/1048576d);
                }finally{ScenePreview.ProbePulse=null;EffectField.PreviewPaint=null;w.EndTest();w.Close();}
            }
        }
    }
}
