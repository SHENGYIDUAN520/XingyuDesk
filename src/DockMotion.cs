using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xingyu {
    // Small, local vector overlay: no screen capture, global cursor tracking,
    // full-screen particles or continuously running animation clock.
    sealed class DockMotionLayer:FrameworkElement {
        sealed class Burst {
            public Point Center;public int Style,Seed;public bool Click;
            public double Start,Duration,Strength;
        }
        internal const int MaxBursts=8;
        readonly List<Burst> bursts=new List<Burst>(MaxBursts);
        readonly DispatcherTimer timer;
        readonly Func<Prefs> prefs;
        readonly Func<double> now;
        int sequence;
        double frame;
        static readonly Color[] colors={Color.FromRgb(91,224,255),Color.FromRgb(113,153,255),Color.FromRgb(191,133,255),Color.FromRgb(255,139,215),Color.FromRgb(255,206,132),Color.FromRgb(111,245,199)};
        static readonly SolidColorBrush[] palette=MakeBrushes();
        static readonly Pen[] pens=MakePens();
        static readonly SolidColorBrush white=Frozen(Colors.White);
        static readonly StreamGeometry star=Star();
        static SolidColorBrush Frozen(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
        static SolidColorBrush[] MakeBrushes(){var a=new SolidColorBrush[colors.Length];for(int i=0;i<a.Length;i++)a[i]=Frozen(colors[i]);return a;}
        static Pen[] MakePens(){var a=new Pen[palette.Length];for(int i=0;i<a.Length;i++){a[i]=new Pen(palette[i],1.65);a[i].Freeze();}return a;}
        static StreamGeometry Star(){
            var g=new StreamGeometry();
            using(var c=g.Open()){c.BeginFigure(new Point(0,-1),true,true);c.LineTo(new Point(.23,-.23),true,false);
                c.LineTo(new Point(1,0),true,false);c.LineTo(new Point(.23,.23),true,false);c.LineTo(new Point(0,1),true,false);
                c.LineTo(new Point(-.23,.23),true,false);c.LineTo(new Point(-1,0),true,false);c.LineTo(new Point(-.23,-.23),true,false);}
            g.Freeze();return g;
        }
        public DockMotionLayer(Func<Prefs> p,Func<double> clock=null){
            prefs=p;now=clock??(()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency);
            IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
            timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1000d/60)};
            timer.Tick+=delegate{Advance(now());};
            IsVisibleChanged+=delegate{if(!IsVisible)Clear();};
        }
        internal int Count {get{return bursts.Count;}}
        internal bool Running {get{return timer.IsEnabled;}}
        internal static int SelectStyle(int value,int n){return value==4?1+(n%3+3)%3:Math.Max(0,Math.Min(3,value));}
        internal static bool Allowed(Prefs p,bool full){
            return p!=null&&full&&p.DockPlayStyle>0&&p.DockPlayStrength>0&&p.Has(Fx.Dock)&&p.Strength(Fx.Dock)>0;
        }
        public void Pulse(Point center,bool click){
            var p=prefs();
            if(!Allowed(p,Motion.Full))return;
            if(ActualWidth<=0||ActualHeight<=0)return;
            if(center.X<0||center.X>ActualWidth||center.Y<0||center.Y>ActualHeight)return;
            int n=sequence++;
            if(bursts.Count>=MaxBursts)bursts.RemoveAt(0);
            double t=now();frame=t;
            bursts.Add(new Burst{Center=center,Style=SelectStyle(p.DockPlayStyle,n),Seed=n%6,Click=click,Start=t,
                Duration=click?.82:.43,Strength=p.DockPlayStrength*.01*p.Strength(Fx.Dock)*.01});
            timer.Interval=TimeSpan.FromMilliseconds(1000d/(p.Quality<=2?30:60));
            if(!timer.IsEnabled)timer.Start();
            InvalidateVisual();
        }
        internal void Advance(double t){
            if(!Allowed(prefs(),Motion.Full)){Clear();return;}
            frame=t;
            bursts.RemoveAll(b=>t-b.Start>=b.Duration);
            if(bursts.Count==0)timer.Stop();
            InvalidateVisual();
        }
        public void Clear(){timer.Stop();if(bursts.Count==0)return;bursts.Clear();InvalidateVisual();}
        protected override void OnRender(DrawingContext dc){
            base.OnRender(dc);
            foreach(var b in bursts){
                double t=Math.Max(0,Math.Min(1,(frame-b.Start)/b.Duration));
                double fade=Math.Sin(Math.PI*Math.Min(1,t*1.13))*(1-t*.32)*b.Strength*(b.Click?1:.53);
                if(fade<=.005)continue;
                double ease=1-Math.Pow(1-t,2),radius=(b.Click?48:28)*ease;
                dc.PushOpacity(Math.Min(1,fade));
                if(b.Style==1){
                    // Aurora ripple + a thin prismatic wave, bounded to the glass.
                    dc.DrawEllipse(null,pens[b.Seed],b.Center,8+radius,6+radius*.55);
                    dc.DrawEllipse(null,pens[(b.Seed+2)%6],b.Center,4+radius*.67,4+radius*.39);
                    for(int i=0;i<6;i++){
                        double a=i*Math.PI/3+t*.48;var at=new Point(b.Center.X+Math.Cos(a)*(11+radius),b.Center.Y+Math.Sin(a)*(7+radius*.55));
                        dc.DrawEllipse(palette[(b.Seed+i)%6],null,at,2.0*(1-t)+.7,2.0*(1-t)+.7);
                    }
                }else if(b.Style==2){
                    // Diamond glints and short comet trails shoot out from the click.
                    int count=b.Click?8:5;
                    for(int i=0;i<count;i++){
                        double a=(i+.25)*Math.PI*2/count;double r=10+radius*(.75+.17*(i%3));
                        var at=new Point(b.Center.X+Math.Cos(a)*r,b.Center.Y+Math.Sin(a)*r*.52);
                        var tail=new Point(b.Center.X+Math.Cos(a)*r*.67,b.Center.Y+Math.Sin(a)*r*.35);
                        dc.DrawLine(pens[(b.Seed+i)%6],tail,at);dc.PushTransform(new TranslateTransform(at.X,at.Y));
                        dc.PushTransform(new ScaleTransform(1.5+3.2*(1-t),1.5+3.2*(1-t)));
                        dc.DrawGeometry(white,null,star);dc.Pop();dc.Pop();
                    }
                }else{
                    // Sakura petals unfurl, turn and drift down, using only ellipses.
                    int count=b.Click?8:5;
                    for(int i=0;i<count;i++){
                        double a=(i+.2)*Math.PI*2/count;double r=9+radius*(.83+.15*(i%2));
                        var at=new Point(b.Center.X+Math.Cos(a)*r+Math.Sin(t*4+i)*4,b.Center.Y+Math.Sin(a)*r*.48+t*8);
                        dc.PushTransform(new TranslateTransform(at.X,at.Y));dc.PushTransform(new RotateTransform(a*180/Math.PI+t*124));
                        dc.DrawEllipse(palette[(i%2==0)?3:2],null,new Point(0,0),3.2*(1-t*.4),5.0*(1-t*.42));
                        dc.DrawEllipse(white,null,new Point(-.8,-1.2),.8,1.5);
                        dc.Pop();dc.Pop();
                    }
                }
                dc.Pop();
            }
        }
    }
}