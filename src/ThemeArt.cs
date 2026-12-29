using System;
using System.Windows;
using System.Windows.Media;
namespace Xingyu {
    // Seven original retained-vector art directions. No bitmaps, wallpaper capture,
    // shader loops or per-frame randomization. The crystal theme keeps its former art.
    static partial class ThemeArt {
        static Brush B(string color){return UI.Paint(UI.Parse(color));}
        static Pen P(string color,double width){var p=new Pen(B(color),width);p.Freeze();return p;}
        static Brush G(string a,string b,double angle){var brush=new LinearGradientBrush(UI.Parse(a),UI.Parse(b),angle);brush.Freeze();return brush;}
        static Brush Glow(string color){var c=UI.Parse(color);var b=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));b.Freeze();return b;}
        static void Path(DrawingContext d,string path,Brush fill,Pen pen=null){d.DrawGeometry(fill,pen,Geometry.Parse(path));}
        static void Flower(DrawingContext d,double x,double y,double size,double tilt,bool bright){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(tilt));d.PushTransform(new ScaleTransform(size,size));
            var petal=G(bright?"#FFF8FC":"#AFF6C7DC",bright?"#E88CB9":"#25C66FA4",90);
            for(int n=0;n<5;n++){d.PushTransform(new RotateTransform(n*72));d.DrawEllipse(petal,null,new Point(0,-.56),.34,.65);d.Pop();}
            d.DrawEllipse(B(bright?"#E8A568":"#B4DFA265"),null,new Point(0,0),.22,.22);
            d.Pop();d.Pop();d.Pop();
        }
        static void Orbit(DrawingContext d,double x,double y,double rx,double ry,double angle,Pen pen){
            d.PushTransform(new RotateTransform(angle,x,y));d.DrawEllipse(null,pen,new Point(x,y),rx,ry);d.Pop();
        }
        static void Leaf(DrawingContext d,double x,double y,double angle,string color,double length,double width){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(angle));
            d.DrawEllipse(B(color),null,new Point(length*.42,0),length*.53,width);
            d.Pop();d.Pop();
        }
        static void Bamboo(DrawingContext d,double x,double y,double h,double lean,string color,double width){
            d.DrawLine(P(color,width),new Point(x,y),new Point(x+lean*h,y+h));
            for(int n=1;n<5;n++){
                double yy=y+n*h/5,xx=x+lean*(yy-y);
                d.DrawLine(P(color,.8),new Point(xx-6,yy),new Point(xx+6,yy));
                Leaf(d,xx,yy,-145-n*4,color,24,3);Leaf(d,xx,yy+5,-25+n*4,color,29,3.5);
            }
        }
        static void Snow(DrawingContext d,double x,double y,double r,string color){
            for(int n=0;n<3;n++){double a=n*Math.PI/3;
                var dx=Math.Cos(a)*r;var dy=Math.Sin(a)*r;
                d.DrawLine(P(color,.9),new Point(x-dx,y-dy),new Point(x+dx,y+dy));}
        }
        static void Macaron(DrawingContext d,double x,double y,double size,double angle,string top,string bottom,string cream){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(angle));d.PushTransform(new ScaleTransform(size,size));
            d.DrawEllipse(B("#27815A9A"),null,new Point(4,12),32,12);
            d.DrawEllipse(G(bottom,top,90),P("#50FFFFFF",.7),new Point(0,6),29,12);
            d.DrawRoundedRectangle(B(cream),null,new Rect(-27,-3,54,9),4,4);
            d.DrawEllipse(G(top,bottom,75),P("#92FFFFFF",1),new Point(0,-7),29,13);
            d.DrawEllipse(B("#75FFFFFF"),null,new Point(-10,-12),13,3.5);
            d.Pop();d.Pop();d.Pop();
        }
        static void Citrus(DrawingContext d,double x,double y,double r){
            d.DrawEllipse(B("#D7E5C46A"),null,new Point(x+2,y+3),r,r);
            d.DrawEllipse(G("#FFF8A9","#F2D174",46),P("#FDFFF9D3",2),new Point(x,y),r,r);
            d.DrawEllipse(B("#FFFEF0"),null,new Point(x,y),r*.82,r*.82);
            d.DrawEllipse(B("#FFF1A6"),null,new Point(x,y),r*.72,r*.72);
            for(int i=0;i<8;i++){double a=(i+.15)*Math.PI/4;d.DrawLine(P("#FFFDF3",1.5),new Point(x,y),new Point(x+Math.Cos(a)*r*.73,y+Math.Sin(a)*r*.73));}
            d.DrawEllipse(B("#FFFCEF"),null,new Point(x,y),r*.10,r*.10);
        }
        internal static void Hero(DrawingContext d,int theme,double width,double height){
            if(theme==2){JadeHero(d,width,height);return;}
            d.PushTransform(new ScaleTransform(width/850,height/152));
            if(theme==0){
                // Ivory stationery and crimson lacquer, with folded satin and a pearl moon.
                d.DrawRectangle(G("#FFF6E9","#F4DBD3",8),null,new Rect(0,0,850,152));
                Path(d,"M 482,152 Q 575,117 592,49 Q 606,7 688,0 H 850 V 152 Z",G("#B32E43","#6B1529",75));
                Path(d,"M 542,152 C 642,152 609,62 719,79 Q 780,85 850,31 V 59 Q 790,113 721,103 C 622,82 659,152 560,152 Z",G("#F2A8A0","#B72941",25));
                Path(d,"M 559,151 C 647,147 613,64 719,80 Q 780,85 850,32",null,P("#DCFAD8CC",1.3));
                d.DrawEllipse(Glow("#A4FFDEBC"),null,new Point(749,43),95,66);
                d.DrawEllipse(G("#FFFDF0","#E9C6B8",75),P("#BFFFEEE0",1.2),new Point(749,45),30,30);
                Path(d,"M 659,20 Q 695,8 718,17 M 794,100 Q 817,94 836,105",null,P("#CFF8C5AD",1.1));
                d.DrawRectangle(G("#FAFFF6E9","#00FFF6E9",0),null,new Rect(0,0,485,152));
            }else if(theme==1){
                // White porcelain and a fan of spring blossoms. No lavender base.
                d.DrawRectangle(G("#FFFFFF","#FFF0F1",10),null,new Rect(0,0,850,152));
                d.DrawEllipse(Glow("#D9FFFFFF"),null,new Point(722,42),185,107);
                var origin=new Point(718,127);
                for(int n=0;n<10;n++){
                    double angle=(n+1)*Math.PI/11;
                    var pt=new Point(origin.X+Math.Cos(angle)*115,origin.Y-Math.Sin(angle)*108);
                    d.DrawLine(P("#6FD9A5AF",.85),origin,pt);
                }
                Path(d,"M 611,79 Q 719,-36 825,79 Q 782,122 719,132 Q 656,122 611,79 Z",G("#FFF9F8","#FAD7D9",80),P("#A9DDA3AF",1.0));
                for(int n=0;n<10;n++){double angle=(n+1)*Math.PI/11;d.DrawLine(P("#34C48C9B",.7),origin,new Point(origin.X+Math.Cos(angle)*107,origin.Y-Math.Sin(angle)*103));}
                Path(d,"M 850,29 Q 789,23 751,65 Q 715,93 652,99 M 751,65 Q 746,32 719,20",null,P("#B2936B72",2));
                foreach(var q in new[]{new[]{799d,29d,13d},new[]{772d,44d,16d},new[]{750d,68d,13d},new[]{718d,25d,11d},new[]{696d,86d,14d},new[]{654d,101d,12d}})Flower(d,q[0],q[1],q[2],q[0]%40,true);
                var rand=new Random(21);for(int i=0;i<8;i++){double x=548+rand.NextDouble()*280,y=15+rand.NextDouble()*130;d.PushTransform(new RotateTransform(i*27,x,y));d.DrawEllipse(B("#94F0B6C1"),null,new Point(x,y),2,4);d.Pop();}
                d.DrawRectangle(G("#FCFFFFFF","#00FFFFFF",0),null,new Rect(0,0,485,152));
            }else if(theme==4){
                // Bright coastal postcard: turquoise surf, warm sand, coral umbrella and stylized gulls.
                d.DrawRectangle(G("#DAF5F1","#90D9E0",12),null,new Rect(0,0,850,152));
                d.DrawEllipse(Glow("#DDFFF9E0"),null,new Point(736,30),140,90);
                d.DrawEllipse(B("#FFF3C7"),null,new Point(736,35),24,24);
                Path(d,"M 430,92 Q 550,54 660,80 T 850,61 V 152 H 430 Z",G("#6CC7CB","#2598B4",75));
                Path(d,"M 430,119 Q 560,92 656,122 T 850,101 V 152 H 430 Z",B("#FFEDCF"));
                Path(d,"M 430,118 Q 560,91 656,121 T 850,100",null,P("#F0FAFFFA",3));
                Path(d,"M 646,152 Q 728,124 850,141 V 152 Z",B("#E5BB9C"));
                d.DrawLine(P("#9B6E61",2),new Point(756,77),new Point(757,133));
                Path(d,"M 704,78 Q 752,20 805,78 Q 782,67 756,81 Q 732,65 704,78 Z",B("#F5A38A"),P("#F9F5E5",1.4));
                Path(d,"M 724,72 Q 751,34 756,81 Q 780,66 785,73 Q 773,40 756,47",B("#FFF4D9"));
                Path(d,"M 573,24 Q 580,14 588,24 Q 596,14 603,24 M 815,32 Q 820,25 827,32 Q 834,25 839,32",null,P("#9C347D91",1.6));
                d.DrawRectangle(G("#FADAF5F1","#00DAF5F1",0),null,new Rect(0,0,490,152));
            }else if(theme==5){
                // Pastel confectionery: candy ribbons and hand-made macarons in four distinct colors.
                var rainbow=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(UI.Parse("#DFF9EA"),0),new GradientStop(UI.Parse("#D5EFFC"),.42),
                    new GradientStop(UI.Parse("#FFF0CB"),.73),new GradientStop(UI.Parse("#F7CCBF"),1)},12);
                d.DrawRectangle(rainbow,null,new Rect(0,0,850,152));
                Path(d,"M 460,152 Q 531,95 590,130 Q 693,64 760,119 Q 801,96 850,114 V 152 Z",B("#A2FFF7D9"));
                d.DrawEllipse(Glow("#B8FFFFFF"),null,new Point(711,63),180,106);
                foreach(var v in new[]{new[]{570d,26d,18d},new[]{802d,28d,23d},new[]{682d,15d,11d},new[]{581d,116d,10d}}){
                    d.DrawEllipse(B("#83FFFFFF"),P("#7EFFFFFF",1.2),new Point(v[0],v[1]),v[2],v[2]);}
                Macaron(d,632,91,1.12,-18,"#F8CEE5","#EAA8D1","#FFF4ED");
                Macaron(d,713,49,1.05,14,"#D7BFF5","#BCA4EC","#FFF3FA");
                Macaron(d,771,105,1.0,-12,"#C5F1DF","#8DDCC5","#FFF8DD");
                Macaron(d,808,56,.62,19,"#FFEDB2","#F6D484","#FFF8E8");
                Path(d,"M 507,68 Q 564,31 604,51 M 735,133 Q 797,148 850,116",null,P("#A7FFFFFF",2));
                d.DrawRectangle(G("#F9DEF8EE","#00DEF8EE",0),null,new Rect(0,0,485,152));
            }else if(theme==6){
                // Warm scrapbook collage: paper arcs, a botanical sprig and coffee-toned linework.
                d.DrawRectangle(G("#FFF9EC","#E8C7A5",15),null,new Rect(0,0,850,152));
                d.DrawEllipse(B("#B6FFF4D9"),null,new Point(704,74),104,104);
                d.DrawEllipse(B("#A3DBA974"),null,new Point(737,122),76,76);
                d.PushTransform(new RotateTransform(-9,660,74));
                d.DrawRoundedRectangle(B("#D6FFFDF4"),P("#AAC2A585",.8),new Rect(608,21,112,114),4,4);
                for(int i=0;i<5;i++)d.DrawLine(P("#56C29D76",.8),new Point(622,44+i*15),new Point(704,44+i*15));
                d.DrawRectangle(B("#A8D2A26B"),null,new Rect(635,12,55,15));d.Pop();
                Path(d,"M 746,143 Q 719,95 766,17",null,P("#967D58",2));
                for(int i=0;i<5;i++){double y=30+i*20,x=761-i*6;
                    Leaf(d,x-6,y,-32,"#A4987C",20,6);Leaf(d,x+7,y+8,146,"#C3A16D",20,6);}
                d.DrawRectangle(G("#F8FFF9EC","#00FFF9EC",0),null,new Rect(0,0,465,152));
            }else if(theme==7){
                // Lemon soda and fresh mint. Layered streams, translucent bubbles and citrus slices.
                d.DrawRectangle(G("#FFFAE0","#D2F1DB",10),null,new Rect(0,0,850,152));
                Path(d,"M 470,152 Q 560,86 646,116 Q 722,141 850,75 V 152 Z",B("#A9B7E9D8"));
                Path(d,"M 520,0 Q 615,65 692,34 Q 771,-8 850,49 V 0 Z",B("#9DEFF6B7"));
                d.DrawEllipse(Glow("#BDFFFFFF"),null,new Point(693,62),190,105);
                Citrus(d,690,68,47);Citrus(d,784,111,38);
                Leaf(d,737,28,-35,"#94CCB4",33,10);Leaf(d,753,32,-120,"#66BFA0",29,9);
                var rng=new Random(36);
                for(int i=0;i<20;i++){double x=520+rng.NextDouble()*328,y=10+rng.NextDouble()*130,r=2+rng.NextDouble()*6;
                    d.DrawEllipse(B("#45FFFFFF"),P("#C9FFFFFF",.9),new Point(x,y),r,r);}
                Path(d,"M 509,130 Q 620,99 685,132 Q 747,160 850,101",null,P("#A5FFFFFF",2));
                d.DrawRectangle(G("#F9FFFAE0","#00FFFAE0",0),null,new Rect(0,0,470,152));
            }
            d.Pop();
        }
        // Light celadon glaze, rainfall and concentric water rings. The illustration
        // stays on the right so the name and content never compete with artwork.
        static void JadeHero(DrawingContext d,double w,double h){
            var rect=new Rect(0,0,w,h);
            d.PushClip(new RectangleGeometry(rect,12,12));
            d.DrawRectangle(G("#F7FDF9","#B9DED3",17),null,rect);
            double scale=Math.Min(h/152,w/(w<150?228:318));
            double x=w*(w<150?.68:.79),y=h*.51;
            d.DrawEllipse(Glow("#ADFFFFFF"),null,new Point(x,y),156*scale,105*scale);
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(scale,scale));
            // A luminous porcelain dish seen slightly from above, with a rippling
            // pool of translucent jade glaze and delicate engraved rim.
            d.DrawEllipse(Glow("#6573AD9F"),null,new Point(11,38),122,35);
            d.DrawEllipse(G("#E7FAF1","#7DBDAF",80),P("#E6FFFFFF",2),new Point(0,11),110,44);
            d.DrawEllipse(G("#F6FEFA","#B0DBCE",64),P("#A67CBBAC",.9),new Point(0,-1),107,42);
            d.DrawEllipse(G("#F3FFF8","#75BEAE",114),P("#DCFFFFFF",2),new Point(0,-1),86,31);
            for(int i=0;i<5;i++){
                double rx=15+i*15,ry=rx*.35;
                d.DrawEllipse(null,P(i%2==0?"#BEFFFFFF":"#7399C7B8",.8),new Point(-6,-3),rx,ry);
            }
            var rain=new Random(629);
            for(int i=0;i<17;i++){
                double u=-92+rain.NextDouble()*184,v=-77+rain.NextDouble()*50;
                d.DrawLine(P(i%3==0?"#BFFFFFFF":"#6682B8AF",.9),new Point(u,v),new Point(u-7,v+17));
            }
            Path(d,"M -5,-74 C -8,-57 -23,-42 -23,-29 C -23,-16 -9,-11 0,-16 C 11,-22 10,-34 4,-47 Z",
                G("#B4FFFFFF","#A86FB6AC",95),P("#D5FFFFFF",1.2));
            d.DrawEllipse(B("#CFFFFFFF"),null,new Point(-10,-32),3.1,8);
            Glint(d,-64,-20,5,"#FFFFFFFF");Glint(d,55,13,4,"#F5FFFFFF");
            d.Pop();d.Pop();
            d.DrawRectangle(G("#F8F7FDF9","#00F7FDF9",0),null,new Rect(0,0,w*.59,h));
            d.DrawRoundedRectangle(null,P("#80FFFFFF",1),new Rect(.5,.5,Math.Max(0,w-1),Math.Max(0,h-1)),12,12);
            d.Pop();
        }
        static void JadeTrim(DrawingContext d,double w,double h,bool dock){
            var x=w*.86;var y=h+(dock?9:28);
            for(int i=0;i<4;i++)d.DrawEllipse(null,P(i%2==0?"#A3FFFFFF":"#5899BCAB",.85),
                new Point(x,y),w*(.09+.062*i),dock?10+i*6:18+i*19);
            for(int i=0;i<(dock?7:14);i++){
                double xx=w*(.78+.21*(i+1)/(dock?8:15d)),yy=(i*17)%Math.Max(1,h*.17);
                d.DrawLine(P("#6883BAB0",.72),new Point(xx,yy),new Point(xx-5,yy+11));
            }
            Glint(d,w*.93,8,dock?3:5,"#FFFFFF");
        }
        internal static void Decor(DrawingContext d,int theme,double w,double h,bool dock){
            d.PushOpacity(dock?.64:.72);
            var bounds=new Rect(0,0,w,h);
            d.PushClip(new RectangleGeometry(bounds));
            if(theme==0){
                var geo=new StreamGeometry();using(var c=geo.Open()){c.BeginFigure(new Point(w*.76,0),false,false);
                    c.BezierTo(new Point(w*.83,h*.18),new Point(w*.94,h*.03),new Point(w,h*.26),true,false);}
                geo.Freeze();d.DrawGeometry(null,P("#72B1394D",1.1),geo);
                for(int i=0;i<3;i++)d.DrawEllipse(B("#60BA5B61"),null,new Point(w-17-i*13,18+i*7),1.5,1.5);
            }else if(theme==1){
                double x=w*.95,y=dock?h*.35:h*.09;
                Path(d,String.Format(System.Globalization.CultureInfo.InvariantCulture,"M {0},{1} Q {2},{3} {4},{5}",w*.80,0,w*.92,h*.08,w,h*.34),null,P("#53A96D7D",1.2));
                for(int i=0;i<(dock?3:6);i++)Flower(d,x-i*15,y+i*8,dock?5:10+i%2*3,i*24,false);
                for(int i=0;i<4;i++)d.DrawEllipse(B("#6FDFA0AC"),null,new Point(20+i*18,h-12-i*7),2.7,1.4);
            }else if(theme==2){
                JadeTrim(d,w,h,dock);
            }else if(theme==4){
                for(int i=0;i<3;i++){
                    var geo=new StreamGeometry();using(var c=geo.Open()){
                        c.BeginFigure(new Point(w*.72,8+i*7),false,false);
                        c.BezierTo(new Point(w*.83,28+i*7),new Point(w*.91,-2+i*7),new Point(w,16+i*7),true,false);}
                    geo.Freeze();d.DrawGeometry(null,P(i==1?"#65FFFFFF":"#3B389DB7",1.1),geo);
                }
                for(int i=0;i<4;i++)d.DrawEllipse(B("#52E9A27D"),null,new Point(w-12-i*13,Math.Max(3,h-10-i*3)),1.4,1.4);
            }else if(theme==5){
                for(int i=0;i<4;i++){
                    var c=new[]{"#60E8ADD7","#65C3A9F4","#60A8DCF8","#60A0DCC5"}[i];
                    double r=dock?8:16+i*5;
                    d.DrawEllipse(B(c),P("#65FFFFFF",.8),new Point(w*.94-i*22,h*.14+i*8),r,r);
                }
            }else if(theme==6){
                for(int i=0;i<3;i++)d.DrawEllipse(null,P("#42C89A6C",.85),new Point(w*.94,h*.07),30+i*13,20+i*10);
                for(int i=0;i<4;i++)Leaf(d,w*.93-i*13,h*.16+i*9,-35,"#36A08B64",10,3);
            }else if(theme==7){
                for(int i=0;i<(dock?4:10);i++){
                    double x=w*.93-i*21,y=7+(i*19)%Math.Max(10,h*.35),r=(dock?2:3)+i%4;
                    d.DrawEllipse(B("#32FFFFFF"),P("#60B0D9B9",.85),new Point(x,y),r,r);
                }
                d.DrawEllipse(null,P("#6BF2D37C",1.2),new Point(w-10,10),dock?16:34,dock?16:34);
            }
            d.Pop();d.Pop();
        }
    }
    sealed class ThemeDecoration:FrameworkElement {
        readonly int theme;readonly bool dock;
        public ThemeDecoration(int look,bool bar){theme=look;dock=bar;IsHitTestVisible=false;Focusable=false;}
        protected override void OnRender(DrawingContext d){if(ActualWidth>0&&ActualHeight>0)ThemeArt.Decor(d,theme,ActualWidth,ActualHeight,dock);}
    }
}
