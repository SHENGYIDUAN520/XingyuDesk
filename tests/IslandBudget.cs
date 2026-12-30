using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Xingyu {
    // Identical silent player and profile across revisions. No Hub.Start(),
    // hotkeys, startup tasks, user settings, playback requests or audio input.
    static class IslandBudget {
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr process,out ulong cycles);
        sealed class Silent:IIslandMedia {
            readonly object token=new object();
            public bool Active;
            public DateTimeOffset Start;
            public Task<IslandTrack> Read(){
                return Task.FromResult(Active?new IslandTrack{Playing=true,CanPause=true,CanPrevious=true,CanNext=true,
                    Title="星屿 · 示例",Artist="本地性能验证",Duration=240,Position=45,Updated=Start,Item=token,
                    Range=new IslandRange(0,240*TimeSpan.TicksPerSecond,0,240*TimeSpan.TicksPerSecond),
                    Seek=ticks=>Task.FromResult(false)}:null);
            }
            public void Clear(){}
        }
        static void Pump(int ms){
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static void Sample(IslandWindow w,string mode,int seconds,bool expanded,bool playing,bool hidden){
            w.Face.Expand(expanded,false);
            Pump(2400);
            using(var self=Process.GetCurrentProcess()){
                var handle=new WindowInteropHelper(w).Handle;
                if(handle==IntPtr.Zero)throw new InvalidOperationException("No native island");
                ulong first,last;
                bool cycles=QueryProcessCycleTime(self.Handle,out first);
                long start=DateTime.UtcNow.Ticks;
                double cpu=self.TotalProcessorTime.TotalMilliseconds;
                var sw=Stopwatch.StartNew();
                int count=0;double ws=0,priv=0;
                while(sw.Elapsed.TotalSeconds<seconds){
                    Pump(500);
                    if(Displays.Fullscreen()||Displays.SessionInactive()==true||
                        w.IsVisible==hidden||IsWindowVisible(handle)==hidden||w.Face.Expanded!=expanded||w.Face.Playing!=playing){
                        throw new InvalidOperationException("Desktop or test state changed in "+mode);
                    }
                    self.Refresh();
                    ws+=self.WorkingSet64/1048576d;priv+=self.PrivateMemorySize64/1048576d;count++;
                }
                long end=DateTime.UtcNow.Ticks;
                var used=self.TotalProcessorTime.TotalMilliseconds-cpu;
                double millions=cycles&&QueryProcessCycleTime(self.Handle,out last)&&last>=first?
                    (last-first)/1000000d/sw.Elapsed.TotalSeconds:-1;
                Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5:F3},{6:F2},{7:F5},{8:F2},{9:F2},{10},{11:F3}",
                    Files.Version,self.Id,mode,start,end,sw.Elapsed.TotalSeconds,used,
                    used*100/sw.Elapsed.TotalMilliseconds/Environment.ProcessorCount,ws/count,priv/count,self.HandleCount,millions));
            }
        }
        [STAThread]public static int Main(string[] args){
            try{
                int seconds;
                if(args.Length!=1||!Int32.TryParse(args[0],out seconds)||seconds<5||seconds>300)return 2;
                if(Displays.SessionInactive()==true||Displays.Fullscreen())return 3;
                Files.Data=Path.Combine(Path.GetTempPath(),"Xingyu-budget-"+Guid.NewGuid().ToString("N"));
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};UI.Start();
                using(var h=new Hub(true)){
                    h.P=new Prefs{Theme=8,MotionLevel=0,Quality=4,IslandEnabled=true,IslandSide=1,IslandExpandMode=2,IslandMedia=true};
                    UI.ApplyLook(h.P);
                    var media=new Silent();
#if MODULAR
                    var w=h.Island=new IslandWindow(h,()=>media,true);
#else
                    var w=h.Island=new IslandWindow(h,()=>media);
#endif
                    w.IsHitTestVisible=false;w.Topmost=false;
                    try{
                        Console.WriteLine("Version,PID,State,Begin,End,Seconds,CpuMs,CpuPct,WorkingMiB,PrivateMiB,Handles,MCyclesSec");
                        w.Configure(false);
                        Sample(w,"clock",seconds,false,false,false);
                        Sample(w,"overview",seconds,true,false,false);
                        w.SetOccluded(true);media.Start=DateTimeOffset.Now;media.Active=true;w.SetOccluded(false);
                        Sample(w,"track",seconds,false,true,false);
                        Sample(w,"player",seconds,true,true,false);
                        w.SetOccluded(true);
                        Sample(w,"hidden",seconds,false,false,true);
                    }finally{w.Shutdown();}
                }
                app.Shutdown();return 0;
            }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
        }
    }
}
