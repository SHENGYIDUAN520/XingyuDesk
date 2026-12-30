using System;
using System.Windows;
using System.Windows.Media;

namespace Xingyu {
    // Paint in device-independent units. In particular the moon must stay round
    // both on the narrow theme cards and on the much wider library banners.
    static class Obsidian {
        static Color C(string s){return UI.Parse(s);}
        static Brush B(string s){return UI.Paint(C(s));}
        static Pen Pen(string s,double width){
            var p=new Pen(B(s),width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            p.Freeze();return p;
        }
        static Brush Gradient(double angle,params string[] hues){
            var colors=new GradientStopCollection();
            for(int i=0;i<hues.Length;i++)colors.Add(new GradientStop(C(hues[i]),i/(hues.Length-1d)));
            var gradient=new LinearGradientBrush(colors,angle);
            gradient.Freeze();return gradient;
        }
        static void Glow(DrawingContext d,Point center,double w,double h,string color){
            var c=C(color);
            var brush=new RadialGradientBrush(c,UI.Alpha(c,0));
            brush.Freeze();d.DrawEllipse(brush,null,center,w,h);
        }
        static readonly Geometry gleam=Geometry.Parse("M 0,-1 C .08,-.18 .14,-.12 .72,0 C .14,.12 .08,.18 0,1 C -.08,.18 -.14,.12 -.72,0 C -.14,-.12 -.08,-.18 0,-1 Z");
        static Obsidian(){gleam.Freeze();}
        static void Star(DrawingContext d,double x,double y,double r){
            Glow(d,new Point(x,y),r*1.75,r*1.75,"#5CFAD477");
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(r,r));
            d.DrawGeometry(B("#FFF0C9"),null,gleam);d.Pop();d.Pop();
        }
        internal static void Hero(DrawingContext d,double w,double h,bool betweenCards=false){
            bool small=w<340;
            var area=new Rect(0,0,w,h);
            // In settings the two expanded faces leave a narrow view of the lake.
            var moon=betweenCards?new Point(w*.5,h*.244):new Point(w*(small?.816:.767),h*.366);
            double r=betweenCards?Math.Min(w*.032,h*.11):Math.Min(w*.075,h*.206);
            var rng=new Random(832);
            d.PushClip(new RectangleGeometry(area));
            d.DrawRectangle(Gradient(77,"#090C14","#141B2A","#242331","#584737"),null,area);
            Glow(d,new Point(moon.X,h*.63),w*.42,h*.95,"#714F6376");
            Glow(d,new Point(moon.X,h*.72),w*.28,h*.64,"#D4EAB368");
            Glow(d,moon,r*2.45,r*2.45,"#A5F9D588");
            var dust=B("#C3F9DEA8");var ash=B("#78EBF0FD");
            for(int i=0;i<(small?41:128);i++){
                double x=(.26+.74*rng.NextDouble())*w,y=rng.NextDouble()*h*.65,z=(.24+Math.Pow(rng.NextDouble(),3)*.76)*(small?.72:1);
                d.DrawEllipse(i%3==0?dust:ash,null,new Point(x,y),z,z);
            }
            d.DrawEllipse(null,Pen("#63E7CC8B",.72),moon,r*1.16,r*1.16);
            d.PushTransform(new RotateTransform(-14,moon.X,moon.Y));
            d.DrawEllipse(null,Pen("#80E1BD7C",.72),moon,r*2.2,r*.76);
            d.DrawEllipse(dust,null,new Point(moon.X-r*2.2,moon.Y),1.55,1.55);
            d.Pop();
            d.DrawEllipse(Gradient(64,"#FFF8D9","#F8D98F","#DA9244"),Pen("#FFF2C6",.8),moon,r,r);
            d.PushClip(new EllipseGeometry(moon,r,r));
            var fleck=B("#35BE7825");
            for(int i=0;i<(small?64:360);i++){
                var p=new Point(moon.X+(rng.NextDouble()*2-1)*r,moon.Y+(rng.NextDouble()*2-1)*r);
                d.DrawEllipse(fleck,null,p,rng.NextDouble()*1.35,.35);
            }
            d.Pop();
            Star(d,moon.X-r*1.64,h*.225,small?3.2:5.8);
            Star(d,moon.X+r*1.56,h*.155,small?1.8:3.8);
            if(!small&&!betweenCards)Star(d,w*.515,h*.29,3.4);
            // Successive ink washes, then a fine broken gold ridge on the lit side.
            Ridge(d,w,h,moon.X,.58,.13,.31,0,Gradient(90,"#64584B","#494045","#252633"),"#8BFFE5AF",true);
            Ridge(d,w,h,moon.X,.66,.20,.25,1,Gradient(90,"#454454","#252836","#111725"),"#D8E6B773",true);
            Ridge(d,w,h,moon.X,.734,.25,.32,2,Gradient(90,"#222539","#0F1522","#080E18"),"#B9FFD087",true);
            double horizon=h*.728;
            d.DrawRectangle(Gradient(90,"#514239","#1C2332","#0D121E"),null,new Rect(0,horizon,w,h-horizon));
            Glow(d,new Point(moon.X,horizon),w*.17,h*.29,"#7DEAA653");
            var pale=Pen("#F6FFE5AF",small?.65:.94);var gold=Pen("#B2FEBA58",.66);var dim=Pen("#616D8399",.62);
            for(int i=0;i<(small?55:176);i++){
                double z=rng.NextDouble(),spread=r*(.16+z*.87);
                double x=moon.X+(rng.NextDouble()+rng.NextDouble()-1)*spread*1.47;
                if(i%4==0)x=(.25+.75*rng.NextDouble())*w;
                double y=horizon+z*h*.264,dx=(.03+.44*rng.NextDouble())*r;
                d.DrawLine(i%4==0?dim:i%3==0?pale:gold,new Point(x,y),new Point(x+dx,y));
            }
            Ridge(d,w,h,moon.X,1.16,.59,.18,3,Gradient(90,"#202332","#070B14"),"#BFDBA761",false);
            if(!betweenCards)d.DrawRectangle(Gradient(0,"#FF0C101C","#F80D121F","#CC101623","#00101623"),null,new Rect(0,0,w*(small?.81:.65),h));
            d.Pop();
        }
        static void Ridge(DrawingContext d,double w,double h,double valley,double low,double slope,double length,int band,Brush fill,string rim,bool peaks){
            int samples=Math.Max(1,(int)Math.Ceiling(w/2));
            var points=new Point[samples+1];
            for(int i=0;i<=samples;i++){
                double x=w*i/samples,offset=(x-valley)/w,v=offset/length;
                double distance=Math.Min(1,Math.Abs(offset)/(offset>0?.221:.328));
                double main=Math.Abs(Math.Sin(v*3.34+band*.8))*.53+Math.Sin(v*10.1-band)*.15;
                double detail=.068*Math.Sin(19*v)+.042*Math.Cos(43*v)+.019*Math.Sin(130*v)+.01*Math.Cos(300*v);
                double y=low-slope*distance-(peaks?.26:.24)*(main+detail)*(.23+distance);
                points[i]=new Point(x,h*y);
            }
            var ridge=new StreamGeometry();
            using(var c=ridge.Open()){
                c.BeginFigure(new Point(0,h+1),true,true);
                c.LineTo(points[0],false,false);
                for(int i=1;i<samples+1;i++)c.LineTo(points[i],true,true);
                c.LineTo(new Point(w,h+1),false,false);
            }
            ridge.Freeze();
            d.DrawGeometry(fill,Pen(rim,peaks?.71:1.07),ridge);
            var glint=Pen("#CAFFE5A4",1.12);
            for(int i=2;i<samples+1;i++){
                var p=points[i];var q=points[i-1];
                if((p.Y-q.Y)*(valley-p.X)>0&&Math.Abs(p.Y-q.Y)>.62&&i%5!=0)d.DrawLine(glint,q,p);
            }
            if(!peaks){
                d.PushClip(ridge);
                for(int j=1;j<=5;j++){
                    d.PushTransform(new TranslateTransform(-j*1.55,2.45*j));
                    d.DrawGeometry(null,Pen(j==2?"#67D7AE70":"#3CCAB487",.62),ridge);d.Pop();
                }
                d.Pop();
            }
        }
        internal static void Trim(DrawingContext d,double w,double h,bool dock){
            // Keep the gilding out of the window controls and the dock icon row.
            double width=dock?w*.26:w*.48,height=dock?h*.18:h*.13;
            if(!dock)d.PushOpacityMask(Gradient(0,"#EDFFFFFF","#F5FFFFFF","#52FFFFFF","#29FFFFFF"));
            for(int i=0;i<6;i++){
                double dy=height*i/9;
                var ribbon=new StreamGeometry();
                using(var c=ribbon.Open()){
                    c.BeginFigure(new Point(w-width,h+2+dy),false,false);
                    c.BezierTo(new Point(w-width*.57,h-height*1.06+dy),
                        new Point(w-width*.29,h-height*.19+dy),new Point(w+1,h-height*1.19+dy),true,true);
                }
                ribbon.Freeze();d.DrawGeometry(null,Pen(i==2?"#A1DBB369":"#46C9AF85",i==2?1.15:.68),ribbon);
            }
            if(!dock){
                d.Pop();
                Star(d,w*.923,h*.914,5.4);Star(d,w*.941,h*.901,2.8);
                d.DrawLine(Pen("#50E2BF74",1),new Point(w*.24,.5),new Point(w*.76,.5));
            }else Star(d,w-15,h*.78,3);
        }
    }
}
