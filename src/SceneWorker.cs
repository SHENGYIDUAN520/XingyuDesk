using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    // Isolated slow frames are not a reason to pulse the quality up and down.
    // Recover one step at a time, leaving the saved preferences untouched.
    sealed class RefreshGovernor {
        int stressed,stable;
        internal int Level{get;private set;}
        internal int Limit{get;private set;}
        internal int Target{get{return Math.Max(1,Limit/(Level<2?1:Level));}}
        internal int Density{get{return Level==0?100:Level==1?76:52;}}
        internal void Reset(int limit){Limit=Math.Max(1,limit);stable=stressed=Level=0;}
        internal void Sample(double submitted,double busy){
            if(submitted<Target*.86||busy>.70){
                stable=0;
                if(++stressed>=2){Level=Math.Min(3,Level+1);stressed=0;}
            }else{
                stressed=0;
                if(submitted>=Target*.94&&busy<.42){
                    if(++stable>=5){Level=Math.Max(0,Level-1);stable=0;}
                }else stable=0;
            }
        }
    }

    // Wait for both a free DXGI buffer and a pacing deadline. Most high-refresh
    // frames use just the DXGI event. No timeBeginPeriod, spin loop or UI timer.
    sealed class SceneDeadline:WaitHandle {
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,IntPtr name,uint flags,uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int repeat,IntPtr callback,IntPtr arg,bool resume);
        readonly WaitHandle[] pair;
        internal SceneDeadline(WaitHandle quit){
            SafeWaitHandle=CreateWaitableTimerExW(IntPtr.Zero,IntPtr.Zero,2,0x100002);
            pair=new WaitHandle[]{quit,this};
        }
        public bool Delay(double seconds){
            if(seconds<=0)return true;
            long delay=-(long)Math.Max(1,seconds*TimeSpan.TicksPerSecond);
            if(!SafeWaitHandle.IsInvalid&&SetWaitableTimer(SafeWaitHandle,ref delay,0,IntPtr.Zero,IntPtr.Zero,false))
                return WaitAny(pair)==1;
            return !pair[0].WaitOne((int)Math.Ceiling(1000*seconds));
        }
    }

    sealed partial class SceneWorker:IDisposable {
        sealed class Plan {
            internal readonly SceneOptions Settings;
            internal readonly int Fps,Density;
            internal readonly bool Desktop;
            internal Plan(SceneOptions settings,int fps,bool desktop,int density){Settings=settings;Fps=fps;Desktop=desktop;Density=density;}
        }
        readonly IntPtr hwnd;
        readonly Area bounds;
        readonly double dip;
        readonly int index,refresh;
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly object sync=new object();
        readonly Action<Exception> failed;
        volatile Plan plan;
        bool completed;
        internal readonly int Width,Height;
        internal volatile int Target,Submitted,Density;
        internal volatile bool Initialized;
        partial void Presented(long timestamp,GpuCanvas canvas);
        internal SceneWorker(IntPtr window,Area area,int number,int hz,double dpi,long totalPixels,Action<Exception> error){
            hwnd=window;bounds=area;index=number;dip=dpi;failed=error;
            refresh=hz>1?hz:60;
            double scale=RenderBudget.Scale(totalPixels,Math.Min(EffectField.MaxFps,refresh));
            Width=Math.Max(1,(int)Math.Round(area.Width*scale));
            Height=Math.Max(1,(int)Math.Round(area.Height*scale));
        }
        internal void Update(SceneOptions settings,int fps,bool desktop,int density=100){
            var old=plan;
            plan=new Plan(settings,fps,desktop,density);
            if(old!=null)return;
            Target=fps;Density=Math.Min(settings.Density,density);
            var worker=new Thread(Run){IsBackground=true,Name="XingyuDesk · DXGI "+index,Priority=ThreadPriority.BelowNormal};
            worker.Start();
        }
        void Run(){
            try{
                var batch=new SceneBatch(bounds.Width/dip,bounds.Height/dip,index);
                if(stop.WaitOne(0))return;
                using(var surface=new GpuCanvas(hwnd,Width,Height,bounds.Width,bounds.Height,batch.Values))
                using(var delay=new SceneDeadline(stop)){
                    var signals=new WaitHandle[]{stop,surface.Ready};
                    var governor=new RefreshGovernor();
                    var clock=Stopwatch.StartNew();
                    double previous=0,due=0,sample=0,busy=0;
                    int frames=0,missed=0;
                    bool cleared=false;
                    Initialized=true;
                    while(true){
                        var options=plan;
                        if(governor.Limit!=options.Fps){
                            governor.Reset(options.Fps);due=0;sample=clock.Elapsed.TotalSeconds;frames=0;busy=0;
                        }
                        Target=governor.Target;
                        double interval=1d/Target;
                        batch.Configure(options.Settings,Math.Min(options.Density,options.Desktop?governor.Density:48));
                        Density=batch.Density;
                        // A mouse-only scene sleeps until there is something to draw.
                        if(cleared&&batch.BaseCount==0){
                            if(stop.WaitOne(options.Desktop?12:90))break;
                            Pointer(batch,options);
                            double idle=clock.Elapsed.TotalSeconds;
                            int instances=batch.Advance(idle-previous);
                            previous=idle;
                            if(instances==0){Submitted=0;frames=0;busy=0;sample=idle;due=0;continue;}
                        }
                        int wake=WaitHandle.WaitAny(signals,500);
                        if(wake==0)break;
                        if(wake==WaitHandle.WaitTimeout){
                            // Occluded outputs can stop scanning. Avoid a busy retry loop.
                            Submitted=0;
                            if(options.Desktop&&++missed>=6)throw new TimeoutException("DXGI 未返回可用画面");
                            continue;
                        }
                        missed=0;
                        double left=due-clock.Elapsed.TotalSeconds;
                        // At native speed DXGI already provides the output clock. Only
                        // intervene if an output is faster than requested or runs free.
                        if(left>(Target<refresh?.00015:interval*.82)&&!delay.Delay(left))break;
                        double now=clock.Elapsed.TotalSeconds;
                        double delta=now-previous;previous=now;
                        due=Target>=refresh||Math.Abs(now-due)>interval*.7?now+interval:due+interval;
                        Pointer(batch,options);
                        int count=batch.Advance(delta);
                        bool ok=surface.Submit(count);
                        if(ok){frames++;Presented(Stopwatch.GetTimestamp(),surface);}
                        else if(stop.WaitOne(12))break;
                        cleared=ok&&count==0;
                        double end=clock.Elapsed.TotalSeconds;
                        busy+=end-now;
                        if(end-sample>=1.0){
                            double rate=frames/(end-sample);
                            Submitted=(int)Math.Round(rate);
                            if(options.Desktop&&batch.BaseCount>0)governor.Sample(rate,busy/(end-sample));
                            sample=end;busy=0;frames=0;
                        }
                    }
                }
            }catch(Exception error){if(!stop.WaitOne(0)&&failed!=null)failed(error);}
            finally{
                lock(sync){completed=true;stop.Dispose();}
            }
        }
        void Pointer(SceneBatch batch,Plan options){
            if(!options.Settings.Interactive){batch.Forget();return;}
            Displays.PointI cursor;bool pressed;
            if(Displays.Pointer(out cursor,out pressed)&&bounds.Contains(cursor.X,cursor.Y))
                batch.Point((cursor.X-bounds.Left)/dip,(cursor.Y-bounds.Top)/dip,pressed);
            else batch.Forget();
        }
        public void Dispose(){
            lock(sync){
                if(completed)return;
                if(plan==null){completed=true;stop.Dispose();}
                else stop.Set();
            }
        }
    }
}
