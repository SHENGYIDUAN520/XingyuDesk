using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Xingyu {
    // Static landscape. Transient light is rendered by SkyLife.
    sealed class Horizon:FrameworkElement {
        public bool Games,IslandPreview;
        static RadialGradientBrush Halo(string c){
            Color tone=UI.Art(c).Color;return new RadialGradientBrush(tone,Color.FromArgb(0,tone.R,tone.G,tone.B));
        }
        protected override void OnRender(DrawingContext d) {
            if(ActualWidth<2||ActualHeight<2)return;
            if(!UI.IsGlass){
                d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),16,16));
                ThemeArt.Hero(d,UI.Theme,ActualWidth,ActualHeight,VisualTreeHelper.GetDpi(this).DpiScaleX,false,IslandPreview);
                d.Pop();return;
            }
            var rng=new Random(Games?97:272);
            d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),16,16));
            d.PushTransform(new ScaleTransform(ActualWidth/850d,ActualHeight/152d));
            Action<string,Brush> path=delegate(string g,Brush b){d.DrawGeometry(b,null,Geometry.Parse(g));};
            Action<double,double,double,double,string,double> line=delegate(double x,double y,double x2,double y2,string c,double w){
                d.DrawLine(new Pen(UI.Art(c),w),new Point(x,y),new Point(x2,y2));};
            var sky=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Art(Games?"#302056":"#142453").Color,0),new GradientStop(UI.Art(Games?"#725DCD":"#4C74C0").Color,.44),
                new GradientStop(UI.Art(Games?"#FFB5D7":"#9BD6FF").Color,.73),new GradientStop(UI.Art(Games?"#877CD2":"#405DAD").Color,1)},90);
            d.DrawRectangle(sky,null,new Rect(0,0,850,152));
            d.DrawEllipse(Halo(Games?"#CCEFA5CD":"#AB81F7FC"),null,new Point(618,92),241,86);
            d.DrawEllipse(Halo(Games?"#72ED86D9":"#B48189FF"),null,new Point(377,86),340,141);
            path("M 421,96 C 541,43 581,69 734,-9 L 842,-9 Q 672,60 421,96 Z",UI.ArtGradient("#005EC4FE","#2976D9FF",260));
            path("M 396,83 Q 548,24 583,-23 H 712 Q 570,45 396,83 Z",UI.ArtGradient("#1185CBFF","#001E9AFF",85));
            path("M 270,95 Q 423,29 484,28 C 567,25 600,-6 665,-20 L 753,-14 Q 593,34 542,33 C 475,32 418,55 270,95 Z",UI.ArtGradient("#0183DAFF","#607BEAFE",-44));
            path("M 345,92 C 564,30 603,72 807,-17 L 789,-12 Q 713,31 555,62 Z",UI.ArtGradient("#00F6F8FF","#29BCFEFF",12));
            for(int i=0;i<136;i++){
                double x=rng.NextDouble()*850,y=rng.NextDouble()*88,r=.3+rng.NextDouble()*.68;
                d.DrawEllipse(UI.Art(i%4==0?"#BAE5F7FF":"#71DEF5FF"),null,new Point(x,y),r,r);
            }
            foreach(var star in new[]{new Point(373,39),new Point(478,62),new Point(704,27),new Point(769,50),new Point(539,21)}){
                var x=star.X;var y=star.Y;
                d.DrawEllipse(Halo("#AAEFFAFF"),null,star,8,8);
                line(x-2.8,y,x+2.8,y,"#DCFFFFFF",.82);line(x,y-4,x,y+4,"#EDFFFFFF",.9);
            }
            foreach(var z in new[]{new Point(431,42),new Point(524,55),new Point(730,33)}) {
                var brush=UI.ArtGradient("#B8EFFFFF","#00CEEBFF",-24);
                d.DrawLine(new Pen(brush,1.05),z,new Point(z.X+72,z.Y-30));
                d.DrawEllipse(Halo("#92FFFFFF"),null,z,4,4);
            }
            if(UI.IsGlass){
                path("M 381,71 Q 423,64 454,69 Q 464,62 494,65 Q 513,57 547,63 L 602,69 Z",UI.ArtGradient("#02FFFFFF","#8AFFFFFF",17));
                path("M 581,80 Q 656,67 693,72 Q 713,64 747,66 L 794,72 L 737,76 Z",UI.ArtGradient("#08FFFFFF","#94FFFFFF",-7));
                path("M 618,46 Q 700,41 716,35 Q 749,30 775,34 Q 812,35 838,43 Z",UI.ArtGradient("#03FFFFFF","#80FFFFFF",9));
            }
            // Planet and orbital arc.
            double mx=609,my=51;
            d.DrawEllipse(Halo("#A8DCFBFF"),null,new Point(mx,my),85,68);
            d.DrawEllipse(Halo("#AAEEFEFF"),null,new Point(mx,my),44,44);
            d.DrawEllipse(null,new Pen(UI.Art("#38DDFAFF"),.75),new Point(mx,my),34,34);
            d.DrawEllipse(UI.ArtGradient("#FCFCFF","#C5E2FC",82),null,new Point(mx,my),21,21);
            d.DrawGeometry(null,new Pen(UI.Art("#85E8FCFF"),.9),Geometry.Parse("M 534,82 Q 509,84 570,60 M 631,42 C 709,10 723,16 642,50 Q 577,79 534,82"));
            d.DrawEllipse(UI.Art("#F5FFFF"),null,new Point(673,30.5),2.3,2.3);
            // Distant ridges and headlands.
            path("M 0,80 L 163,39 L 332,76 L 401,53 L 443,80 L 477,71 L 495,80 L 509,77 L 562,98 L 612,104 L 656,93 L 695,73 L 711,80 L 769,51 L 788,61 L 826,41 L 850,39 V 123 H 0 Z",UI.ArtGradient(Games?"#846DB3":"#4C6EB5",Games?"#CBA0D7":"#92B9F0",90));
            path("M 388,94 L 450,71 L 492,90 L 544,97 L 580,106 L 402,112 Z M 643,107 L 715,78 L 736,84 L 781,64 L 816,71 L 850,62 V 110 Z",UI.Art(Games?"#7768B0":"#587DBC"));
            path("M 202,84 Q 269,39 343,57 L 374,73 L 398,75 L 415,83 L 461,93 L 507,98 L 540,108 H 199 Z M 664,108 Q 726,90 738,86 L 761,85 L 806,68 L 850,72 V 109 Z",UI.Art(Games?"#5B559D":"#425F9F"));
            d.DrawRectangle(UI.ArtGradient(Games?"#C097CF":"#9AC5F3",Games?"#413971":"#263F79",90),null,new Rect(0,107,850,45));
            for(int i=0;i<155;i++){
                double y=107+rng.NextDouble()*45;
                double x=332+rng.NextDouble()*520;
                line(x,y,x+1+rng.NextDouble()*24,y,i%3==0?"#3ECAEFFF":"#24485BA3",.55+rng.NextDouble()*.7);
            }
            for(int i=0;i<48;i++){
                double y=107+rng.NextDouble()*45;
                double x=mx+(rng.NextDouble()-.5)*(25+(y-107)*1.8);
                line(x,y,x+2+rng.NextDouble()*12,y,i%3==0?"#9EFFFFFF":"#88CBF5FF",.6+rng.NextDouble()*.8);
            }
            path("M 0,78 L 304,49 L 343,82 L 401,90 L 436,99 L 489,104 L 531,114 L 448,115 L 432,119 L 301,127 L 0,139 Z",UI.ArtGradient("#1C3165","#374D86",5));
            path("M 850,30 L 835,38 L 820,41 L 811,52 L 800,55 L 778,70 L 756,81 L 710,88 L 691,100 L 676,102 L 665,109 L 635,113 L 687,117 L 712,131 L 850,123 Z",UI.ArtGradient(Games?"#42366F":"#294377","#3E5590",100));
            path("M 668,117 L 688,108 L 705,99 L 735,97 L 776,78 L 794,78 L 850,41 V 152 H 762 L 727,139 L 752,135 L 684,124 L 666,120 L 632,117 Z",UI.Art(Games?"#30275E":"#203767"));
            path("M 265,152 L 322,83 L 339,86 L 398,102 L 421,110 L 434,111 L 468,124 L 503,129 L 537,143 L 558,152 Z",UI.ArtGradient("#172E58","#1E305C"));
            for(int i=0;i<86;i++){
                bool right=i%2==0;double x=right?766+rng.NextDouble()*98:294+rng.NextDouble()*151;
                double y=right?110-(x-767)*.62:82+(x-294)*.34;double h=4+rng.NextDouble()*19;
                d.DrawGeometry(UI.Art(i%4==0?"#152949":"#1B2E54"),null,Tree(x,y,h));
            }
            path("M 756,152 L 748,137 L 796,98 L 850,48 V 152 Z",UI.Art("#132341"));
            // Lighthouse.
            d.DrawGeometry(UI.ArtGradient("#EAF5FF","#596DA5"),null,Geometry.Parse("M 708,93 L 712,67 H 717 L 721,94 Z"));
            path("M 708,67 L 721,67 L 720,70 L 709,70 Z M 707,62 L 714.5,56 L 722,62 Z",UI.Art("#23355B"));
            d.DrawRectangle(UI.Art("#FFF5C6"),null,new Rect(710,62,9,5));
            line(714.5,54,714.5,58,"#324673",1);
            d.DrawEllipse(Halo("#B9FFF4D3"),null,new Point(714,64),22,16);
            path("M 710,63 L 628,49 L 631,67 L 710,66 Z",UI.ArtGradient("#03FFEECA","#31FFFCC7"));
            for(int i=0;i<15;i++) {
                double x=rng.NextDouble()*62+685;
                d.DrawRectangle(UI.Art(i%2==0?"#FFDCA6":"#FFEFC1"),null,new Rect(x,103-(x-680)*.23+rng.NextDouble()*3,2,1.4));
            }
            var veil=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Art(Games?"#FB2E275A":"#F719315B").Color,0),new GradientStop(UI.Art(Games?"#DF322B60":"#D420396C").Color,.26),new GradientStop(UI.Art("#1B263A72").Color,.6),new GradientStop(UI.Art("#00263B7A").Color,1)},0);
            d.DrawRectangle(veil,null,new Rect(0,0,850,152));
            if(UI.IsGlass)d.DrawRoundedRectangle(null,new Pen(UI.ArtGradient("#EDFFFFFF","#68E2F8FF",90),1.5),new Rect(.75,.75,848.5,150.5),16,16);
            d.Pop();d.Pop();
        }
        static Geometry Tree(double x,double y,double h){
            StreamGeometry g=new StreamGeometry();
            using(var p=g.Open()) {
                p.BeginFigure(new Point(x,y-h),true,true);
                p.LineTo(new Point(x+h*.19,y),false,false);p.LineTo(new Point(x-h*.19,y),false,false);
            }
            g.Freeze();return g;
        }
    }
    // A separate transparent layer moves only a few small shapes. The landscape remains retained.
    sealed partial class SkyLife:Grid {
        readonly Canvas sky=new Canvas{Width=850,Height=152,IsHitTestVisible=false};
        readonly bool games;
        int motionRate;
        Window owner;
        public bool Active {get;private set;}
        internal static bool AnimatedTheme{get{return UI.IsGlass||UI.Theme==2||UI.Illustrated(UI.Theme);}}
        public SkyLife(bool games=false){
            this.games=games;
            Children.Add(new Horizon{Games=games});
            sky.Clip=new RectangleGeometry(new Rect(0,0,850,152),17,17);
            Children.Add(new Viewbox{Child=sky,Stretch=Stretch.Fill,IsHitTestVisible=false});
            Loaded+=delegate{
                owner=Window.GetWindow(this);
                if(owner!=null){owner.Activated+=Check;owner.Deactivated+=Check;owner.StateChanged+=Check;}
                Refresh();
            };
            IsVisibleChanged+=delegate{Refresh();};
            Unloaded+=delegate{
                if(owner!=null){owner.Activated-=Check;owner.Deactivated-=Check;owner.StateChanged-=Check;}
                owner=null;Stop();
            };
        }
        void Check(object sender,EventArgs args){Refresh();}
        internal void DisplayChanged(int hz){
            int rate=Motion.Quality==EffectField.HighRefresh?EffectField.Fps(EffectField.HighRefresh,hz):0;
            if(rate==motionRate)return;
            motionRate=rate;
            if(Active){Stop();Refresh();}
        }
        void Refresh(){
            if(AnimatedTheme&&IsVisible&&Motion.Full&&UI.Look.Has(Fx.Sky)&&UI.Look.Strength(Fx.Sky)>0&&owner!=null&&owner.IsActive&&owner.WindowState!=WindowState.Minimized)Begin();
            else Stop();
        }
        void Stop(){
            if(!Active)return;
            foreach(FrameworkElement item in sky.Children){
                item.BeginAnimation(UIElement.OpacityProperty,null);
                var shift=item.RenderTransform as TranslateTransform;
                if(shift!=null){shift.BeginAnimation(TranslateTransform.XProperty,null);shift.BeginAnimation(TranslateTransform.YProperty,null);}
                var turn=item.RenderTransform as RotateTransform;
                if(turn!=null)turn.BeginAnimation(RotateTransform.AngleProperty,null);
            }
            sky.Children.Clear();Active=false;
        }
        void Put(FrameworkElement e,double x,double y){
            Canvas.SetLeft(e,x);Canvas.SetTop(e,y);sky.Children.Add(e);
        }
        DoubleAnimationBase Drift(double from,double to,double seconds,double offset=0){
            var a=new DoubleAnimation(from,to,TimeSpan.FromSeconds(seconds)){
                AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},BeginTime=TimeSpan.FromSeconds(-offset)};
            Timeline.SetDesiredFrameRate(a,motionRate>0?motionRate:20);return a;
        }
        DoubleAnimationBase Pass(double seconds,double offset,params double[] keys){
            var a=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(seconds),
                RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-offset)};
            for(int i=0;i<keys.Length;i+=2)a.KeyFrames.Add(new LinearDoubleKeyFrame(keys[i+1],KeyTime.FromTimeSpan(TimeSpan.FromSeconds(keys[i]))));
            Timeline.SetDesiredFrameRate(a,motionRate>0?motionRate:30);return a;
        }
        void Meteor(double x,double y,double seconds,double offset){
            var trail=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,0 L 91,-31 L 4,1 Z"),
                Fill=UI.ArtGradient("#FEFFFFFF","#00D5EBFF",-18)};
            var star=UI.Size(UI.Box(null,null,6),12,12);star.Background=UI.Glow("#F6FFFFFF");
            var comet=new Canvas{Opacity=0};
            Canvas.SetLeft(star,-6);Canvas.SetTop(star,-6);comet.Children.Add(star);comet.Children.Add(trail);
            Put(comet,x,y);
            var movement=new TranslateTransform();comet.RenderTransform=movement;
            comet.BeginAnimation(OpacityProperty,Pass(seconds,offset,0,0,.32,1,.69,.85,1.32,0,seconds,0));
            movement.BeginAnimation(TranslateTransform.XProperty,Pass(seconds,offset,0,0,1.4,-188,seconds,-188));
            movement.BeginAnimation(TranslateTransform.YProperty,Pass(seconds,offset,0,0,1.4,64,seconds,64));
        }
        void Moonlight(){
            // Only the small glints are animated. The landscape stays retained.
            double ratio=ActualWidth>0&&ActualHeight>0?850*ActualHeight/(152*ActualWidth):games?.77:.98;
            var light=new RadialGradientBrush(UI.Parse("#FFFFEDB6"),UI.Parse("#00FFD485"));
            light.Freeze();
            int i=0;
            foreach(var point in new[]{new Point(420,24),new Point(525,40),new Point(573,16),new Point(742,24),new Point(785,45)}){
                double size=7+i%3*1.5;
                var star=UI.Size(new Border{Background=light},size*ratio,size);
                Put(star,point.X-size*ratio/2,point.Y-size/2);
                star.BeginAnimation(OpacityProperty,Drift(.05,.93,1.5+i*.22,i*.7));i++;
            }
            for(i=0;i<5;i++){
                var ripple=UI.Size(new Border{Background=light},(16+i*3)*ratio,2.4);
                var shift=new TranslateTransform();ripple.RenderTransform=shift;
                Put(ripple,850*.767-(8+i*1.5)*ratio,114+i*7.5);
                ripple.BeginAnimation(OpacityProperty,Drift(.12,.96,1.1+i*.23,i*.6));
                shift.BeginAnimation(TranslateTransform.XProperty,Drift(-4*ratio,4*ratio,1.4+.3*i,.8*i));
            }
        }
        void GardenLights(){
            // Keep the artwork static. Only a few small foreground flecks move.
            bool moon=UI.Theme==8;
            var shape=Geometry.Parse(moon?
                "M 0,-4 Q .4,-.4 3.2,0 Q .4,.4 0,4 Q -.4,.4 -3.2,0 Q -.4,-.4 0,-4 Z":
                "M -3,-3 Q 4,-4 3,3 Q -3,4 -3,-3 Z");
            shape.Freeze();
            var fill=UI.Paint(UI.Parse(moon?"#F4E3FAFF":"#E4FFDAF3"));
            for(int i=0;i<11;i++){
                double x=376+(i*79)%203,y=15+(i*43)%119;
                var shift=new TranslateTransform();
                var flake=new System.Windows.Shapes.Path{Data=shape,Fill=fill,RenderTransform=shift};
                Put(flake,x,y);
                flake.BeginAnimation(OpacityProperty,Drift(.06,.94,1.25+(i%4)*.34,i*.7));
                shift.BeginAnimation(TranslateTransform.XProperty,Drift(-5,moon?4:12,2.76+i*.14,i*.76));
                shift.BeginAnimation(TranslateTransform.YProperty,Drift(-7,moon?4:12,2.18+i*.17,i*.4));
            }
        }
        void Begin(){
            if(Active)return;Active=true;sky.Opacity=UI.Look.Strength(Fx.Sky)/100.0;
            if(UI.Theme==2){Moonlight();return;}
            if(UI.Illustrated(UI.Theme)){GardenLights();return;}
            var random=new Random(704);
            for(int i=0;i<14;i++){
                double x=334+random.NextDouble()*495,y=8+random.NextDouble()*56;
                var e=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,-3.3 Q .17,-.23 2.6,0 Q .17,.23 0,3.3 Q -.17,.23 -2.6,0 Q -.17,-.23 0,-3.3 Z"),Fill=UI.Art("#F5FAFF")};
                Put(e,x,y);
                e.BeginAnimation(OpacityProperty,Drift(.04,.96,1+random.NextDouble()*2,i*.65));
            }
            var beam=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,-1 L -112,-18 L -112,7 L 0,1 Z"),
                Fill=UI.ArtGradient("#00FFF4D7","#B9FFFBCE",0)};
            var rotation=new RotateTransform(0);
            Put(beam,714,64);beam.RenderTransform=rotation;
            rotation.BeginAnimation(RotateTransform.AngleProperty,Drift(-12,11,4.8,2));
            beam.BeginAnimation(OpacityProperty,Drift(.1,.92,2.4,.6));
            var lamp=UI.Size(UI.Box(null,null,20),40,34);lamp.Background=UI.Glow("#E4FFF8C3");
            Put(lamp,694,47);lamp.BeginAnimation(OpacityProperty,Drift(.18,1,2.4,.6));
            for(int i=0;i<12;i++){
                double y=109+random.NextDouble()*40;
                var ripple=UI.Size(UI.Box(null,"#DEFBFF",1),5+random.Next(14),1.15);
                Put(ripple,599+(random.NextDouble()-.5)*(28+(y-107)*2.4),y);
                var tx=new TranslateTransform();ripple.RenderTransform=tx;
                tx.BeginAnimation(TranslateTransform.XProperty,Drift(-5,6,1.8+random.NextDouble()*1.5,i*.56));
                ripple.BeginAnimation(OpacityProperty,Drift(.03,.89,.82+random.NextDouble(),i*.48));
            }
            Meteor(567,1,8.7,.14);Meteor(798,6,10.8,6.2);
            if(games)Meteor(490,12,7.5,4.3);
        }
    }
}
