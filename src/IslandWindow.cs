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
        public void Sample(){
            long idle,kernel,user;
            if(GetSystemTimes(out idle,out kernel,out user)){
                long total=kernel+user;
                Cpu=lastTotal==0?-1:Load(idle-lastIdle,total-lastTotal);
                lastTotal=total;lastIdle=idle;
            }else Cpu=-1;
            var m=new Memory{Size=(uint)Marshal.SizeOf(typeof(Memory))};
            Ram=GlobalMemoryStatusEx(ref m)&&m.Load<=100?(int)m.Load:-1;
        }
    }

    sealed class IslandWindow:Window {
        readonly Hub hub;
        readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
        readonly DispatcherTimer reveal=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(10)};
        readonly IslandMeters meters=new IslandMeters();
        internal readonly IslandFace Face;
        readonly Func<IIslandMedia> createReader;
        IIslandMedia reader;
        Task<IslandTrack> pending;
        DateTime retry;
        bool stopped,occluded=true,media,busy;
        int generation,transport;
        public IslandWindow(Hub owner):this(owner,()=>new IslandMedia()){}
        internal IslandWindow(Hub owner,Func<IIslandMedia> create){
            createReader=create;
            hub=owner;Title="星屿 · 灵动岛";
            ShowActivated=false;ShowInTaskbar=false;Topmost=true;Focusable=false;
            ResizeMode=ResizeMode.NoResize;WindowStyle=WindowStyle.None;
            AllowsTransparency=true;Background=Brushes.Transparent;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Face=new IslandFace(page=>{if(!hub.Ending)hub.Show(page);},Command);
            // Temporarily uncover a browser tab or title-bar control under the capsule.
            Face.Capsule.MouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs args){
                args.Handled=true;Uncover();
            };
            reveal.Tick+=delegate{
                reveal.Stop();
                if(!hub.Ending)SetOccluded((hub.Air!=null&&hub.Air.IslandBlocked)||Displays.Fullscreen());
            };
            Content=new Viewbox{Child=Face,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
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
            Closed+=delegate{Stop();};
        }
        static IntPtr Protect(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled){
            if(message==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(Shelf.MinimizeRequest(message,w.ToInt64()))handled=true;
            return IntPtr.Zero;
        }
        internal static Area Placement(Area area,double scale,int side){
            double fit=Math.Min(scale,Math.Min(area.Width/IslandFace.FullWidth,area.Height/IslandFace.FullHeight));
            int w=Math.Max(1,(int)Math.Round(IslandFace.FullWidth*fit));
            int h=Math.Max(1,(int)Math.Round(IslandFace.FullHeight*fit));
            int inset=Math.Min((area.Width-w)/2,(int)Math.Round(24*fit));
            int x=side==1?area.Left+inset:side==2?area.Right-w-inset:area.Left+(area.Width-w)/2;
            return new Area(x,Math.Min(area.Top+(int)Math.Round(8*fit),area.Bottom-h),w,h);
        }
        public void Reposition(){
            if(stopped)return;
            var screen=Displays.ScreenFor(hub.P.Display,false);
            double scale=Displays.Scale(screen);
            var bounds=Placement(screen.WorkingArea,scale,hub.P.IslandSide);
            Width=bounds.Width/scale;Height=bounds.Height/scale;
            Displays.Position(this,bounds,scale);
        }
        public void Configure(bool blocked){
            if(stopped)return;
            if(media!=hub.P.IslandMedia){ReleaseMedia();media=hub.P.IslandMedia;}
            Reposition();SetOccluded(blocked);Face.AnimateWaves();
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
                tick.Stop();Face.Expand(false);Hide();ReleaseMedia();
            }else{
                Reposition();Refresh();Show();Reposition();tick.Start();
            }
            Face.AnimateWaves();
        }
        void ReleaseMedia(){
            generation++;busy=false;retry=DateTime.MinValue;
            var old=reader;var work=pending;
            reader=null;pending=null;Face.UpdateTrack(null);
            // Never detach a WinRT callback on the UI thread or underneath an active read.
            if(old!=null){
                if(work==null)Task.Run((Action)old.Clear);
                else work.ContinueWith(t=>old.Clear(),TaskScheduler.Default);
            }
        }
        void Refresh(){
            if(stopped||occluded||hub.Ending)return;
            meters.Sample();Face.UpdateStatus(DateTimeOffset.Now,meters.Cpu,meters.Ram);
            Face.AnimateWaves();
            if(media&&!busy&&pending==null&&DateTime.UtcNow>=retry)Poll();
        }
        void Post(int ticket,Action apply){
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                if(ticket==generation&&!stopped&&!hub.Ending)apply();
            }));
        }
        void Poll(){
            int ticket=generation,version=transport;
            try{if(reader==null)reader=createReader();}
            catch{retry=DateTime.UtcNow.AddMinutes(1);return;}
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
                    if(failed)retry=DateTime.UtcNow.AddSeconds(15);
                    Face.UpdateTrack(track);
                    Face.UpdateStatus(DateTimeOffset.Now,meters.Cpu,meters.Ram);
                });
            },TaskScheduler.Default);
        }
        void Command(IslandCommand command){
            var target=Face.Track;
            if(stopped||occluded||busy||hub.Ending||target==null||target.Send==null||!target.Allows(command))return;
            transport++;busy=true;Face.SetBusy(true);
            int ticket=generation;
            Task.Run(()=>target.Send(command)).ContinueWith(t=>{
                bool sent=!t.IsCanceled&&t.Exception==null&&t.Result;
                Post(ticket,delegate{
                    busy=false;Face.SetBusy(false);
                    if(!sent)hub.Notice("播放器未响应，已重新读取播放状态");
                    if(media&&pending==null)Poll();
                });
            },TaskScheduler.Default);
        }
        void Stop(){
            if(stopped)return;
            stopped=true;tick.Stop();reveal.Stop();ReleaseMedia();Face.Stop();
        }
        public void Shutdown(){
            if(stopped)return;
            Stop();Close();
        }
    }
}
