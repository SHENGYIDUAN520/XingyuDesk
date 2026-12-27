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
        [DllImport("kernel32.dll")]static extern bool GetSystemPowerStatus(out Power p);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder b,int max);
        [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(PointI p,uint flags);
        [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr h,int type,out uint dx,out uint dy);
        [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectNative r);
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(PointI pt);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint f);
        [DllImport("user32.dll")]static extern bool GetCursorPos(out PointI pt);
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int button);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr h,int key);
        [DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr h,int key,int value);
        static readonly StringBuilder buf=new StringBuilder(100);
        public static bool PowerSaving {
            get{Power p;return GetSystemPowerStatus(out p)&&(p.Saver==1||p.Line==0&&p.Percent<=15);}
        }
        public static int ShellPid {
            get{uint pid=0;var h=GetShellWindow();if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out pid);return (int)pid;}
        }
        public static bool DesktopClass(string s){return s=="Progman"||s=="WorkerW"||s=="SHELLDLL_DefView";}
        static bool DesktopSurface(IntPtr h){
            if(h==IntPtr.Zero)return false;
            int length=GetClassName(h,buf,buf.Capacity);
            return length>0&&DesktopClass(buf.ToString(0,length));
        }
        public static bool DesktopActive(){return DesktopSurface(GetForegroundWindow());}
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
        public static bool Fullscreen(){
            var h=GetForegroundWindow();
            if(h==IntPtr.Zero||DesktopSurface(h))return false;
            RectNative r;if(!GetWindowRect(h,out r))return false;
            return Covers(RectI.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),Screen.FromHandle(h).Bounds);
        }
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

    sealed class DesktopLayer:Window {
        public const int StyleMask=0x20|0x80|0x08000000;
        readonly Screen screen;
        public readonly EffectField Field;
        public readonly RectI Bounds;
        IntPtr handle;
        public DesktopLayer(Prefs settings,Screen target,int index){
            screen=target;Bounds=screen.WorkingArea;Title="星屿 · 桌面特效";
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
                HwndSource.FromHwnd(handle).AddHook(Protect);
            };
        }
        static IntPtr Protect(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x84){handled=true;return new IntPtr(-1);} // HTTRANSPARENT
            if(msg==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            return IntPtr.Zero;
        }
        public bool IsProtected {
            get{return handle!=IntPtr.Zero&&(Displays.GetWindowLong(handle,-20)&StyleMask)==StyleMask&&!Topmost&&!IsHitTestVisible;}
        }
        public void Reveal(){
            bool opening=!IsVisible;double alpha=Opacity;
            if(opening){Opacity=0;Show();}
            // HWND_BOTTOM never promotes the transparent surface over normal applications.
            if(!IsProtected||!Displays.SetWindowPos(handle,new IntPtr(1),Bounds.X,Bounds.Y,Bounds.Width,Bounds.Height,0x0050)){
                Hide();throw new InvalidOperationException("桌面层无法以鼠标穿透方式显示。");
            }
            if(opening)Opacity=alpha;
        }
        public void Input(Displays.PointI cursor,bool click){
            if(!Bounds.Contains(cursor.X,cursor.Y)){Field.ForgetPointer();return;}
            Field.Pointer(new Point((cursor.X-Bounds.Left)*ActualWidth/Math.Max(Bounds.Width,1),(cursor.Y-Bounds.Top)*ActualHeight/Math.Max(Bounds.Height,1)),click);
        }
    }
    sealed class Atmosphere:IDisposable {
        internal const Fx World=Fx.Snow|Fx.Stars|Fx.Petals|Fx.Fireflies|Fx.Aurora|Fx.Trail|Fx.Ripple|Fx.Burst|Fx.Particles|Fx.Silk;
        internal const Fx Interactive=Fx.Trail|Fx.Ripple|Fx.Burst;
        readonly Hub hub;
        readonly List<DesktopLayer> layers=new List<DesktopLayer>();
        readonly DispatcherTimer check=new DispatcherTimer(DispatcherPriority.Background);
        readonly FramePacer paint=new FramePacer();
        readonly Dispatcher dispatcher;
        bool down,pointReady,locked,disposed,failed;
        int shell;
        DateTime idle;
        public static bool Allowed(Prefs p,bool desktop,bool fullscreen,bool saving,bool available){
            return available&&desktop&&!fullscreen&&!saving&&p.EffectsEnabled&&p.Quality>0&&p.MotionLevel==0&&p.FxOpacity>0&&((Fx)p.FxMask&World)!=0;
        }
        public Atmosphere(Hub source){
            hub=source;dispatcher=Dispatcher.CurrentDispatcher;shell=Displays.ShellPid;
            SystemEvents.DisplaySettingsChanged+=NewScreen;
            SystemEvents.UserPreferenceChanged+=Preference;
            SystemEvents.PowerModeChanged+=Power;
            SystemEvents.SessionSwitch+=Session;
            check.Tick+=delegate{Update();};paint.Tick+=Draw;
            check.Interval=TimeSpan.FromSeconds(2);
            check.Start();Configure();
        }
        void Post(Action a){if(!disposed&&!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(delegate{if(!disposed)a();}));}
        void NewScreen(object o,EventArgs e){Post(ResetDisplay);}
        void Preference(object o,UserPreferenceChangedEventArgs e){
            if(e.Category==UserPreferenceCategory.Desktop||e.Category==UserPreferenceCategory.General||e.Category==UserPreferenceCategory.Window)Post(ResetDisplay);
        }
        void Power(object o,PowerModeChangedEventArgs e){Post(delegate{if(e.Mode==PowerModes.Suspend){locked=true;Pause(true);}else{locked=false;Update();}});}
        void Session(object o,SessionSwitchEventArgs e){
            Post(delegate{if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.RemoteDisconnect)locked=true;
                if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.RemoteConnect)locked=false;Update();});
        }
        void ResetDisplay(){
            Pause(true);
            if(hub.Dock!=null&&hub.P.Dock)hub.Dock.Reposition();
            if(hub.Window!=null&&hub.Window.IsVisible)hub.Window.FitScreen();
            Update();
        }
        public void Configure(){
            if(disposed)return;
            failed=false;Pause(true);Update();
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
                bool desktop=Displays.DesktopActive(),saving=locked||Displays.PowerSaving;
                bool full=!desktop&&Displays.Fullscreen();
                bool pause=full||saving;
                if(Motion.Suspended!=pause){
                    Motion.Suspended=pause;
                    if(hub.Window!=null)hub.Window.PowerChanged();
                    if(pause&&hub.Dock!=null)hub.Dock.RestMotion();
                }
                bool active=Allowed(p,desktop,full,saving,!failed&&pid!=0&&SystemParameters.ClientAreaAnimation);
                var step=TimeSpan.FromMilliseconds(p.EffectsEnabled&&p.Quality!=0&&p.MotionLevel==0?690:8500);
                if(check.Interval!=step)check.Interval=step;
                if(!active){Pause(!p.EffectsEnabled||p.Quality==0||saving||full||DateTime.UtcNow-idle>TimeSpan.FromSeconds(16));return;}
                if(paint.Running)return;
                if(layers.Count==0){
                    int index=0;
                    foreach(var screen in Screen.AllScreens)layers.Add(new DesktopLayer(p,screen,index++));
                }
                foreach(var layer in layers)layer.Reveal();
                pointReady=false;down=false;
                paint.Start(EffectField.Fps(p.Quality));
            }catch(Exception e){Fail(e);}
        }
        void Pause(bool release){
            if(paint.Running){idle=DateTime.UtcNow;paint.Stop();}
            foreach(var layer in layers){
                if(layer.IsVisible){layer.Hide();layer.Field.ClearPointer();}
                if(release)layer.Close();
            }
            if(release)layers.Clear();
        }
        void Draw(double dt){
            try {
                if(hub.Ending||!Displays.DesktopActive()||Motion.Suspended||!Motion.Full){Pause(false);return;}

                if(((Fx)hub.P.FxMask&Interactive)!=0){
                    Displays.PointI cursor;bool pressed;
                    if(Displays.Pointer(out cursor,out pressed)){
                        foreach(var layer in layers)layer.Input(cursor,pointReady&&pressed&&!down);
                        pointReady=true;down=pressed;
                    }else{
                        pointReady=false;foreach(var layer in layers)layer.Field.ForgetPointer();
                    }
                }
                foreach(var layer in layers)layer.Field.Step(dt);
            }catch(Exception e){Fail(e);}
        }
        public void Dispose(){
            if(disposed)return;disposed=true;
            check.Stop();paint.Stop();
            SystemEvents.DisplaySettingsChanged-=NewScreen;SystemEvents.UserPreferenceChanged-=Preference;
            SystemEvents.PowerModeChanged-=Power;SystemEvents.SessionSwitch-=Session;
            foreach(var layer in layers)if(layer.IsLoaded)layer.Close();
            layers.Clear();
        }
    }
}
