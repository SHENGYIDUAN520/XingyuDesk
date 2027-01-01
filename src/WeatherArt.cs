using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Xingyu {
    // Small, static vector illustrations. The artwork is rasterized by WPF at the host DPI.
    static class WeatherArt {
        static Brush Gradient(string from,string to){
            return new LinearGradientBrush(UI.Parse(from),UI.Parse(to),67);
        }
        static Pen Stroke(string color,double width){
            return new Pen(UI.Paint(UI.Parse(color)),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,
                LineJoin=PenLineJoin.Round};
        }
        static void Sun(DrawingContext g){
            var ray=Stroke("#F4A634",4);
            for(int i=0;i<8;i++){
                double angle=i*Math.PI/4;
                var delta=new Vector(Math.Cos(angle),Math.Sin(angle));
                g.DrawLine(ray,new Point(40,40)+delta*25,new Point(40,40)+delta*31);
            }
            g.DrawEllipse(Gradient("#FFDB71","#FF9B33"),null,new Point(40,40),19.5,19.5);
            g.DrawGeometry(null,Stroke("#FFEBAB",2.7),Geometry.Parse("M27 37 Q30 27 40 27"));
        }
        static void Moon(DrawingContext g){
            g.DrawGeometry(Gradient("#FFEAB6","#FFBB4C"),Stroke("#EDAC49",1.3),
                Geometry.Parse("M40 11 A29 29 0 1 0 69 48 C48 56 28 35 40 11Z"));
            g.DrawGeometry(Gradient("#FFDA8A","#FFA03A"),null,
                Geometry.Parse("M58 11 Q59 20 68 21 Q59 22 58 31 Q57 22 48 21 Q57 20 58 11Z M48 30 L50 34 54 36 50 37 48 42 46 37 42 36 46 34Z"));
        }
        internal static Image Icon(int code,bool daylight,double size){
            var drawing=new DrawingGroup();bool light=UI.IsLightPalette;
            using(var g=drawing.Open()){
                g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,80,80));
                if(code>=0&&code<=2){
                    if(code>0)g.PushTransform(new MatrixTransform(.72,0,0,.72,2,0));
                    if(daylight)Sun(g);else Moon(g);
                    if(code>0)g.Pop();
                }
                if(code>0){
                    bool fog=code==45||code==48,storm=code>=95;
                    bool snow=code>=71&&code<=77||code==85||code==86;
                    bool falling=code>=51;
                    g.PushTransform(new TranslateTransform(0,falling||fog?-10:code==3?-2:5));
                    var cloud=Geometry.Parse("M21 62 A14 14 0 0 1 21 34 A20 20 0 0 1 60 36 A13 13 0 0 1 60 62Z");
                    var fill=storm?Gradient("#A2BADE","#5A76AE"):light?
                        Gradient("#EAF5FF","#89B8F3"):Gradient("#FFFFFF","#BDD9FE");
                    g.DrawGeometry(fill,light?Stroke("#7DA6D8",1.5):null,cloud);
                    g.DrawGeometry(null,Stroke(storm?"#CBDDF7":"#FCFFFF",2.8),Geometry.Parse("M29 33 Q36 22 46 26"));
                    g.Pop();
                    if(fog){
                        var mist=Stroke(light?"#7496C1":"#BAD9F6",4);
                        g.DrawLine(mist,new Point(16,60),new Point(60,60));
                        g.DrawLine(mist,new Point(29,69),new Point(67,69));
                    }else if(storm){
                        g.DrawGeometry(Gradient("#FFE46D","#FC9029"),Stroke("#EE9E33",1),
                            Geometry.Parse("M42 40 L29 59 40 59 34 76 55 51 45 51 53 40Z"));
                    }else if(falling){
                        var stroke=Stroke(light?"#337DE1":"#74CEFF",snow?2.7:4.3);
                        for(int i=0;i<3;i++){
                            double x=23+i*17,y=i==1?69:63;
                            if(snow){
                                for(int k=0;k<3;k++){
                                    var axis=new Vector(Math.Sin(k*Math.PI/3),Math.Cos(k*Math.PI/3))*5;
                                    g.DrawLine(stroke,new Point(x,y)-axis,new Point(x,y)+axis);
                                }
                            }else g.DrawLine(stroke,new Point(x+3,y-5),new Point(x-2,y+5));
                        }
                    }
                }
            }
            drawing.Freeze();var image=new DrawingImage(drawing);image.Freeze();
            return new Image{Source=image,Width=size,Height=size,Stretch=Stretch.Uniform,IsHitTestVisible=false};
        }
    }
}
