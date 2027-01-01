using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;
using RectI=System.Drawing.Rectangle;

namespace Xingyu {
    static class Displays {
        [StructLayout(LayoutKind.Sequential)] public struct PointI {public int X,Y;public PointI(int x,int y){X=x;Y=y;}}
        [StructLayout(LayoutKind.Sequential)] struct RectNative {public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] struct Power {public byte Line,Battery,Percent,Saver;public uint Seconds,Full;}
        // DEVMODEW public bytes. The driver-specific tail is not requested.
        [StructLayout(LayoutKind.Explicit,Size=220)] struct DisplayMode {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(184)] public int Frequency;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplaySettings(string device,int mode,ref DisplayMode info);
        [DllImport("kernel32.dll")]static extern bool GetSystemPowerStatus(out Power p);
        [DllImport("wtsapi32.dll",EntryPoint="WTSQuerySessionInformationW")]static extern bool SessionInfo(IntPtr server,int id,int kind,out IntPtr info,out int bytes);
        [DllImport("wtsapi32.dll")]static extern void WTSFreeMemory(IntPtr info);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
        [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder b,int max);
        [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(PointI p,uint flags);
        [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr h,int type,out uint dx,out uint dy);
        [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectNative r);
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(PointI pt);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint f);
        [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint relation);
        [DllImport("user32.dll")]static extern bool GetCursorPos(out PointI pt);
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int button);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr h,int key);
        [DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr h,int key,int value);
        [ThreadStatic]static StringBuilder buf;
        public static bool PowerSaving {
            get{Power p;return GetSystemPowerStatus(out p)&&(p.Saver==1||p.Line==0&&p.Percent<=15);}
        }
        internal static bool? Inactive(int level,int state,int flags){
            if(level!=1)return null;
            if(state==4||flags==0)return true; // WTSDisconnected or WTS_SESSIONSTATE_LOCK
            return state==0&&flags==1?(bool?)false:null;
        }
        // A process started while locked will not receive the earlier lock notification.
        // On x64 the WTSINFOEX level-1 union begins at byte 8. Read only its two flags.
        public static bool? SessionInactive(){
            IntPtr p=IntPtr.Zero;int bytes;
            try{
                if(IntPtr.Size!=8||!SessionInfo(IntPtr.Zero,-1,25,out p,out bytes)||p==IntPtr.Zero||bytes<20)return null;
                return Inactive(Marshal.ReadInt32(p),Marshal.ReadInt32(p,12),Marshal.ReadInt32(p,16));
            }catch{return null;}
            finally{if(p!=IntPtr.Zero)WTSFreeMemory(p);}
        }
        public static int ShellPid {
            get{uint pid=0;var h=GetShellWindow();if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out pid);return (int)pid;}
        }
        public static bool DesktopClass(string s){return s=="Progman"||s=="WorkerW"||s=="SHELLDLL_DefView";}
        static bool DesktopSurface(IntPtr h){
            if(h==IntPtr.Zero)return false;
            if(buf==null)buf=new StringBuilder(100);
            int length=GetClassName(h,buf,buf.Capacity);
            return length>0&&DesktopClass(buf.ToString(0,length));
        }
        public static bool DesktopActive(){return DesktopSurface(GetForegroundWindow());}
        internal static bool EnteredDesktop(ref IntPtr previous){
            var current=GetForegroundWindow();
            if(current==previous)return false;
            previous=current;
            return DesktopSurface(current);
        }
        static bool OwnsDesktopView(IntPtr h,uint shellPid){
            if(h==IntPtr.Zero||!IsWindowVisible(h)||!DesktopSurface(h))return false;
            uint pid;GetWindowThreadProcessId(h,out pid);
            return pid==shellPid&&FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero;
        }
        // Explorer's icon host remains available even when an app has focus.
        // Never use an unrelated foreground window as the layer anchor.
        public static IntPtr DesktopRoot(){
            IntPtr shell=GetShellWindow();if(shell==IntPtr.Zero)return IntPtr.Zero;
            uint pid;GetWindowThreadProcessId(shell,out pid);if(pid==0)return IntPtr.Zero;
            IntPtr foreground=GetForegroundWindow();
            if(DesktopSurface(foreground)){
                IntPtr root=GetAncestor(foreground,2);
                if(OwnsDesktopView(root,pid))return root;
            }
            if(OwnsDesktopView(shell,pid))return shell;
            IntPtr worker=IntPtr.Zero;
            for(int n=0;n<512;n++){
                worker=FindWindowEx(IntPtr.Zero,worker,"WorkerW",null);if(worker==IntPtr.Zero)break;
                if(OwnsDesktopView(worker,pid))return worker;
            }
            return IsWindowVisible(shell)?shell:IntPtr.Zero;
        }
        // Win+D can raise Explorer's desktop in front of a non-minimizable window.
        // Insert directly above that surface, never changing focus or becoming topmost.
        public static bool AboveDesktop(IntPtr handle){
            IntPtr root=DesktopRoot();
            if(root==IntPtr.Zero)return false;
            IntPtr before=GetWindow(root,3); // GW_HWNDPREV
            if(before==handle)return true;
            if(before!=IntPtr.Zero&&(GetWindowLong(before,-20)&8)!=0){if(!DesktopActive())return false;before=IntPtr.Zero;}
            return SetWindowPos(handle,before,0,0,0,0,0x0213); // NOOWNERZORDER | NOACTIVATE | NOMOVE | NOSIZE
        }
        public static bool Pointer(out PointI screen,out bool down){
            // Only sample the primary mouse button over Explorer's desktop. No hook or input history.
            down=false;
            if(!GetCursorPos(out screen))return false;
            var h=WindowFromPoint(screen);
            if(!DesktopSurface(GetAncestor(h,2)))return false;
            down=(GetAsyncKeyState(1)&0x8000)!=0;
            return true;
        }
        public static bool Covers(RectI r,RectI b){
            return r.Left<=b.Left+1&&r.Top<=b.Top+1&&r.Right>=b.Right-1&&r.Bottom>=b.Bottom-1;
        }
        // Ordinary maximized windows can have invisible resize borders beyond the screen
        // (especially with a hidden taskbar). Only borderless full-cover windows are fullscreen.
        internal static bool BorderedMaximized(bool maximized,int style){return maximized&&(style&0x00C00000)==0x00C00000&&(style&0x00040000)!=0;}
        public static bool Fullscreen(){
            var h=GetForegroundWindow();
            if(h==IntPtr.Zero||DesktopSurface(h)||BorderedMaximized(IsZoomed(h),GetWindowLong(h,-16)))return false;
            RectNative r;if(!GetWindowRect(h,out r))return false;
            return Covers(RectI.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),Screen.FromHandle(h).Bounds);
        }
        // Enumerate only the visible native maximized windows above Explorer's actual
        // desktop root. A maximized window on another monitor or virtual desktop must
        // not put an unrelated visible monitor to sleep.
        internal static bool CoversWorkArea(RectI work,IEnumerable<RectI> covered){return covered.Any(r=>Covers(r,work));}
        internal static RectI[] MaximizedCoverage(IntPtr desktopRoot){
            var result=new List<RectI>();
            if(desktopRoot==IntPtr.Zero)return result.ToArray();
            IntPtr h=desktopRoot;
            for(int n=0;n<512;n++){
                h=GetWindow(h,3);if(h==IntPtr.Zero)break; // GW_HWNDPREV
                if(!IsWindowVisible(h)||!IsZoomed(h)||IsIconic(h)||DesktopSurface(h))continue;
                int cloaked=0;
                try{if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)continue;}catch{}
                RectNative r;if(GetWindowRect(h,out r))result.Add(RectI.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
            }
            return result.ToArray();
        }

        public static int RefreshRate(Screen screen){
            var mode=new DisplayMode{Size=(ushort)Marshal.SizeOf(typeof(DisplayMode))};
            return EnumDisplaySettings(screen.DeviceName,-1,ref mode)?mode.Frequency:0;
        }
        internal static Screen ScreenOf(Visual target){
            var source=target==null?null:PresentationSource.FromVisual(target) as HwndSource;
            return source==null||source.Handle==IntPtr.Zero?ScreenFor(UI.Look==null?-1:UI.Look.Display,false):Screen.FromHandle(source.Handle);
        }
        internal static string RefreshLabel(int hz){return hz>1?hz+" Hz":"刷新率未知";}
        public static double Scale(Screen s){
            try{
                uint x,y;
                var h=MonitorFromPoint(new PointI(s.Bounds.Left+2,s.Bounds.Top+2),2);
                if(GetDpiForMonitor(h,0,out x,out y)==0&&x>=48&&x<=768)return x/96d;
            }catch{}
            return 1;
        }
        public static Screen ScreenFor(int pick,bool cursor){
            var all=Screen.AllScreens;
            if(pick>=0&&pick<all.Length)return all[pick];
            PointI point;
            if(cursor&&GetCursorPos(out point))return Screen.FromPoint(new System.Drawing.Point(point.X,point.Y));
            return Screen.PrimaryScreen??all[0];
        }
        public static RectI Place(RectI area,double width,double height,double scale,double gap,bool centered){
            int w=Math.Min(area.Width,Math.Max(1,(int)Math.Round(width*scale)));
            int h=Math.Min(area.Height,Math.Max(1,(int)Math.Round(height*scale)));
            int x=area.Left+(area.Width-w)/2;
            int y=centered?area.Top+(area.Height-h)/2:Math.Max(area.Top,area.Bottom-h-(int)Math.Round(gap*scale));
            return new RectI(x,y,w,h);
        }
        public static void Position(Window target,RectI rectangle,double scale){
            IntPtr h=new WindowInteropHelper(target).Handle;
            if(h==IntPtr.Zero){target.Left=rectangle.X/scale;target.Top=rectangle.Y/scale;return;}
            SetWindowPos(h,IntPtr.Zero,rectangle.Left,rectangle.Top,rectangle.Width,rectangle.Height,0x0014);
        }
        public static bool OnScreen(IntPtr h){
            RectNative r;if(h==IntPtr.Zero||!GetWindowRect(h,out r))return false;
            var frame=RectI.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            return Screen.AllScreens.Any(s=>s.WorkingArea.Contains(frame));
        }
    }

    sealed partial class DesktopLayer:Window {
        public const int StyleMask=0x20|0x80|0x08000000;
        readonly Screen screen;
        public readonly EffectField Field;
        public readonly RectI Bounds;
        internal string DeviceName{get{return screen.DeviceName;}}
        internal bool Uses(Prefs current){return Object.ReferenceEquals(settings,current);}
        public int FrameLimit{get;private set;}
        readonly Prefs settings;
        readonly int refreshHz,number;
        SceneWorker worker;
        internal int EffectiveRate {get{return worker==null?FrameLimit:worker.Target;}}
        internal int SubmittedRate {get{return worker==null?0:worker.Submitted;}}
        internal int EffectiveParticles {get{return worker==null?Field.EffectiveDensity:worker.Density;}}
        internal bool Accelerated {get{return worker!=null&&worker.Initialized;}}
        int pacedLimit,pacedFastest;
        FrameCadence cadence;
        double elapsed;
        IntPtr handle;
        public DesktopLayer(Prefs settings,Screen target,int index){
            screen=target;Bounds=screen.WorkingArea;Title="星屿 · 桌面特效";
            this.settings=settings;number=index;refreshHz=Displays.RefreshRate(target);
            FrameLimit=RenderBudget.Fps(settings.Quality,refreshHz,true,(long)Bounds.Width*Bounds.Height);
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;
            AllowsTransparency=true;ShowInTaskbar=false;ShowActivated=false;Topmost=false;
            WindowStartupLocation=WindowStartupLocation.Manual;Focusable=false;IsHitTestVisible=false;
            double scale=Displays.Scale(screen);
            Width=Bounds.Width/scale;Height=Bounds.Height/scale;
            Left=Bounds.Left/scale;Top=Bounds.Top/scale;
            Field=new EffectField(settings,false,index);Content=Field;
            SourceInitialized+=delegate{
                handle=new WindowInteropHelper(this).Handle;
                int ex=Displays.GetWindowLong(handle,-20);
                Displays.SetWindowLong(handle,-20,(ex|StyleMask)&~0x40000);
                var source=HwndSource.FromHwnd(handle);
                // High refresh attaches a swap chain above a static, transparent window.
                // Only the compatibility path draws into WPF's full-window bitmap.
                if(source.CompositionTarget!=null)source.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
                source.AddHook(Protect);
            };
            Closed+=delegate{ReleaseGraphics();};
        }
        static IntPtr Protect(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x84){handled=true;return new IntPtr(-1);} // HTTRANSPARENT
            if(msg==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            return IntPtr.Zero;
        }
        public bool IsProtected {
            get{return handle!=IntPtr.Zero&&(Displays.GetWindowLong(handle,-20)&StyleMask)==StyleMask&&!Topmost&&!IsHitTestVisible;}
        }
        public void ConfigureBudget(bool desktop,long pixels,int cap=240,int density=100){
            FrameLimit=Math.Min(cap,RenderBudget.SoftwareFps(settings.Quality,refreshHz,desktop,pixels));
            Field.DensityLimit=Math.Min(density,RenderBudget.Density(desktop,pixels));
        }
        internal void Accelerate(SceneOptions options,bool desktop,long pixels,Action<Exception> failed,int cap=240,int density=100){
            Field.Visibility=Visibility.Hidden;
            FrameLimit=Math.Min(cap,RenderBudget.Fps(settings.Quality,refreshHz,desktop,pixels));
            if(!IsVisible)Reveal();
            if(worker==null)worker=new SceneWorker(handle,Bounds,number,refreshHz,Displays.Scale(screen),pixels,failed);
            worker.Update(options,FrameLimit,desktop,density);
            PlaceOnDesktop();
        }
        internal void ReleaseGraphics(){
            if(worker!=null){worker.Dispose();worker=null;}
        }
        public void SetPace(int fastest){
            if(pacedLimit==FrameLimit&&pacedFastest==fastest)return;
            pacedLimit=FrameLimit;pacedFastest=fastest;elapsed=0;
            cadence=FrameLimit>0&&FrameLimit<fastest?new FrameCadence(FrameLimit):null;
        }
        public void Reveal(int fastest=0){
            // Share pointer sampling and a single frame clock. Slower screens
            // accumulate the actual elapsed time between their own renders.
            pacedLimit=pacedFastest=-1;SetPace(fastest);
            bool opening=!IsVisible;double alpha=Opacity;
            if(opening){Opacity=0;Show();}
            // HWND_BOTTOM never promotes the transparent surface over normal applications.
            if(!IsProtected||!Displays.SetWindowPos(handle,new IntPtr(1),Bounds.X,Bounds.Y,Bounds.Width,Bounds.Height,0x0050)){
                Hide();throw new InvalidOperationException("桌面层无法以鼠标穿透方式显示。");
            }
            PlaceOnDesktop();
            if(opening)Opacity=alpha;
        }
        public void PlaceOnDesktop(){if(IsVisible&&IsProtected)Displays.AboveDesktop(handle);}
        public void Step(double dt){
            if(cadence!=null){elapsed+=dt;dt=cadence.Advance(elapsed);}
            if(dt>0)Field.Step(dt);
        }
        public void Input(Displays.PointI cursor,bool click){
            if(!Bounds.Contains(cursor.X,cursor.Y)){Field.ForgetPointer();return;}
            Field.Pointer(new Point((cursor.X-Bounds.Left)*ActualWidth/Math.Max(Bounds.Width,1),(cursor.Y-Bounds.Top)*ActualHeight/Math.Max(Bounds.Height,1)),click);
        }
    }
    sealed class Atmosphere:IDisposable {
        internal const Fx World=Fx.Snow|Fx.Stars|Fx.Petals|Fx.Fireflies|Fx.Aurora|Fx.Trail|Fx.Ripple|Fx.Burst|Fx.Particles|Fx.Silk|Fx.Rain|Fx.Bubbles;
        internal const Fx Interactive=Fx.Trail|Fx.Ripple|Fx.Burst;
        readonly Hub hub;
        readonly List<DesktopLayer> layers=new List<DesktopLayer>();
        readonly DispatcherTimer check=new DispatcherTimer(DispatcherPriority.Background);
        readonly FramePacer paint=new FramePacer();
        readonly Dispatcher dispatcher;
        bool down,pointReady,locked,sleeping,disposed,failed,software,gpuLayers;
        int generation;
        int shell;
        DateTime idle;
        public int EffectiveFps{get;private set;}
        public int EffectiveDensity{get;private set;}
        internal int SubmittedFps{get{return gpuLayers&&layers.Count!=0?layers.Max(l=>l.SubmittedRate):0;}}
        internal bool Accelerated{get{return gpuLayers&&layers.Any(l=>l.Accelerated);}}
        internal bool Fallback{get{return software;}}
        public bool IslandBlocked{get;private set;}
        readonly ForegroundPerformance foregroundPerformance=new ForegroundPerformance(); readonly GameGrace gameGrace=new GameGrace(); readonly Stopwatch runtime=Stopwatch.StartNew();
        internal PerformanceBudget Budget{get;private set;}
        internal static Fx Powered(Prefs p){
            int mask=p.FxMask&(int)World;
            for(int bit=1;bit<=mask;bit<<=1)
                if((mask&bit)!=0&&p.Strength((Fx)bit)==0)mask&=~bit;
            return (Fx)mask;
        }
        public static bool Allowed(Prefs p,bool fullscreen,bool saving,bool available){
            return available&&!fullscreen&&!saving&&p.EffectsEnabled&&p.Quality>0&&p.MotionLevel==0&&p.FxOpacity>0&&Powered(p)!=0;
        }
        public Atmosphere(Hub source){
            hub=source;dispatcher=Dispatcher.CurrentDispatcher;shell=Displays.ShellPid;
            SystemEvents.DisplaySettingsChanged+=NewScreen;
            SystemEvents.UserPreferenceChanged+=Preference;
            SystemEvents.PowerModeChanged+=Power;
            SystemEvents.SessionSwitch+=Session;
            locked=Displays.SessionInactive()??false;
            check.Tick+=delegate{
                if(locked&&!sleeping)locked=Displays.SessionInactive()??locked;
                Update();
            };paint.Tick+=Draw;
            check.Interval=TimeSpan.FromSeconds(2);
            check.Start();Configure();
        }
        void Post(Action a){if(!disposed&&!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(delegate{if(!disposed)a();}));}
        void NewScreen(object o,EventArgs e){Post(ResetDisplay);}
        void Preference(object o,UserPreferenceChangedEventArgs e){
            if(e.Category==UserPreferenceCategory.Desktop||e.Category==UserPreferenceCategory.General||e.Category==UserPreferenceCategory.Window)Post(ResetDisplay);
        }
        void Power(object o,PowerModeChangedEventArgs e){Post(delegate{
            if(e.Mode==PowerModes.Suspend){sleeping=true;Pause(true);}
            else if(e.Mode==PowerModes.Resume)sleeping=false;
            Update();
        });}
        void Session(object o,SessionSwitchEventArgs e){
            Post(delegate{
                if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.RemoteDisconnect||e.Reason==SessionSwitchReason.ConsoleDisconnect)locked=true;
                if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.RemoteConnect||e.Reason==SessionSwitchReason.ConsoleConnect)locked=Displays.SessionInactive()??false;
                Update();
            });
        }
        void ResetDisplay(){
            Motion.ResetRate();
            hub.Widgets.InvalidateLayout();
            Pause(true);software=false;
            if(hub.Dock!=null&&hub.P.Dock)hub.Dock.Reposition();
            if(hub.Island!=null)hub.Island.Reposition();
            if(hub.Window!=null&&hub.Window.IsVisible){hub.Window.FitScreen();hub.Window.RefreshPreviewDisplay();}
            Update();
        }
        public void Configure(){
            if(disposed)return;
            failed=false;
            if(!hub.P.EffectsEnabled||hub.P.Quality!=EffectField.HighRefresh)software=false;
            Update();
        }
        public void DesktopShown(){
            if(disposed||hub.Ending)return;
            hub.Widgets.RestoreOrder();
            if(paint.Running||gpuLayers)foreach(var layer in layers)layer.PlaceOnDesktop();
            Update();
        }
        void Compatibility(Exception error,int origin){
            if(disposed||hub.Ending||origin!=generation||software)return;
            software=true;
            Files.Log("高刷硬件渲染，已切换兼容模式",error);
            Pause(true);
            Update();
            hub.Notice("显卡暂不支持当前高刷画面，已启用兼容渲染");
        }
        void Fail(Exception error){
            failed=true;Pause(true);Files.Log("桌面特效",error);
            hub.Notice("桌面特效已暂停，请在特效中心重新开启。");
        }
        public void Update(){
            if(disposed||hub.Ending)return;
            try{
                int pid=Displays.ShellPid;
                if(pid!=0&&shell!=pid){
                    shell=pid;Pause(true);hub.ExplorerReady();
                }
                var p=hub.P;
                bool saving=locked||sleeping||Displays.PowerSaving;
                bool full=Displays.Fullscreen();
                bool desktop=Displays.DesktopActive();
                double now=runtime.Elapsed.TotalSeconds;
                bool game=!desktop&&!full&&!saving&&p.PerformanceMode!=PerformancePolicy.Visual&&foregroundPerformance.Game(hub.Data,p,now);
                bool protectedGame=gameGrace.Active(p.PerformanceMode,game,now);
                var budget=PerformancePolicy.Select(p.PerformanceMode,desktop,protectedGame,desktop?ForegroundPerformance.IdleMilliseconds():0);
                var root=Displays.DesktopRoot();
                var screens=Screen.AllScreens;
                bool widgets=hub.Widgets.Enabled;
                var covered=(p.EffectsEnabled||widgets)&&!full&&!saving&&!protectedGame?Displays.MaximizedCoverage(root):new RectI[0];
                var availableScreens=screens.Where(s=>!Displays.CoversWorkArea(s.WorkingArea,covered)).ToArray();
                bool maximized=p.EffectsEnabled&&screens.Length>0&&availableScreens.Length==0;
                Budget=maximized?new PerformanceBudget(0,0,"最大化暂停"):budget;
                bool qualityBudget=PerformancePolicy.FullQuality(p.PerformanceMode,desktop);
                IslandBlocked=locked||sleeping||full||protectedGame||pid==0;
                if(hub.Island!=null)hub.Island.SetOccluded(IslandBlocked);
                // Static desktop cards share the environment check, never the frame clock.
                if(widgets||hub.Widgets.HasWindows)
                    hub.Widgets.Update(IslandBlocked||saving||root==IntPtr.Zero,desktop,screens,covered,DateTime.Now);
                bool pause=full||saving||protectedGame;
                if(Motion.Suspended!=pause){
                    Motion.Suspended=pause;
                    if(hub.Window!=null)hub.Window.PowerChanged();
                    if(pause&&hub.Dock!=null)hub.Dock.RestMotion();
                }
                bool active=Allowed(p,full||protectedGame||maximized,saving,!failed&&pid!=0&&root!=IntPtr.Zero&&SystemParameters.ClientAreaAnimation);
                // A zero-delay logon task can run before Explorer owns the desktop.
                bool monitor=widgets||p.IslandEnabled||(p.EffectsEnabled||p.AudioBars)&&p.Quality!=0&&p.MotionLevel<2;
                var step=TimeSpan.FromMilliseconds(pid==0?600:monitor&&!sleeping&&!locked?690:8500);
                if(check.Interval!=step)check.Interval=step;
                if(hub.Window!=null)hub.Window.RefreshPerformanceStatus();
                if(!active){Pause(!p.EffectsEnabled||p.Quality==0||saving||full||protectedGame||maximized||DateTime.UtcNow-idle>TimeSpan.FromSeconds(16));return;}

                bool useGpu=p.Quality==EffectField.HighRefresh&&!software;
                if(layers.Count!=0&&(gpuLayers!=useGpu||layers.Any(l=>!l.Uses(p))))Pause(true);
                // Keep each uncovered monitor independent. A covered monitor stops
                // presenting instead of merely hiding a still-running swap chain.
                foreach(var layer in layers.Where(l=>!availableScreens.Any(s=>s.DeviceName==l.DeviceName&&s.WorkingArea==l.Bounds)).ToArray()){
                    layers.Remove(layer);layer.ReleaseGraphics();layer.Hide();layer.Close();
                }
                foreach(var screen in availableScreens)
                    if(!layers.Any(l=>l.DeviceName==screen.DeviceName))
                        layers.Add(new DesktopLayer(p,screen,Array.IndexOf(screens,screen)));
                gpuLayers=useGpu;
                if(layers.Count==0)return;
                long pixels=layers.Sum(layer=>(long)layer.Bounds.Width*layer.Bounds.Height);
                if(gpuLayers){
                    int current=generation;
                    var scene=new SceneOptions(p);
                    try{
                        foreach(var layer in layers)
                            layer.Accelerate(scene,qualityBudget,pixels,error=>Post(()=>{if(layers.Contains(layer))Compatibility(error,current);}),budget.Frames,budget.Density);
                    }catch(Exception error){Compatibility(error,current);return;}
                    EffectiveFps=layers.Max(l=>l.EffectiveRate);
                    EffectiveDensity=layers.Min(l=>l.EffectiveParticles);
                    return;
                }
                foreach(var layer in layers)layer.ConfigureBudget(qualityBudget,pixels,budget.Frames,budget.Density);
                int fastest=layers.Max(layer=>layer.FrameLimit);
                EffectiveFps=fastest;EffectiveDensity=Math.Min(p.Density,Math.Min(budget.Density,RenderBudget.Density(qualityBudget,pixels)));
                if(paint.Running){
                    foreach(var layer in layers){if(layer.IsVisible){layer.SetPace(fastest);layer.PlaceOnDesktop();}else layer.Reveal(fastest);}
                    paint.Start(fastest,p.Quality==EffectField.HighRefresh);return;
                }
                foreach(var layer in layers)layer.Reveal(fastest);
                pointReady=false;down=false;
                paint.Start(fastest,p.Quality==EffectField.HighRefresh);
            }catch(Exception e){Fail(e);}
        }
        void Pause(bool release){
            EffectiveFps=EffectiveDensity=0;
            release|=gpuLayers;
            if(release){generation++;gpuLayers=false;}
            if(paint.Running){idle=DateTime.UtcNow;paint.Stop();}
            foreach(var layer in layers){
                if(release)layer.ReleaseGraphics();
                if(layer.IsVisible){layer.Hide();layer.Field.ClearPointer();}
                if(release)layer.Close();
            }
            if(release)layers.Clear();
        }
        void Draw(double dt){
            try {
                if(hub.Ending||Motion.Suspended||!Motion.Full){Pause(false);return;}

                if(((Fx)hub.P.FxMask&Interactive)!=0){
                    Displays.PointI cursor;bool pressed;
                    if(Displays.Pointer(out cursor,out pressed)){
                        foreach(var layer in layers)layer.Input(cursor,pointReady&&pressed&&!down);
                        pointReady=true;down=pressed;
                    }else{
                        pointReady=false;foreach(var layer in layers)layer.Field.ForgetPointer();
                    }
                }
                foreach(var layer in layers)layer.Step(dt);
            }catch(Exception e){Fail(e);}
        }
        public void Dispose(){
            if(disposed)return;disposed=true;
            check.Stop();paint.Stop();
            SystemEvents.DisplaySettingsChanged-=NewScreen;SystemEvents.UserPreferenceChanged-=Preference;
            SystemEvents.PowerModeChanged-=Power;SystemEvents.SessionSwitch-=Session;
            Pause(true);
        }
    }
}
