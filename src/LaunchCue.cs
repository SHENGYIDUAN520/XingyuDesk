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
        readonly Brush[] color=new Brush[5];
        readonly Pen[] lines=new Pen[5];
        readonly RadialGradientBrush glow;
        readonly Pen edge,light;
        static readonly Geometry petal=Shape("M 0,6 C -4,3 -6,-4 -1,-6 L 0,-4.2 L 1,-6 C 6,-4 4,3 0,6 Z");
        static readonly Geometry flare=Shape("M 0,-6 Q .6,-.6 5,0 Q .6,.6 0,6 Q -.6,.6 -5,0 Q -.6,-.6 0,-6 Z");
        static readonly Geometry prism=Shape("M 0,-7 L 3.5,1 L 0,7 L -3.5,1 Z");
        static readonly Point center=new Point(72,72);
        double progress;
        static Geometry Shape(string value){var g=Geometry.Parse(value);g.Freeze();return g;}
        static Pen Stroke(Brush b,double width){
            var p=new Pen(b,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            p.Freeze();return p;
        }
        public LaunchCueArt(int kind,Color tone,bool bright){
            style=kind;IsHitTestVisible=false;
            Color[] colors={tone,UI.Mix(tone,Colors.White,.54),UI.Parse("#91F8FF"),UI.Parse("#FFB0DB"),Colors.White};
            if(kind==5){colors[0]=UI.Parse("#E95584");colors[1]=UI.Parse("#FFBCD8");colors[2]=UI.Parse("#FFE9E8");}
            if(kind==6){colors[2]=UI.Parse("#FFC867");colors[3]=UI.Parse("#FF917B");}
            for(int i=0;i<5;i++){color[i]=UI.Paint(colors[i]);lines[i]=Stroke(color[i],i%2==0?1.5:2.2);}
            glow=new RadialGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(colors[1],bright?200:220),0),
                new GradientStop(UI.Alpha(colors[0],bright?98:127),.43),
                new GradientStop(UI.Alpha(colors[0],0),1)});
            glow.Freeze();edge=Stroke(UI.Paint(UI.Alpha(colors[1],144)),1.05);light=Stroke(Brushes.White,.86);
        }
        internal void Frame(double value){progress=Clamp(value);InvalidateVisual();}
        static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
        static double Ease(double x){return 1-Math.Pow(1-Clamp(x),3);}
        static Point Polar(double a,double radius){return new Point(72+radius*Math.Cos(a),72+radius*Math.Sin(a));}
        static void Stamp(DrawingContext d,Geometry shape,Brush brush,Point at,double x,double y,double angle){
            var m=Matrix.Identity;m.Scale(x,y);m.Rotate(angle);m.Translate(at.X,at.Y);
            var transform=new MatrixTransform(m);transform.Freeze();d.PushTransform(transform);
            d.DrawGeometry(brush,null,shape);d.Pop();
        }
        void Orbit(DrawingContext d,double t){
            for(int i=0;i<3;i++){
                double p=Ease((t-.10*i)/.80),r=23+42*p;
                double a=i*2.09+t*4.8;
                d.PushOpacity(Clamp((1-p)*1.13));
                d.DrawEllipse(null,edge,center,r,r);
                for(int j=0;j<2;j++){
                    double theta=a+j*Math.PI;
                    var dot=Polar(theta,r);
                    d.DrawLine(lines[i],dot,Polar(theta-.21,r));
                    d.DrawEllipse(Brushes.White,null,dot,2.2,2.2);
                }
                d.Pop();
            }
        }
        void Flurry(DrawingContext d,double t,bool petals){
            for(int i=0;i<(petals?13:22);i++){
                double u=Clamp((t-(i%6)*.031)/.8);
                double a=i*2.39996+u*(.7+(i%4)*.20),r=17+(32+4*(i%5))*Ease(u);
                var at=Polar(a,r);
                d.PushOpacity(Math.Sin(Math.PI*u)*.99);
                if(petals){
                    at.Y+=u*u*5;
                    Stamp(d,petal,color[i%3],at,(.93+.42*Math.Cos(u*7+i)),.87+i%4*.12,a*57.3+u*120);
                    d.DrawEllipse(color[0],null,at,.95,.95);
                }else{
                    d.DrawLine(lines[i%4],Polar(a-.09,r-(14+i%5)*(1-u)),at);
                    if(i%4==0)Stamp(d,flare,Brushes.White,at,.85,.85,15);
                    else d.DrawEllipse(color[i%3+1],null,at,1.45,1.45);
                }
                d.Pop();
            }
        }
        void Focus(DrawingContext d,double t){
            double u=Clamp(t/.45),v=Ease((t-.4)/.6);
            for(int i=0;i<12;i++){
                double a=i*Math.PI/6+u*2+v;
                double r=60-24*Ease(u)+v*(i%2==0?24:16);
                Stamp(d,prism,color[i%5],Polar(a,r),.82+.33*(1-u),1.06-.39*v,a*57.3+90);
            }
            double radius=23+v*41;
            d.DrawEllipse(null,light,center,radius,radius);
        }
        void Aurora(DrawingContext d,double t){
            for(int i=0;i<3;i++){
                double theta=t*5.6+i*2.095,baseR=29+23*Ease(t);
                var g=new StreamGeometry();
                using(var path=g.Open()){
                    for(int j=0;j<=22;j++){
                        double u=j/22d,angle=theta-(1-u)*2.65;
                        var pt=Polar(angle,baseR-10+u*11+5*Math.Sin(3*angle+t*6));
                        if(j==0)path.BeginFigure(pt,true,true);else path.LineTo(pt,true,true);
                    }
                    for(int j=22;j>=0;j--){
                        double u=j/22d,angle=theta-(1-u)*2.65;
                        path.LineTo(Polar(angle,baseR-10+u*11+5*Math.Sin(3*angle+t*6)-4.6*Math.Sin(u*Math.PI)),true,true);
                    }
                }
                g.Freeze();d.DrawGeometry(color[i+1],null,g);
                Stamp(d,flare,color[4],Polar(theta,baseR+1+5*Math.Sin(3*theta+t*6)),1.1,1.1,10);
            }
        }
        void Echo(DrawingContext d,double t){
            for(int i=0;i<3;i++){
                double u=Clamp((t-.11*i)/.76);
                if(u==0||u==1)continue;
                double r=22+43*Ease(u),offset=(i%2==0?1:-1)*u*45;
                d.PushOpacity(Math.Sin(Math.PI*u));
                for(int n=0;n<6;n++){
                    double a=(offset+60*n-90)*Math.PI/180;
                    var at=Polar(a,r);
                    d.DrawLine(lines[i+1],at,Polar(a+Math.PI/3,r));
                    d.DrawEllipse(color[i+1],null,at,2,2);
                }
                d.Pop();
            }
        }
        protected override void OnRender(DrawingContext d){
            if(ActualWidth<1||ActualHeight<1)return;
            d.PushTransform(new ScaleTransform(ActualWidth/144,ActualHeight/144));
            double t=progress;
            d.PushOpacity(Clamp((1-t)*1.42));
            double radius=52+18*Ease(t*2);
            d.DrawEllipse(glow,null,center,radius,radius);
            if(style==0)Orbit(d,t);
            else if(style==1||style==5)Flurry(d,t,style==5);
            else if(style==2)Focus(d,t);
            else if(style==4)Aurora(d,t);
            else Echo(d,t);
            d.Pop();d.Pop();
        }
    }
    sealed class LaunchCuePanel:Grid {
        readonly LaunchCueArt art;
        readonly ScaleTransform iconScale=new ScaleTransform(1,1);
        readonly RotateTransform iconSpin=new RotateTransform();
        readonly TranslateTransform iconLift=new TranslateTransform();
        readonly int kind;
        public LaunchCuePanel(FrameworkElement icon,int style,Color accent,bool bright){
            Width=144;Height=144;IsHitTestVisible=false;kind=style;
            art=new LaunchCueArt(style,accent,bright);Children.Add(art);
            var canvas=new Canvas();Children.Add(canvas);
            icon.Width=54;icon.Height=54;icon.RenderTransformOrigin=new Point(.5,.5);
            var tx=new TransformGroup();tx.Children.Add(iconScale);tx.Children.Add(iconSpin);tx.Children.Add(iconLift);icon.RenderTransform=tx;
            Canvas.SetLeft(icon,45);Canvas.SetTop(icon,45);canvas.Children.Add(icon);
            Frame(0);
        }
        internal void Frame(double t){
            t=Math.Max(0,Math.Min(1,t));art.Frame(t);
            double rise=1-Math.Pow(1-Math.Min(t/.46,1),3);
            double spring=Math.Sin(Math.PI*Math.Min(1,t/.46));
            double release=Math.Pow(Math.Max(0,(t-.69)/.31),2);
            iconScale.ScaleX=iconScale.ScaleY=.61+.39*rise+.17*spring-.31*release;
            iconLift.Y=9-15*rise-7*release+4*Math.Sin(Math.PI*t);
            iconSpin.Angle=(kind==5?-1:1)*((1-rise)*11-spring*3);
            Opacity=Math.Min(Math.Min(1,t/.095),Math.Max(0,(1-t)/.27));
        }
    }
    // Gallery previews have no window, application launch or desktop side effects.
    sealed class LaunchSample:Viewbox {
        readonly LaunchCuePanel panel;
        readonly double rest;
        readonly FramePacer pulse=new FramePacer();
        double progress;
        public LaunchSample(int style){
            Height=92;Stretch=Stretch.Uniform;IsHitTestVisible=false;
            Child=panel=new LaunchCuePanel(Icons.Image(Icons.Logo,54),style,UI.Parse(UI.AccentHex),UI.IsLightPalette);
            rest=style==2?.08:style==0?.21:style==5?.44:.32;
            panel.Frame(rest);
            pulse.Tick+=delegate(double dt){
                progress+=dt/.76;
                if(progress>=1||!IsVisible||!Motion.Full){Rest();return;}
                panel.Frame(progress);
            };
            Unloaded+=delegate{Rest();};
        }
        public void Play(){
            if(!IsVisible||!Motion.Full||pulse.Running)return;
            progress=0;bool high=Motion.Quality==EffectField.HighRefresh;
            pulse.Start(high?Motion.RateFor(this):60,high);
        }
        void Rest(){pulse.Stop();panel.Frame(rest);}
    }
    sealed class LaunchCueWindow:Window {
        readonly LaunchCuePanel panel;
        readonly FramePacer timer=new FramePacer();
        readonly Stopwatch clock=new Stopwatch();
        readonly Prefs prefs;
        readonly int duration;
        long checkAt;
        internal int FrameRate{get;private set;}
        IntPtr hwnd;
        public bool Finished {get;private set;}
        public bool IsProtected {get{return hwnd!=IntPtr.Zero&&(Displays.GetWindowLong(hwnd,-20)&DesktopLayer.StyleMask)==DesktopLayer.StyleMask&&!ShowInTaskbar&&!IsHitTestVisible;}}
        internal LaunchCueWindow(Prefs p,FrameworkElement icon,int style){
            prefs=p;Title="星屿 · 应用启动动画";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
            Topmost=true;Focusable=false;IsHitTestVisible=false;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=144;Height=144;duration=Math.Max(400,Math.Min(960,(int)(640*100d/Math.Max(60,Math.Min(160,Motion.Speed)))));
            panel=new LaunchCuePanel(icon,style,UI.Parse(UI.AccentHex),UI.IsLightPalette);
            Content=new Viewbox{Child=panel,Stretch=Stretch.Uniform};
            timer.Tick+=delegate{
                double elapsed=clock.Elapsed.TotalMilliseconds;
                if(elapsed>=duration||!Motion.Full||!prefs.AppLaunchAnimation){Close();return;}
                if(elapsed>=checkAt){
                    if(Displays.PowerSaving||Displays.Fullscreen()){Close();return;}
                    checkAt=(long)elapsed+80;
                }
                panel.Frame(elapsed/duration);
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
        internal static RectI Place(RectI area,PointI point,double dpi,int size=100){
            int edge=Math.Max(1,(int)Math.Round(144*dpi*Math.Max(80,Math.Min(150,size))/100d));
            int w=Math.Min(area.Width,edge),h=Math.Min(area.Height,edge);
            int gap=(int)Math.Round(19*dpi);
            int x=Math.Max(area.Left,Math.Min(area.Right-w,point.X-w/2));
            int y=point.Y-h-gap;if(y<area.Top)y=point.Y+gap;
            y=Math.Max(area.Top,Math.Min(area.Bottom-h,y));return new RectI(x,y,w,h);
        }
        public void Begin(){
            var screen=Displays.ScreenFor(-1,true);var dpi=Displays.Scale(screen);var at=System.Windows.Forms.Cursor.Position;
            var bounds=Place(screen.WorkingArea,at,dpi,prefs.AppLaunchScale);
            Width=bounds.Width/dpi;Height=bounds.Height/dpi;Left=bounds.Left/dpi;Top=bounds.Top/dpi;
            Show();Displays.Position(this,bounds,dpi);
            if(!IsProtected){Close();return;}
            bool high=prefs.Quality==EffectField.HighRefresh;
            int native=EffectField.Fps(EffectField.HighRefresh,Displays.RefreshRate(screen));
            FrameRate=high?native:Math.Min(native,prefs.Quality==1?30:60);
            clock.Start();timer.Start(FrameRate,high);
        }
    }
    sealed class LaunchCue:IDisposable {
        public static readonly string[] Styles={"引力光环","星尘流光","晶体聚合","随机轮换","极光丝带","绯樱飞舞","棱镜回响"};
        public static readonly int[] Choices={0,1,2,4,5,6};
        readonly Random random=new Random();
        readonly int[] bag=(int[])Choices.Clone();
        int last=-1,next=Choices.Length;
        internal static int Normalize(int style){return style>=0&&style<Styles.Length?style:3;}
        internal int Choose(int value){
            int style=Normalize(value);
            if(style!=3){next=bag.Length;return last=style;}
            if(next==bag.Length){
                for(int i=bag.Length-1;i>0;i--){
                    int j=random.Next(i+1),v=bag[i];bag[i]=bag[j];bag[j]=v;
                }
                if(bag[0]==last){int v=bag[0];bag[0]=bag[1];bag[1]=v;}
                next=0;
            }
            return last=bag[next++];
        }
        LaunchCueWindow window;
        internal LaunchCueWindow Active {get{return window;}}
        internal static bool Allowed(Prefs p,bool full,bool power,bool fullscreen){return p.AppLaunchAnimation&&full&&!power&&!fullscreen;}
        public bool Show(Prefs p,Entry entry){
            if(!Allowed(p,Motion.Full,Displays.PowerSaving,Displays.Fullscreen()))return false;
            Close();
            int style=Choose(p.AppLaunchStyle);
            var cue=new LaunchCueWindow(p,entry==null?Icons.Image(Icons.Logo,54):Icons.For(entry,54),style);
            window=cue;cue.Closed+=delegate{if(window==cue)window=null;};
            try{cue.Begin();return !cue.Finished;}catch{cue.Close();throw;}
        }
        public void Close(){var old=window;window=null;if(old!=null&&!old.Finished)old.Close();}
        public void Dispose(){Close();}
    }
}
