using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    sealed class IslandMeters {
        [StructLayout(LayoutKind.Sequential)] struct Memory {
            public uint Size,Load;
            public ulong Ram,Free,Swap,SwapFree,Virtual,VirtualFree,ExtendedFree;
        }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);
        long lastIdle,lastTotal;
        internal static int Load(long idle,long total){
            return total<=0||idle<0||idle>total?-1:(int)Math.Round(100.0*(total-idle)/total);
        }
        public int Cpu=-1,Ram=-1;
        public void Sample(bool cpu,bool ram){
            if(!cpu){Cpu=-1;lastTotal=0;}
            long idle,kernel,user;
            if(cpu&&GetSystemTimes(out idle,out kernel,out user)){
                long total=kernel+user;
                Cpu=lastTotal==0?-1:Load(idle-lastIdle,total-lastTotal);
                lastTotal=total;lastIdle=idle;
            }else Cpu=-1;
            if(!ram){Ram=-1;return;}
            var m=new Memory{Size=(uint)Marshal.SizeOf(typeof(Memory))};
            Ram=GlobalMemoryStatusEx(ref m)&&m.Load<=100?(int)m.Load:-1;
        }
    }

    static class IslandSize {
        // Manual values are relative to Windows scaling. Zero keeps the monitor-aware default.
        internal const int Min=100,Max=150;
        internal static int Normalize(int percent){return percent>=Min&&percent<=Max?percent:0;}
        internal static int Percent(Area screen,double dpi,int choice){
            if(Normalize(choice)!=0)return choice;
            // Physical screen bounds stay constant when the taskbar moves or auto-hides.
            // Include Windows' own magnification in the target rather than applying it twice.
            int edge=Math.Min(screen.Width,screen.Height);
            int target=edge>=2160?150:edge>=1440?125:100;
            return Math.Max(Min,(int)Math.Round(target/Math.Max(1,dpi)));
        }
        internal static Area Bounds(Area screen,Area work,double dpi,int side,int choice){
            double zoom=dpi*Percent(screen,dpi,choice)/100d;
            double fit=Math.Min(zoom,Math.Min(work.Width/IslandFace.FullWidth,work.Height/IslandFace.FullHeight));
            int w=Math.Max(1,(int)Math.Round(IslandFace.FullWidth*fit));
            int h=Math.Max(1,(int)Math.Round(IslandFace.FullHeight*fit));
            // Changing only the size must not move the top or side anchor.
            int inset=Math.Min((work.Width-w)/2,(int)Math.Round(24*dpi));
            int x=side==1?work.Left+inset:side==2?work.Right-w-inset:work.Left+(work.Width-w)/2;
            return new Area(x,Math.Min(work.Top+(int)Math.Round(8*dpi),work.Bottom-h),w,h);
        }
    }

    sealed class IslandWindow:Window {
        readonly Hub hub;
        readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
        readonly DispatcherTimer reveal=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(10)};
        readonly IslandMeters meters=new IslandMeters();
        internal readonly IslandFace Face;
        readonly IslandModules modules;
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        double nextRead,nextMeters,retry;
        int failures;
        bool selecting;
        readonly Func<IIslandMedia> createReader;
        IIslandMedia reader;
        Task<IslandTrack> pending;
        Task commandTask;
        bool stopped,occluded=true,media,busy;
        int generation,transport;
        public IslandWindow(Hub owner):this(owner,()=>new IslandMedia()){}
        internal IslandWindow(Hub owner,Func<IIslandMedia> create,bool probeHardware=false){
            createReader=create;
            hub=owner;Title="星屿 · 灵动岛";
            ShowActivated=false;ShowInTaskbar=false;Topmost=true;Focusable=false;
            ResizeMode=ResizeMode.NoResize;WindowStyle=WindowStyle.None;
            AllowsTransparency=true;Background=Brushes.Transparent;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Face=new IslandFace(page=>{if(!hub.Ending)hub.Show(page);},Command,Seek);
            if(!hub.Demo||probeHardware)modules=new IslandModules(Face,()=>new IslandHardware(),new WindowsDevicePower(Dispatcher));
            Face.ViewChanged+=ViewChanged;
            Face.SourceChosen+=Choose;
            // Temporarily uncover a browser tab or title-bar control under the capsule.
            Face.Capsule.MouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs args){
                args.Handled=true;Uncover();
            };
            reveal.Tick+=delegate{
                reveal.Stop();
                if(!hub.Ending)SetOccluded((hub.Air!=null&&hub.Air.IslandBlocked)||Displays.Fullscreen());
            };
            Content=new Viewbox{Child=Face,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
            tick.Interval=TimeSpan.FromSeconds(1);
            tick.Tick+=delegate{Refresh();};
            SourceInitialized+=delegate{
                var handle=new WindowInteropHelper(this).Handle;
                int ex=Displays.GetWindowLong(handle,-20);
                Displays.SetWindowLong(handle,-20,(ex|0x08000080)&~0x40000); // NOACTIVATE | TOOLWINDOW
                HwndSource.FromHwnd(handle).AddHook(Protect);
            };
            StateChanged+=delegate{if(!stopped&&WindowState==WindowState.Minimized)WindowState=WindowState.Normal;};
            DpiChanged+=delegate{Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(Reposition));};
            Closed+=delegate{Stop();};
        }
        static IntPtr Protect(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled){
            if(message==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(Shelf.MinimizeRequest(message,w.ToInt64()))handled=true;
            return IntPtr.Zero;
        }
        public void Reposition(){
            if(stopped)return;
            var screen=Displays.ScreenFor(hub.P.Display,false);
            double scale=Displays.Scale(screen);
            var bounds=IslandSize.Bounds(screen.Bounds,screen.WorkingArea,scale,hub.P.IslandSide,hub.P.IslandScale);
            Width=bounds.Width/scale;Height=bounds.Height/scale;
            Displays.Position(this,bounds,scale);
        }
        internal object Measurement(){
            if(stopped||!IsVisible)return null;
            var dpi=VisualTreeHelper.GetDpi(this);
            return new {automatic=hub.P.IslandScale==0,widthPx=(int)Math.Round(ActualWidth*dpi.DpiScaleX),
                heightPx=(int)Math.Round(ActualHeight*dpi.DpiScaleY)};
        }
        public void Configure(bool blocked){
            if(stopped)return;
            Face.SetExpandMode(hub.P.IslandExpandMode);
            var parts=IslandModules.Parts(hub.P);
            if(((parts^Face.Parts)&(IslandParts.Cpu|IslandParts.Ram))!=0){
                meters.Sample(false,false);nextMeters=0;
            }
            Face.ConfigureParts(parts);
            if(media!=hub.P.IslandMedia){ReleaseMedia();media=hub.P.IslandMedia;}
            Reposition();SetOccluded(blocked);Face.AnimateWaves();ViewChanged();
        }
        internal void Uncover(){
            if(stopped||occluded)return;
            reveal.Start();SetOccluded(true);
        }
        public void SetOccluded(bool blocked){
            blocked|=reveal.IsEnabled;
            if(stopped||occluded==blocked)return;
            occluded=blocked;
            if(blocked){
                tick.Stop();Face.Expand(false,false);Hide();ReleaseMedia();
                if(modules!=null)modules.Update(false);
                meters.Sample(false,false);nextMeters=0;
            }else{
                Reposition();Refresh();Show();Reposition();tick.Start();
            }
            Face.AnimateWaves();
        }
        void ReleaseMedia(){
            generation++;busy=false;selecting=false;Face.Choosing(false);retry=nextRead=0;
            failures=0;Face.MediaUnavailable(false);
            var old=reader;
            Task work=pending;
            if(commandTask!=null)work=work==null?commandTask:Task.WhenAll(work,commandTask);
            commandTask=null;
            reader=null;pending=null;Face.UpdateTrack(null);
            // Never detach a WinRT callback on the UI thread or underneath an active read.
            if(old!=null){
                Action detach=delegate{try{old.Clear();}catch{}};
                if(work==null)Task.Run(detach);
                else work.ContinueWith(t=>{var ignored=t.Exception;detach();},TaskScheduler.Default);
            }
        }
        void ViewChanged(){
            if(stopped||occluded||hub.Ending)return;
            if(Face.PlayerVisible||Face.Page==IslandPage.Players)nextRead=0;
            if(modules!=null)modules.Update(true);
            Face.UpdateStatus(DateTimeOffset.Now,meters.Cpu,meters.Ram);
        }
        void Refresh(){
            if(stopped||occluded||hub.Ending)return;
            double now=clock.Elapsed.TotalSeconds;
            bool summary=Face.SummaryVisible||!Face.Expanded&&!Face.Playing;
            if(summary&&now>=nextMeters){
                meters.Sample(hub.P.IslandCpu,hub.P.IslandRam);
                nextMeters=now+(Face.Expanded?.9:1.9);
            }
            if(modules!=null)modules.Update(true);
            if(Face.PlayerVisible||summary)Face.UpdateStatus(DateTimeOffset.Now,meters.Cpu,meters.Ram);
            var sources=reader as IIslandSources;
            bool fresh=sources!=null&&sources.ChangedSinceRead;
            if(media&&!busy&&pending==null&&now>=retry&&(fresh||now>=nextRead))Poll();
        }
        void Choose(object key){
            var picker=reader as IIslandSources;
            if(picker==null||busy||selecting||stopped||occluded||!media||hub.Ending)return;
            picker.Choose(key);
            selecting=true;Face.Choosing(true);Face.SetBusy(true);
            transport++;retry=0;
            if(pending==null)Poll();
        }
        void Post(int ticket,Action apply){
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                if(ticket==generation&&!stopped&&!hub.Ending)apply();
            }));
        }
        internal static double RetrySeconds(int count){return Math.Min(30,1<<Math.Min(5,Math.Max(0,count-1)));}
        void FailedRead(){
            Face.MediaUnavailable(true);failures=Math.Min(failures+1,6);
            retry=clock.Elapsed.TotalSeconds+RetrySeconds(failures)-.1;
            nextRead=0;
        }
        void Poll(){
            int ticket=generation,version=transport;
            try{if(reader==null)reader=createReader();}
            catch{FailedRead();return;}
            var feed=reader;
            pending=Task.Run(()=>feed.Read());
            pending.ContinueWith(t=>{
                bool failed=t.IsCanceled||t.Exception!=null;
                var track=failed?null:t.Result;
                Post(ticket,delegate{
                    pending=null;
                    if(busy)return;
                    if(version!=transport){Poll();return;}
                    // A missing media service leaves the clock and meters functional.
                    if(failed)FailedRead();
                    else{
                        retry=0;failures=0;Face.MediaUnavailable(false);
                        bool detail=Face.PlayerVisible&&track!=null&&track.HasDuration||Face.Page==IslandPage.Players;
                        nextRead=clock.Elapsed.TotalSeconds+(detail?.85:track!=null&&track.Playing?2.85:4.85);
                    }
                    if(track==null&&Face.Track==null&&!selecting)return;
                    Face.UpdateTrack(track);
                    if(selecting){
                        selecting=false;Face.Choosing(false);
                        if(Face.Page==IslandPage.Players)Face.ShowPage(IslandPage.Summary);
                    }
                    if(Face.PlayerVisible)Face.UpdateStatus(DateTimeOffset.Now,meters.Cpu,meters.Ram);
                });
            },TaskScheduler.Default);
        }
        void Command(IslandCommand command){
            var target=Face.Track;
            if(target==null||target.Send==null||!target.Allows(command))return;
            Dispatch(()=>target.Send(command));
        }
        void Seek(IslandTrack target,long ticks){
            if(!Face.PlayerVisible||target!=Face.Track||!target.CanSeek||ticks<target.Range.First||ticks>target.Range.Last)return;
            Dispatch(()=>target.Seek(ticks));
        }
        void Dispatch(Func<Task<bool>> action){
            if(stopped||occluded||busy||selecting||!media||hub.Ending)return;
            transport++;busy=true;Face.SetBusy(true);
            int ticket=generation;
            var work=Task.Run(action);
            commandTask=work;
            work.ContinueWith(t=>{
                bool sent=!t.IsCanceled&&t.Exception==null&&t.Result;
                Post(ticket,delegate{
                    commandTask=null;busy=false;Face.SetBusy(false);
                    if(!sent)hub.Notice("播放器未响应，已重新读取播放状态");
                    if(media&&pending==null)Poll();
                });
            },TaskScheduler.Default);
        }
        void Stop(){
            if(stopped)return;
            stopped=true;tick.Stop();reveal.Stop();
            Face.SourceChosen-=Choose;Face.ViewChanged-=ViewChanged;
            if(modules!=null)modules.Dispose();
            ReleaseMedia();Face.Stop();
        }
        public void Shutdown(){
            if(stopped)return;
            Stop();Close();
        }
    }
}
