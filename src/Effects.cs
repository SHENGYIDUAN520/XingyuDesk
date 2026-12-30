using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace Xingyu {
    // A display mode is read-only. Independent flip chains follow each active monitor.
    // The CPU fallback keeps its low pixel budget even when the saved quality is High.
    static class RenderBudget {
        public const int DesktopMax=240,BackgroundMax=30,SoftwareMax=60;
        public static int Fps(int quality,int refresh,bool desktop,long pixels){
            if(quality==EffectField.HighRefresh)
                return Math.Min(desktop?DesktopMax:BackgroundMax,EffectField.Fps(quality,refresh));
            return SoftwareFps(quality,refresh,desktop,pixels);
        }
        public static int SoftwareFps(int quality,int refresh,bool desktop,long pixels){
            int raw=EffectField.Fps(quality,refresh);
            if(raw==0)return 0;
            int cap=desktop?SoftwareMax:BackgroundMax;
            if(pixels>0)cap=Math.Min(cap,Math.Max(10,(int)((desktop?160000000d:90000000d)/pixels)));
            return Math.Min(raw,cap);
        }
        internal static double Scale(long pixels,int hz){
            // Allocate bandwidth to frame cadence first. The compositor scales the
            // premultiplied layer, never the user's desktop, UI or cursor positions.
            if(pixels<=0||hz<=0)return 1;
            return Math.Max(.33,Math.Min(1,Math.Sqrt(540000000d/(pixels*hz))));
        }
        public static int Density(bool desktop,long pixels){
            int cap=desktop?65:48;
            if(pixels>5000000)cap=Math.Min(cap,desktop?50:35);
            if(pixels>8000000)cap=Math.Min(cap,desktop?42:30);
            return cap;
        }
        public static int PreviewFps(int quality,int refresh){return EffectField.Fps(quality,refresh);}
    }
    // One deterministic drawing engine is shared by the live preview, desktop surfaces and tests.
    // Fixed seeds keep particle identities stable during changes in density or frame rate.
    sealed partial class EffectField:FrameworkElement {
        partial void FramePainted();
        struct Dot {public double X,Y,Phase,Depth,Drift,Size,Turn;}
        struct Spark {public double X,Y,Age,DX,DY,Life,Size;public Fx Kind;}
        readonly Dot[] seeds=new Dot[430];
        readonly Spark[] sparks=new Spark[100];
        readonly Prefs p;
        readonly bool preview;
        readonly Random rng;
        double time;
        int next;
        public int DensityLimit=100;
        internal int Paints;
        internal Action InputReceived;
        internal double FrameTime{get{return time;}}
        internal int EffectiveDensity{get{return Math.Min(p.Density,DensityLimit);}}
        Point previous=new Point(-100,-100);
        string palette="";
        SolidColorBrush white,ice,star,accent,softPink,petal,pinkFold;
        RadialGradientBrush bloom,snowGlow,greenGlow;
        LinearGradientBrush ribbon,comet,polar;
        Pen edge,flake,streak,silk,rain,rim;
        readonly Brush[] snowFillCache=new Brush[430]; readonly Pen[] snowPenCache=new Pen[430];
        RectangleGeometry previewClip; Size previewClipSize;
        static readonly Geometry flower=Shape("M 0,0 C -6,-1 -11,-8 -6,-11 L -4,-9 L -4,-12 Q 5,-11 0,0 Z");
        static readonly Geometry fold=Shape("M 0,0 Q -7,-4 -6,-11 L -4,-9 Q -1,-7 0,0 Z");
        static readonly Geometry glint=Shape("M 0,-5 C .48,-1.1 .94,-.38 4,0 Q .44,.51 0,5 Q -.44,.51 -4,0 Q -.44,-.51 0,-5 Z");
        static readonly Geometry snow=Shape("M 0,-4.3 V 4.3 M -3.8,-2.2 L 3.8,2.2 M 3.8,-2.2 L -3.8,2.2 M -1,-3 L 0,-2.4 L 1,-3 M -1,3 L 0,2.4 L 1,3");
        static Geometry Shape(string value){var g=Geometry.Parse(value);g.Freeze();return g;}
        static RadialGradientBrush Glow(Color c,byte a){
            var b=new RadialGradientBrush(UI.Alpha(c,a),UI.Alpha(c,0));b.Freeze();return b;
        }
        static double Unit(double n){return n-Math.Floor(n);}
        static double Wave(double n){return .5+.5*Math.Sin(n);}
        static Pen Stroke(Brush b,double w){var pen=new Pen(b,w);pen.Freeze();return pen;}
        public EffectField(Prefs settings,bool sample,int seed){
            p=settings;preview=sample;rng=new Random(7103+seed);
            for(int i=0;i<seeds.Length;i++)seeds[i]=new Dot{
                X=rng.NextDouble(),Y=rng.NextDouble(),Phase=rng.NextDouble()*6.28,
                Depth=.18+i%3*.32+rng.NextDouble()*.17,Drift=rng.NextDouble()*2-1,
                Size=.52+rng.NextDouble()*.72,Turn=.3+rng.NextDouble()*1.7};
            IsHitTestVisible=sample;ClipToBounds=true;
            if(sample){
                MouseMove+=delegate(object o,MouseEventArgs e){if(Motion.Full)PreviewInput(e.GetPosition(this),false);};
                MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){if(Motion.Full)PreviewInput(e.GetPosition(this),true);};
                MouseLeave+=delegate{ForgetPointer();};
            }
        }
        internal void PreviewInput(Point at,bool click){
            if(!IsHitTestVisible)return;
            Pointer(at,click);
            if(InputReceived!=null)InputReceived();
        }
        public void ForgetPointer(){previous=new Point(-100,-100);}
        void SetColors(){
            if(palette==p.ParticleColor&&bloom!=null)return;
            palette=p.ParticleColor;
            Array.Clear(snowFillCache,0,snowFillCache.Length);Array.Clear(snowPenCache,0,snowPenCache.Length);
            var c=UI.Parse(UI.Hex(palette,"#98DFFF"));
            white=UI.Paint(Colors.White);ice=UI.Paint(UI.Mix(c,Colors.White,.79));star=UI.Paint(UI.Mix(c,Colors.White,.33));accent=UI.Paint(c);
            softPink=UI.Paint(UI.Mix(UI.Parse("#FFF0F6"),c,.075));petal=UI.Paint(UI.Mix(UI.Parse("#FFAECE"),c,.18));pinkFold=UI.Paint(UI.Parse("#E07AA8"));
            bloom=Glow(c,192);snowGlow=Glow(Colors.White,219);greenGlow=Glow(UI.Mix(UI.Parse("#B7FF81"),c,.42),226);
            edge=Stroke(ice,1.45);flake=Stroke(white,1.0);
            var drops=new LinearGradientBrush(UI.Alpha(c,0),UI.Alpha(UI.Mix(c,Colors.White,.42),215),90);
            drops.Freeze();rain=Stroke(drops,1.2);
            var shell=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(Colors.White,240),0),new GradientStop(UI.Alpha(c,185),.42),
                new GradientStop(UI.Alpha(UI.Parse("#FFC4EB"),218),1)},70);
            shell.Freeze();rim=Stroke(shell,1.35);
            comet=new LinearGradientBrush(UI.Alpha(Colors.White,252),UI.Alpha(c,0),-18);comet.Freeze();streak=Stroke(comet,1.8);
            ribbon=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(c,0),0),new GradientStop(UI.Alpha(c,155),.33),
                new GradientStop(UI.Alpha(Colors.White,83),.55),new GradientStop(UI.Alpha(c,0),1)},8);
            ribbon.Freeze();silk=Stroke(ribbon,1.35);
            polar=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(c,0),0),new GradientStop(UI.Alpha(c,77),.34),
                new GradientStop(UI.Alpha(UI.Mix(UI.Parse("#64FFCC"),c,.42),171),.75),
                new GradientStop(UI.Alpha(c,17),.93),new GradientStop(UI.Alpha(c,0),1)},90);
            polar.Freeze();
        }
        public const int HighRefresh=4, MaxFps=240;
        public static int Fps(int quality,int refreshHz=MaxFps){
            if(quality==HighRefresh)return refreshHz<=1?60:Math.Min(MaxFps,refreshHz);
            return quality==3?36:quality==2?24:quality==1?15:0;
        }
        public int LiveSparks{get{int n=0;foreach(var s in sparks)if(s.Life>s.Age)n++;return n;}}
        public void Pointer(Point at,bool click){
            if(click&&Power(Fx.Ripple)>0)SparkAt(at,Fx.Ripple,0,0,.70,1);
            if(click&&Power(Fx.Burst)>0){
                int n=6+EffectiveDensity/8;
                for(int i=0;i<n;i++){
                    double a=i*6.283/n+rng.NextDouble()*.26,f=35+rng.NextDouble()*106;
                    SparkAt(at,Fx.Burst,f*Math.Cos(a),f*Math.Sin(a),.4+rng.NextDouble()*.53,1+rng.NextDouble()*2);
                }
            }
            if(Power(Fx.Trail)>0&&(at-previous).Length>3){
                int count=previous.X<0?1:Math.Min(5,1+(int)((at-previous).Length/11));
                for(int i=0;i<count;i++){
                    Point origin=at+(previous-at)*(i/(double)count);
                    SparkAt(origin,Fx.Trail,rng.NextDouble()*21-10,-9-rng.NextDouble()*24,.28+rng.NextDouble()*.36,.6+rng.NextDouble()*1.65);
                }
                // Accumulate short movements between emissions on fast displays.
                previous=at;
            }
        }
        void SparkAt(Point at,Fx key,double dx,double dy,double life,double radius){
            sparks[next]=new Spark{Kind=key,X=at.X,Y=at.Y,DX=dx,DY=dy,Life=life,Size=radius};
            next=(next+1)%sparks.Length;
        }
        public void Step(double elapsed){
            double dt=Math.Max(0,Math.Min(.13,elapsed))*(.23+p.Speed*.014);
            time+=dt;
            for(int i=0;i<sparks.Length;i++)if(sparks[i].Age<sparks[i].Life)sparks[i].Age+=dt;
            InvalidateVisual();
        }
        internal void Still(double t){time=t;InvalidateVisual();}
        internal void ClearPointer(){Array.Clear(sparks,0,sparks.Length);ForgetPointer();}
        double Power(Fx key){return p.Has(key)?p.Strength(key)*.01:0;}
        double Density(double w,double h){
            double factor=p.Quality==1?.48:p.Quality==3?1.27:.84;
            double area=preview?.85:Math.Min(2.2,Math.Max(.58,w*h/1600000));
            return factor*area*(.2+EffectiveDensity*.017);
        }
        protected override void OnRender(DrawingContext d){
            double w=ActualWidth,h=ActualHeight;
            if(w<1||h<1)return;
            if(preview)d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
            SetColors();
            if(preview){
                var size=new Size(w,h);
                if(previewClip==null||previewClipSize!=size){
                    previewClipSize=size;previewClip=new RectangleGeometry(new Rect(0,0,w,h),17,17);previewClip.Freeze();
                }
                d.PushClip(previewClip);
            }
            double opacity=Math.Max(0,Math.Min(1,p.FxOpacity*.01));bool blend=opacity<1;if(blend)d.PushOpacity(opacity);
            double density=Density(w,h);
            if(Power(Fx.Aurora)>0)Curtains(d,w,h,density);
            if(Power(Fx.Silk)>0)Light(d,w,h);
            double scale=preview?.78:Math.Max(.9,Math.Min(1.45,w/1720));
            if(Power(Fx.Stars)>0)Stars(d,w,h,scale,density);
            if(Power(Fx.Particles)>0)Floaters(d,w,h,scale,density,false);
            if(Power(Fx.Fireflies)>0)Floaters(d,w,h,scale,density,true);
            if(Power(Fx.Snow)>0)Winter(d,w,h,scale,density);
            if(Power(Fx.Petals)>0)Sakura(d,w,h,scale,density);
            if(Power(Fx.Rain)>0)Weather(d,w,h,scale,density,false);
            if(Power(Fx.Bubbles)>0)Weather(d,w,h,scale,density,true);
            Flecks(d);
            if(blend)d.Pop();if(preview){d.Pop();Paints++;}FramePainted();
        }
        static void Stamp(DrawingContext d,Point pos,Geometry g,Brush b,Pen pen,double sx,double sy,double degrees){
            var m=Matrix.Identity;m.Scale(sx,sy);m.Rotate(degrees);m.Translate(pos.X,pos.Y);
            var x=new MatrixTransform(m);x.Freeze();d.PushTransform(x);d.DrawGeometry(b,pen,g);d.Pop();
        }
        static Brush WithOpacity(Brush source,double alpha){
            var brush=source.Clone();brush.Opacity*=alpha;brush.Freeze();return brush;
        }
        void Winter(DrawingContext d,double w,double h,double k,double density){
            int count=Math.Min(seeds.Length,(int)(density*126));double wind=Math.Sin(time*.36);
            double power=Power(Fx.Snow);bool blend=power<1;if(blend)d.PushOpacity(power);
            for(int i=0;i<count;i++){
                var s=seeds[i];double depth=s.Depth;
                double y=Unit(s.Y+(21+depth*69)*time/(h+48))*(h+48)-24;
                double sway=23*Math.Sin(time*s.Turn*.76+s.Phase)+wind*31;
                double x=Unit(s.X+(sway+time*(7+16*depth))/(w+60))*(w+60)-30;
                double focus=.66+.34*Wave(time*.46+s.Phase);
                double r=k*(.52+depth*2.28)*s.Size*focus;
                Point f=new Point(x,y);
                // Depth is fixed for each seed. Bake opacity into immutable brushes and
                // pens instead of allocating one compositor opacity layer per snowflake.
                double alpha=.29+depth*.67;
                if(i%6==2){
                    if(snowPenCache[i]==null)snowPenCache[i]=Stroke(WithOpacity(white,alpha),1.0);
                    Stamp(d,f,snow,null,snowPenCache[i],r*.51,r*.51,24*time*s.Drift);
                }else{
                    bool glow=i%5==0||depth<.3;
                    var brush=snowFillCache[i];
                    if(brush==null)snowFillCache[i]=brush=WithOpacity(glow?(Brush)snowGlow:ice,alpha);
                    double radius=glow?2.1*r:r;
                    d.DrawEllipse(brush,null,f,radius,radius);
                }
            }
            if(blend)d.Pop();
        }
        void Sakura(DrawingContext d,double w,double h,double k,double density){
            int count=Math.Min(seeds.Length,(int)(density*46));
            d.PushOpacity(Power(Fx.Petals));
            for(int i=0;i<count;i++){
                var s=seeds[i+10];double v=18+48*s.Depth;
                double y=Unit(s.Y+time*v/(h+60))*(h+60)-30;
                double x=Unit(s.X+(time*27+47*Math.Sin(time*.74+s.Phase)+13*Math.Sin(time*.38+s.Y))/(w+80))*(w+80)-40;
                double spin=Math.Cos(s.Phase+time*(1.15+s.Depth));
                double r=k*(.44+.89*s.Depth)*s.Size;
                double angle=s.Phase*57+32*Math.Sin(time+s.Phase)+s.Drift*time*48;
                Point pt=new Point(x,y);
                d.PushOpacity(.5+.49*s.Depth);
                Stamp(d,pt,flower,i%3==1?softPink:petal,null,r*spin,r,angle);
                Stamp(d,pt,fold,spin<0?pinkFold:softPink,null,r*spin,r,angle);
                d.Pop();
            }
            d.Pop();
        }
        void Stars(DrawingContext d,double w,double h,double k,double density){
            int count=Math.Min(seeds.Length,(int)(density*111));
            d.PushOpacity(Power(Fx.Stars));
            for(int i=0;i<count;i++){
                var s=seeds[i];
                double glow=.19+.80*Wave(time*(.63+s.Turn)+s.Phase);
                double x=Unit(s.X+time*.0016*s.Depth)*w,y=s.Y*h+Math.Sin(time*.44+s.Phase)*3;
                double r=k*(.31+s.Size*.89);
                var pos=new Point(x,y);
                d.PushOpacity(glow);
                if(i%7==0){
                    d.DrawEllipse(bloom,null,pos,9*r,9*r);
                    Stamp(d,pos,glint,white,null,r*(.82+glow*.24),r,5);
                }else d.DrawEllipse(i%3==0?white:star,null,pos,r,r);
                d.Pop();
            }
            for(int i=0;i<(density>1.1?4:2);i++){
                double span=preview?1.38:1.68;
                double phase=Unit((time+i*3.39+.16)/(6.7+1.28*i))*(6.7+1.28*i)/span;
                if(phase>=1)continue;
                double x=(.67+.27*Math.Sin(i*1.8+1.2))*w-phase*(preview?285:502);
                double y=.05*h+(i%3)*h*.18+phase*(preview?95:167);
                var pt=new Point(x,y);double length=preview?85:162*k;
                d.PushOpacity(Math.Sin(Math.PI*phase));
                d.DrawLine(streak,pt,new Point(x+length,y-length*.333));
                d.DrawEllipse(bloom,null,pt,11*k,11*k);
                d.DrawEllipse(white,null,pt,2.2*k,2.2*k);d.Pop();
            }
            d.Pop();
        }
        void Floaters(DrawingContext d,double w,double h,double k,double density,bool forest){
            int count=Math.Min(340,(int)(density*(forest?54:77)));
            d.PushOpacity(Power(forest?Fx.Fireflies:Fx.Particles));
            for(int i=0;i<count;i++){
                var s=seeds[i+57];double theta=time*(.43+s.Depth*.66)+s.Phase;
                var x=Unit(s.X+(Math.Sin(theta)*31+time*s.Drift*7)/(w+32))*(w+32)-16;
                var y=forest?s.Y*h+Math.Cos(theta*1.31)*16:Unit(s.Y-time*(7+s.Depth*13)/(h+25))*(h+25)-12;
                var pt=new Point(x,y);double r=(.53+1.37*s.Depth)*s.Size*k;
                d.PushOpacity(.13+.86*Wave(theta*1.9));
                if(forest||i%3==0)d.DrawEllipse(forest?greenGlow:bloom,null,pt,r*7,r*7);
                d.DrawEllipse(forest?ice:accent,null,pt,r,r);d.Pop();
            }
            d.Pop();
        }
        void Weather(DrawingContext d,double w,double h,double k,double density,bool bubbles){
            int count=Math.Min(seeds.Length,(int)((bubbles?21:98)*density));
            d.PushOpacity(Power(bubbles?Fx.Bubbles:Fx.Rain));
            for(int i=0;i<count;i++){
                var s=seeds[(i+(bubbles?156:73))%seeds.Length];
                if(bubbles){
                    double x=Unit(s.X+23*Math.Sin(time*.65+s.Phase)/w)*w;
                    double y=Unit(s.Y-time*(13+28*s.Depth)/(h+76))*(h+76)-38;
                    double r=(6+16*s.Depth)*k*s.Size;
                    d.PushOpacity(.43+.5*Wave(time+s.Phase));
                    d.DrawEllipse(null,rim,new Point(x,y),r,r);
                    d.DrawEllipse(white,null,new Point(x-r*.41,y-r*.59),1.9*k,1.45*k);
                }else{
                    double v=210+395*s.Depth,x=Unit(s.X-time*v*.18/(w+62))*(w+62)-31;
                    double y=Unit(s.Y+time*v/(h+62))*(h+62)-31,len=k*s.Size*(10+26*s.Depth);
                    d.PushOpacity(.21+.5*s.Depth);
                    d.DrawLine(rain,new Point(x,y),new Point(x-.18*len,y+len));
                }
                d.Pop();
            }
            d.Pop();
        }
        void Curtains(DrawingContext d,double w,double h,double density){
            double power=Power(Fx.Aurora);int bands=density<.7?2:3;
            for(int band=0;band<bands;band++){
                double f=time*.18+band*1.6;
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    c.BeginFigure(new Point(-2,-24),true,true);
                    c.LineTo(new Point(w+2,-24),false,false);
                    for(int j=60;j>=0;j--){
                        double u=j/60.0;
                        double y=h*(.37+.13*Math.Sin(5.7*u+f)+.074*Math.Cos(9.1*u-f)+.035*Math.Sin(13*u+2*f)+.06*band);
                        c.LineTo(new Point((w+4)*u-2,y),false,false);
                    }
                }
                g.Freeze();d.PushOpacity(power*(.62+.21*Math.Sin(f)));
                d.DrawGeometry(polar,null,g);d.Pop();
            }
        }
        void Light(DrawingContext d,double w,double h){
            d.PushOpacity(Power(Fx.Silk));
            for(int i=0;i<5;i++){
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    double y=h*(.53+.13*Math.Sin(time*.27+i*.13));
                    c.BeginFigure(new Point(-10,y),false,false);
                    c.BezierTo(new Point(w*.26,y-.39*h),new Point(w*.66,h*(.8+.25*Math.Sin(.32*time+i*.34))),
                        new Point(w+10,.27*h+i*.017*h),true,true);
                }
                g.Freeze();d.PushOpacity(.96-i*.135);d.DrawGeometry(null,silk,g);d.Pop();
            }
            d.Pop();
        }
        void Flecks(DrawingContext d){
            foreach(var s in sparks){
                if(s.Life<=s.Age||!p.Has(s.Kind))continue;
                double u=s.Age/s.Life,opacity=(1-u)*Power(s.Kind);
                var point=new Point(s.X+s.DX*s.Age,s.Y+s.DY*s.Age+(s.Kind==Fx.Burst?63*s.Age*s.Age:0));
                d.PushOpacity(opacity);
                if(s.Kind==Fx.Ripple){
                    double r=(preview?43:64)*(1-Math.Pow(1-u,3));
                    d.DrawEllipse(null,edge,point,r,r);
                    if(u<.6)d.DrawEllipse(bloom,null,point,r*.87,r*.87);
                }else{
                    double r=s.Size*(1-u*.74);
                    d.DrawEllipse(bloom,null,point,r*4.2,r*4.2);
                    if(s.Kind==Fx.Burst)Stamp(d,point,glint,white,null,r*.67,r*.67,u*105);
                    else d.DrawEllipse(star,null,point,r,r);
                }
                d.Pop();
            }
        }
    }

    // A rendering deadline may be early, duplicated, or late. Preserve the
    // fractional phase (e.g. 144 Hz on a 240 Hz clock) and never replay a backlog.
    sealed class FrameCadence {
        readonly double period;
        double due,prior;
        public FrameCadence(int fps){due=period=1d/fps;}
        public double Advance(double seconds){
            if(seconds+period*.1<due)return 0;
            double dt=seconds-prior;
            prior=seconds;due+=period;
            if(due<=seconds+period*.1)due=seconds+period;
            return Math.Min(.13,dt);
        }
    }
    // A one-shot wait is armed again only after the UI has consumed its pulse.
    // There is no spinning, global timer resolution change or backlog of frames.
    sealed class FrameAlarm:WaitHandle {
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,IntPtr name,uint flags,uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int repeat,IntPtr callback,IntPtr arg,bool resume);
        readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
        readonly Action deliver; readonly DispatcherPriority priority;
        RegisteredWaitHandle registration;
        public FrameAlarm(Action<FrameAlarm> tick,DispatcherPriority priority){
            this.priority=priority;
            // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, SYNCHRONIZE | TIMER_MODIFY_STATE
            SafeWaitHandle=CreateWaitableTimerExW(IntPtr.Zero,IntPtr.Zero,2,0x100002);
            if(SafeWaitHandle.IsInvalid)return;
            deliver=delegate{tick(this);};
            registration=ThreadPool.RegisterWaitForSingleObject(this,Wake,null,Timeout.Infinite,false);
        }
        public bool Arm(double milliseconds){
            long delay=-(long)Math.Max(1,milliseconds*TimeSpan.TicksPerMillisecond);
            return registration!=null&&SetWaitableTimer(SafeWaitHandle,ref delay,0,IntPtr.Zero,IntPtr.Zero,false);
        }
        void Wake(object state,bool timeout){
            if(dispatcher.HasShutdownStarted)return;
            try{dispatcher.BeginInvoke(priority,deliver);}
            catch(InvalidOperationException){ /* Dispatcher shutdown raced this wait. */ }
        }
        protected override void Dispose(bool explicitClose){
            if(explicitClose&&registration!=null){registration.Unregister(null);registration=null;}
            base.Dispose(explicitClose);
        }
    }
    // The WPF composition callback can be throttled on idle layered windows.
    // Drive invalidation independently of that callback in high-refresh mode.
    sealed class FramePacer {
        readonly DispatcherTimer timer; readonly DispatcherPriority priority;
        readonly Stopwatch clock=new Stopwatch();
        double period,due,prior;
        FrameAlarm alarm;
        bool highRefresh;
        public bool Running {get{return timer.IsEnabled||alarm!=null;}}
        public event Action<double> Tick;
        public FramePacer(DispatcherPriority priority=DispatcherPriority.Background){this.priority=priority;timer=new DispatcherTimer(priority);timer.Tick+=Advance;}
        public void Start(int fps,bool precise=false){
            if(fps<1){Stop();return;}
            fps=Math.Min(EffectField.MaxFps,fps);
            double ms=1000d/fps;
            if(Running&&precise==highRefresh&&Math.Abs(ms-period)<.01)return;
            Stop();period=ms;due=period;prior=0;highRefresh=precise;
            clock.Restart();
            if(precise)alarm=new FrameAlarm(OnAlarm,priority);
            Schedule(period);
        }
        void Schedule(double ms){
            if(alarm!=null){
                if(alarm.Arm(ms))return;
                // Older Windows versions may not support high-resolution waits.
                alarm.Dispose();alarm=null;
            }
            timer.Interval=TimeSpan.FromMilliseconds(ms);
            if(!timer.IsEnabled)timer.Start();
        }
        // A queued wake may survive Stop. A fresh alarm has a different identity.
        void OnAlarm(FrameAlarm source){if(source==alarm)Advance(source,EventArgs.Empty);}
        void Advance(object o,EventArgs e){
            double t=clock.Elapsed.TotalMilliseconds,dt=Math.Min(.13,(t-prior)/1000d);
            prior=t;due+=period;
            if(due<t+period*.2)due=t+period;
            var raise=Tick;if(raise!=null)raise(dt);
            if(o==alarm||(o==timer&&timer.IsEnabled)){
                double remaining=due-clock.Elapsed.TotalMilliseconds;
                Schedule(Math.Max(2,Math.Min(period+1,remaining)));
            }
        }
        public void Stop(){
            if(alarm!=null){alarm.Dispose();alarm=null;}
            timer.Stop();clock.Stop();
        }
    }
    // In an active preview WPF can coalesce redraws during layout, focus or animation
    // transitions. Separate this policy from the physical DXGI desktop worker.
    sealed class PreviewGovernor {
        int slow,stable,warm,backoff,probeFrom;
        internal int Level{get;private set;}
        internal int Limit{get;private set;}
        internal int Target{get{return Math.Max(1,Limit/(Level<=2?1:Level-1));}}
        internal int Density{get{return Level==0?100:Level==1?84:Level==2?68:52;}}
        internal void Reset(int limit){Limit=Math.Max(1,limit);Level=slow=stable=probeFrom=0;warm=1;backoff=2;}
        internal void Sample(double rendered,double seconds){
            if(warm>0){warm--;return;}
            // Ignore suspension/resize stalls instead of locking the preview to a low divisor.
            if(seconds<.7||seconds>2.5||Double.IsNaN(rendered)||Double.IsInfinity(rendered)){slow=stable=0;return;}
            if(rendered<Target*.84){
                stable=0;
                // First reduce transient drawing work; only sustained missed frames cap the rate.
                if(++slow>=(Level==2&&probeFrom==0?5:2)){
                    if(probeFrom>2){
                        // An early high-refresh trial failed; return to the last stable cap
                        // and lengthen the cooldown instead of cycling continually.
                        Level=probeFrom;probeFrom=0;backoff=Math.Min(8,backoff*2);
                    }else Level=Math.Min(4,Level+1);
                    slow=0;
                }
            }else{
                slow=0;
                if(rendered>=Target*.92){
                    // Recover after real successful samples. Low-divisor recovery gets
                    // priority over restoring particle density.
                    if(++stable>=(Level>2?backoff:2)){
                        if(Level>2){probeFrom=Level;Level=2;} // trial at full cadence, reduced density
                        else{Level=Math.Max(0,Level-1);probeFrom=0;backoff=2;}
                        stable=0;
                    }
                }else stable=0;
            }
        }
    }
    // The foreground preview has its own paced worker. Unlike re-arming a
    // one-shot timer after every Dispatcher callback, it keeps an independent
    // monotonic phase. At most one UI draw request is pending; late frames drop
    // instead of accumulating. No global timer changes or spin waiting.
    sealed class PreviewPacer {
        sealed class Run {
            internal readonly int Rate;
            internal readonly ManualResetEvent Quit=new ManualResetEvent(false);
            internal readonly Stopwatch Clock=Stopwatch.StartNew();
            internal int Pending;
            internal double Last;
            readonly object sync=new object();
            bool finished;
            internal Run(int rate){Rate=rate;}
            internal void Halt(){lock(sync){if(!finished)Quit.Set();}}
            internal void Finish(){lock(sync){finished=true;Quit.Dispose();}}
        }
        readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
        readonly FramePacer fallback=new FramePacer();
        Run active; int fallbackRate;
        public event Action<double> Tick;
        public bool Running{get{return active!=null||fallback.Running;}}
        public PreviewPacer(){fallback.Tick+=dt=>{var action=Tick;if(action!=null)action(dt);};}
        public void Start(int fps,bool precise=false){
            fps=Math.Min(EffectField.MaxFps,fps);
            if(fps<1){Stop();return;}
            if(active!=null&&active.Rate==fps||active==null&&fallback.Running&&fallbackRate==fps)return;
            Stop();
            var run=active=new Run(fps);
            new Thread(()=>Work(run)){Name="XingyuDesk preview cadence",IsBackground=true,Priority=ThreadPriority.Normal}.Start();
        }
        void Work(Run run){
            try{
                using(var timer=new SceneDeadline(run.Quit)){
                    double period=1d/run.Rate,due=period;
                    while(!run.Quit.WaitOne(0)){
                        if(!timer.Delay(due-run.Clock.Elapsed.TotalSeconds))break;
                        double now=run.Clock.Elapsed.TotalSeconds;
                        due+=period;
                        if(due<=now)due=now+period;
                        if(Interlocked.CompareExchange(ref run.Pending,1,0)!=0)continue;
                        if(dispatcher.HasShutdownStarted)break;
                        dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>Deliver(run)));
                    }
                }
            }catch{
                if(!dispatcher.HasShutdownStarted)try{dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    if(active!=run)return;active=null;fallbackRate=run.Rate;fallback.Start(run.Rate,true);
                }));}catch{}
            }finally{run.Finish();}
        }
        void Deliver(Run run){
            try{
                if(active!=run)return;
                double current=run.Clock.Elapsed.TotalSeconds;
                double elapsed=Math.Min(.13,Math.Max(0,current-run.Last));run.Last=current;
                var action=Tick;if(action!=null)action(elapsed);
            }finally{Interlocked.Exchange(ref run.Pending,0);}
        }
        public void Stop(){
            var old=active;active=null;if(old!=null)old.Halt();fallback.Stop();fallbackRate=0;
        }
    }
    sealed partial class ScenePreview:Grid {
        readonly PreviewPacer pulse=new PreviewPacer();
        readonly Prefs prefs;
        internal readonly EffectField Field;
        readonly TextBlock status,control;
        readonly PreviewGovernor governor=new PreviewGovernor();
        readonly Stopwatch measurement=new Stopwatch();
        partial void PulseObserved();
        Window owner;
        int refreshHz;
        bool paused,continuous;
        static TextBlock Light(string value,double size,bool strong=false){
            var t=UI.T(value,size,UI.White,strong);
            t.Foreground=Brushes.White;t.IsHitTestVisible=false;
            return t;
        }
        public ScenePreview(Prefs p,int scene=0,string name="星屿月夜",string description="星光掠过静谧的湖面",bool still=false,Action<bool> onPause=null){
            prefs=p;Height=204;paused=still;
            Field=new EffectField(p,true,0);
            Field.InputReceived=delegate{if(!pulse.Running&&Field.LiveSparks>0)Refresh();};
            Field.Still(.6);
            Children.Add(new SceneArt(scene));Children.Add(Field);
            status=Light("场景预览",11.5,true);
            var dot=UI.Size(UI.Box(null,null,4),7,7);
            dot.Background=UI.Paint(UI.Parse("#86FFE0"));
            var live=UI.Row(dot,UI.Margin(status,7));
            var title=Light(name,31,true);
            var note=Light(description,13);note.Opacity=.88;
            var text=UI.Col(live,UI.Margin(title,0,14,0,6),note);
            text.IsHitTestVisible=false;text.VerticalAlignment=VerticalAlignment.Center;
            Children.Add(UI.Margin(text,27,0,100,0));
            control=UI.G("",13);control.Foreground=Brushes.White;
            var button=UI.Size(UI.Btn(control,delegate{paused=!paused;if(onPause!=null)onPause(paused);Refresh();},"暂停或继续预览"),35,35);
            button.Name="PreviewPlayback";button.Background=UI.Paint(UI.Parse("#73071229"));
            button.BorderBrush=UI.Paint(UI.Parse("#41FFFFFF"));
            button.HorizontalAlignment=HorizontalAlignment.Right;button.VerticalAlignment=VerticalAlignment.Top;
            Children.Add(UI.Margin(button,0,15,16));
            pulse.Tick+=delegate(double dt){
                if(!CanPlay()){Refresh();return;}
                PulseObserved();Field.Step(dt);
                if(!continuous&&Field.LiveSparks==0){Refresh();return;}
                if(measurement.ElapsedMilliseconds>=1100){
                    int rate=(int)Math.Round(Field.Paints/measurement.Elapsed.TotalSeconds);
                    status.Text="预览绘制 "+rate+" / "+governor.Limit+" FPS"+(governor.Level>0?" · 自适应":"");
                    if(continuous&&prefs.Quality==EffectField.HighRefresh){
                        governor.Sample(rate,measurement.Elapsed.TotalSeconds);
                        Field.DensityLimit=governor.Density;
                        pulse.Start(governor.Target,true);
                    }
                    Field.Paints=0;measurement.Restart();
                }
            };
            Loaded+=delegate{
                owner=Window.GetWindow(this);
                if(owner!=null){owner.Activated+=Recheck;owner.Deactivated+=Recheck;owner.StateChanged+=Recheck;}
                Refresh();
            };
            Unloaded+=delegate{
                if(owner!=null){owner.Activated-=Recheck;owner.Deactivated-=Recheck;owner.StateChanged-=Recheck;}
                owner=null;Stop();
            };
            IsVisibleChanged+=delegate{Refresh();};
            Refresh();
        }
        bool CanPlay(){return !paused&&Motion.Full&&prefs.FxOpacity>0&&((Fx)prefs.FxMask&Atmosphere.World)!=0&&IsVisible&&owner!=null&&owner.IsActive&&owner.WindowState!=WindowState.Minimized;}
        void Stop(){pulse.Stop();measurement.Reset();Field.ForgetPointer();}
        void Recheck(object o,EventArgs e){Refresh();}
        public void DisplayChanged(int hz){refreshHz=hz;Refresh();}
        public void Refresh(){
            control.Text=paused?UI.Launch:"\uE769";
            Fx active=Atmosphere.Powered(prefs);
            continuous=(active&SceneRecipe.Scenery)!=0;
            bool play=CanPlay()&&active!=0;
            Field.IsHitTestVisible=play&&(active&Atmosphere.Interactive)!=0;
            if(!play||!continuous&&Field.LiveSparks==0){
                Stop();
                status.Text=paused?"预览已暂停":!Motion.Full?"静态预览":play?"移动或单击鼠标试试":"场景预览";
            }else{
                bool sync=prefs.Quality==EffectField.HighRefresh;
                int rate=RenderBudget.PreviewFps(prefs.Quality,refreshHz);
                if(!pulse.Running||governor.Limit!=rate){
                    governor.Reset(rate);Field.DensityLimit=100;Field.Paints=0;measurement.Restart();
                    status.Text="实时预览";
                }
                pulse.Start(governor.Target,sync);
            }
            Field.InvalidateVisual();
        }
    }
}
