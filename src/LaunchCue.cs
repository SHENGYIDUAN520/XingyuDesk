using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;
using RectI=System.Drawing.Rectangle;
using PointI=System.Drawing.Point;

namespace Xingyu {
    // A compact, one-shot visual only. No startup delay, desktop capture, input hook or idle render loop.
    sealed class LaunchCueArt:FrameworkElement {
        readonly int style;
        readonly Color accent;
        readonly bool light;
        double progress;
        public LaunchCueArt(int kind,Color tone,bool bright){style=kind;accent=tone;light=bright;IsHitTestVisible=false;}
        internal void Frame(double value){progress=Math.Max(0,Math.Min(1,value));InvalidateVisual();}
        static Brush B(Color c){return UI.Paint(c);}
        static Pen P(Color c,double width){return new Pen(B(c),width);}
        protected override void OnRender(DrawingContext d){
            if(ActualWidth<1||ActualHeight<1)return;
            d.PushTransform(new ScaleTransform(ActualWidth/144,ActualHeight/144));
            double t=progress,fade=Math.Max(0,1-t),smooth=1-Math.Pow(1-t,3);
            Color glow=UI.Mix(accent,Colors.White,.26);
            var center=new Point(72,72);
            var halo=new RadialGradientBrush(UI.Alpha(glow,(int)((light?105:140)*fade)),UI.Alpha(glow,0));
            d.DrawEllipse(halo,null,center,68,68);
            if(style==0){
                for(int i=0;i<3;i++){
                    double phase=(t+i*.22)%1,r=24+38*phase;
                    d.DrawEllipse(null,P(UI.Alpha(glow,(int)(175*(1-phase)*fade)),1.1+i*.5),center,r,r);
                }
                for(int i=0;i<8;i++){
                    double angle=(i*.785+t*2.2),r=27+32*smooth;
                    var pt=new Point(center.X+r*Math.Cos(angle),center.Y+r*Math.Sin(angle));
                    d.DrawEllipse(B(UI.Alpha(glow,(int)(220*fade))),null,pt,i%2==0?1.9:1,i%2==0?1.9:1);
                }
            }else if(style==1){
                for(int i=0;i<14;i++){
                    double phase=(t*1.3+i*.07)%1,angle=i*2.39996+t*2.4,r=25+38*phase;
                    var c=UI.Mix(glow,UI.Parse(i%2==0?"#80DFFF":"#FFC4D8"),.45);
                    var head=new Point(center.X+r*Math.Cos(angle),center.Y+r*Math.Sin(angle));
                    var tail=new Point(center.X+(r-10-i%4*2)*Math.Cos(angle-.23),center.Y+(r-10-i%4*2)*Math.Sin(angle-.23));
                    d.DrawLine(P(UI.Alpha(c,(int)(190*(1-phase)*fade)),i%3==0?2:1),tail,head);
                    d.DrawEllipse(B(UI.Alpha(c,(int)(220*fade))),null,head,1.5,1.5);
                }
            }else{
                // Orbiting shards gather into the icon, then release a soft pulse.
                double radius=t<.42?62-35*(t/.42):27+34*((t-.42)/.58);
                for(int i=0;i<12;i++){
                    double angle=i*Math.PI/6+t*4;
                    var a=new Point(center.X+radius*Math.Cos(angle),center.Y+radius*Math.Sin(angle));
                    var b=new Point(center.X+(radius+5)*Math.Cos(angle+.15),center.Y+(radius+5)*Math.Sin(angle+.15));
                    d.DrawLine(P(UI.Alpha(glow,(int)(215*fade)),i%3==0?2.3:1.2),a,b);
                }
                d.DrawEllipse(null,P(UI.Alpha(glow,(int)(190*fade)),1.6),center,radius,radius);
            }
            d.Pop();
        }
    }
    sealed class LaunchCuePanel:Grid {
        readonly LaunchCueArt art;
        readonly ScaleTransform iconScale=new ScaleTransform(1,1);
        readonly TranslateTransform iconLift=new TranslateTransform();
        public LaunchCuePanel(FrameworkElement icon,int style,Color accent,bool bright){
            Width=144;Height=144;IsHitTestVisible=false;
            art=new LaunchCueArt(style,accent,bright);Children.Add(art);
            var canvas=new Canvas();Children.Add(canvas);
            icon.Width=54;icon.Height=54;icon.RenderTransformOrigin=new Point(.5,.5);
            var tx=new TransformGroup();tx.Children.Add(iconScale);tx.Children.Add(iconLift);icon.RenderTransform=tx;
            Canvas.SetLeft(icon,45);Canvas.SetTop(icon,45);canvas.Children.Add(icon);
            Frame(0);
        }
        internal void Frame(double t){
            t=Math.Max(0,Math.Min(1,t));art.Frame(t);
            double bounce=t<.32?Math.Sin(t/.32*Math.PI)*.13:0;
            iconScale.ScaleX=iconScale.ScaleY=.89+.11*Math.Min(1,t/.20)+bounce;
            iconLift.Y=-7*Math.Sin(t*Math.PI);
            Opacity=t<.11?.17+.83*t/.11:t>.72?Math.Max(0,(1-t)/.28):1;
        }
    }
    sealed class LaunchCueWindow:Window {
        readonly LaunchCuePanel panel;
        readonly DispatcherTimer timer;
        readonly Stopwatch clock=new Stopwatch();
        readonly Prefs prefs;
        readonly int duration;
        IntPtr hwnd;
        public bool Finished {get;private set;}
        public bool IsProtected {get{return hwnd!=IntPtr.Zero&&(Displays.GetWindowLong(hwnd,-20)&DesktopLayer.StyleMask)==DesktopLayer.StyleMask&&!ShowInTaskbar&&!IsHitTestVisible;}}
        internal LaunchCueWindow(Prefs p,FrameworkElement icon,int style){
            prefs=p;Title="星屿 · 应用启动动画";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
            Topmost=true;Focusable=false;IsHitTestVisible=false;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=144;Height=144;duration=Math.Max(420,Math.Min(900,(int)(650*100d/Math.Max(60,Math.Min(160,Motion.Speed)))));
            panel=new LaunchCuePanel(icon,style,UI.Parse(UI.AccentHex),UI.IsLightPalette);Content=panel;
            timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1000d/30)};
            timer.Tick+=delegate{
                if(clock.ElapsedMilliseconds>=duration||!Motion.Full||!prefs.AppLaunchAnimation||Displays.PowerSaving||Displays.Fullscreen()){Close();return;}
                panel.Frame(clock.ElapsedMilliseconds/(double)duration);
            };
            SourceInitialized+=delegate{
                hwnd=new WindowInteropHelper(this).Handle;
                Displays.SetWindowLong(hwnd,-20,(Displays.GetWindowLong(hwnd,-20)|DesktopLayer.StyleMask)&~0x40000);
                HwndSource.FromHwnd(hwnd).AddHook(Protect);
            };
            Closed+=delegate{timer.Stop();clock.Stop();Finished=true;};
        }
        static IntPtr Protect(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x84){handled=true;return new IntPtr(-1);}if(msg==0x21){handled=true;return new IntPtr(3);}return IntPtr.Zero;
        }
        internal static RectI Place(RectI area,PointI point,double dpi){
            int w=Math.Min(area.Width,Math.Max(1,(int)Math.Round(144*dpi)));
            int h=Math.Min(area.Height,Math.Max(1,(int)Math.Round(144*dpi)));
            int gap=(int)Math.Round(19*dpi);
            int x=Math.Max(area.Left,Math.Min(area.Right-w,point.X-w/2));
            int y=point.Y-h-gap;if(y<area.Top)y=point.Y+gap;
            y=Math.Max(area.Top,Math.Min(area.Bottom-h,y));return new RectI(x,y,w,h);
        }
        public void Begin(){
            var screen=Displays.ScreenFor(-1,true);var dpi=Displays.Scale(screen);var at=System.Windows.Forms.Cursor.Position;
            var bounds=Place(screen.WorkingArea,at,dpi);
            Width=bounds.Width/dpi;Height=bounds.Height/dpi;Left=bounds.Left/dpi;Top=bounds.Top/dpi;
            Show();Displays.Position(this,bounds,dpi);
            if(!IsProtected){Close();return;}
            clock.Start();timer.Start();
        }
    }
    sealed class LaunchCue:IDisposable {
        public static readonly string[] Styles={"光环跃迁","星尘流光","能量聚合","随机启动"};
        readonly Random random=new Random();
        int last=-1;
        LaunchCueWindow window;
        internal LaunchCueWindow Active {get{return window;}}
        internal static bool Allowed(Prefs p,bool full,bool power,bool fullscreen){return p.AppLaunchAnimation&&full&&!power&&!fullscreen;}
        public bool Show(Prefs p,Entry entry){
            if(!Allowed(p,Motion.Full,Displays.PowerSaving,Displays.Fullscreen()))return false;
            Close();
            int style=Math.Max(0,Math.Min(3,p.AppLaunchStyle));
            if(style==3){style=random.Next(3);if(style==last)style=(style+1+random.Next(2))%3;}
            last=style;
            var cue=new LaunchCueWindow(p,entry==null?Icons.Image(Icons.Logo,54):Icons.For(entry,54),style);
            window=cue;cue.Closed+=delegate{if(window==cue)window=null;};
            try{cue.Begin();return !cue.Finished;}catch{cue.Close();throw;}
        }
        public void Close(){var old=window;window=null;if(old!=null&&!old.Finished)old.Close();}
        public void Dispose(){Close();}
    }
}