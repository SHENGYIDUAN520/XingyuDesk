using System;
using System.Windows;
using System.Windows.Media;

namespace Xingyu {
    // The same six original landscapes are used by the stage and its miniature
    // selectors. Only the particles animate. The desktop keeps its own wallpaper.
    sealed class SceneArt:FrameworkElement {
        static readonly DrawingGroup[] scenes=new DrawingGroup[6];
        static readonly string[][] palettes={
            new[]{"#0B1543","#35469B","#ED9FC0","#7686DF","#344C9A","#13295F","#091536","#9CE4FF"},
            new[]{"#071F3D","#126081","#83E0E6","#A8E4F4","#3F8CA6","#184868","#09263E","#73FFD5"},
            new[]{"#502853","#AD537D","#FFCF9C","#F49C9C","#B65D87","#672F61","#391E43","#FFE7B4"},
            new[]{"#04293A","#0A646B","#84D8BA","#3AAFA2","#156B70","#0A424F","#05242F","#D5FF88"},
            new[]{"#1D1B4C","#525096","#EF91B2","#9F72CB","#584494","#252954","#101936","#78EEFF"},
            new[]{"#062552","#115295","#4DB5D4","#3A8DCF","#174790","#0A3378","#081B4E","#64F4FF"}
        };
        readonly int id;
        readonly bool mini;
        public SceneArt(int key,bool small=false){
            id=Math.Max(0,Math.Min(5,key));mini=small;IsHitTestVisible=false;
        }
        static Color C(string s){return UI.Parse(s);}
        static Brush B(string s){return UI.Paint(C(s));}
        static SolidColorBrush Alpha(string s,int a){return UI.Paint(UI.Alpha(C(s),a));}
        static Brush Glow(string hex,byte alpha){
            return new RadialGradientBrush(UI.Alpha(C(hex),alpha),UI.Alpha(C(hex),0));
        }
        static Brush Shade(string a,string b,double angle){return new LinearGradientBrush(C(a),C(b),angle);}
        static Geometry G(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        static void Pine(DrawingContext d,double x,double y,double h,Brush brush){
            var g=new StreamGeometry();
            using(var path=g.Open()){
                path.BeginFigure(new Point(x,y-h),true,true);
                for(int i=0;i<5;i++){
                    path.LineTo(new Point(x+h*(.074+.027*i),y-h*(.69-.163*i)),false,false);
                    path.LineTo(new Point(x+h*(.019+.017*i),y-h*(.73-.163*i)),false,false);
                }
                path.LineTo(new Point(x,y),false,false);
                for(int i=4;i>=0;i--){
                    path.LineTo(new Point(x-h*(.019+.017*i),y-h*(.73-.163*i)),false,false);
                    path.LineTo(new Point(x-h*(.074+.027*i),y-h*(.69-.163*i)),false,false);
                }
            }
            d.DrawGeometry(brush,null,g);
        }
        static void Woods(DrawingContext d,string[] p,Random rand,bool deep){
            int count=deep?110:51;
            for(int i=0;i<count;i++){
                double x=225+rand.NextDouble()*650;
                double flank=Math.Abs(x-570)/325;
                if(flank<.33)continue;
                double y=157-19*flank+Math.Sin(.05*x)*2;
                double tree=(deep?12:4)+flank*(deep?90:42)*rand.NextDouble();
                Pine(d,x,y,tree,B(p[5]));
            }
        }
        static void City(DrawingContext d,string[] p,Random rand){
            for(int pass=0;pass<3;pass++){
                for(double x=260;x<864;){
                    double width=6+rand.Next(24),top=149-rand.Next(13,70)-12*pass;
                    if(x>525&&x<649)top+=26;
                    d.DrawRectangle(B(p[4+pass]),null,new Rect(x,top,width,158-top));
                    if(rand.Next(3)==0){
                        d.DrawRectangle(B(p[4+pass]),null,new Rect(x+width*.4,top-11,width*.14,12));
                        d.DrawEllipse(B("#FFACCA"),null,new Point(x+width*.47,top-11),1,1);
                    }
                    if(pass>0){
                        var lum=Alpha(rand.Next(2)==0?"#FFACBE":"#89E9FE",119);
                        for(double xx=x+3;xx<x+width-2;xx+=4)
                            for(double y=top+4;y<150;y+=6)if(rand.Next(3)==0)d.DrawRectangle(lum,null,new Rect(xx,y,1.8,2.5));
                        d.DrawLine(new Pen(lum,1),new Point(x,top),new Point(x+width,top));
                    }
                    x+=width+rand.Next(4);
                }
            }
            d.DrawGeometry(B(p[6]),null,G("M 690,154 L 698,63 705,60 710,11 714,56 722,62 731,154 Z"));
            d.DrawGeometry(B("#B088EFFF"),null,G("M 705,60 L 711,38 719,73 713,67 713,132 710,132 710,66 Z"));
            d.DrawLine(new Pen(B("#FAACCB"),2),new Point(283,154),new Point(860,154));
        }
        static void Blossom(DrawingContext d,Random rand){
            var wood=B("#542447");
            d.DrawGeometry(wood,null,G("M 866,4 Q 821,7 776,29 Q 729,48 677,17 Q 709,45 749,43 L 701,62 683,83 Q 743,40 811,34 L 868,25 Z"));
            d.DrawGeometry(wood,null,G("M 864,15 Q 805,41 798,99 L 794,59 756,80 775,57 814,24 Z"));
            for(int i=0;i<160;i++){
                double x=682+rand.NextDouble()*200;
                double y=16+24*Math.Sin(x*.028)+rand.NextDouble()*50-28;
                if(i%4==0){x-=82;y+=37;}
                var b=B(new[]{"#E983A3","#FAC1CB","#FFDFD9","#CE678F"}[i%4]);
                double r=rand.Next(5,19)*.1;
                for(int j=0;j<5;j++){
                    double a=j*1.256;
                    d.DrawEllipse(b,null,new Point(x+Math.Cos(a)*r*1.5,y+Math.Sin(a)*r*1.5),r,r*1.3);
                }
                d.DrawEllipse(B("#FFF2C5"),null,new Point(x,y),.72,.72);
            }
        }
        static void Depth(DrawingContext d,string[] p,Random rand){
            for(int i=0;i<12;i++){
                double x=520+rand.Next(310),width=rand.Next(8,47);
                var beam=new StreamGeometry();
                using(var path=beam.Open()){
                    path.BeginFigure(new Point(x,0),true,true);
                    path.LineTo(new Point(x+width,0),false,false);
                    path.LineTo(new Point(x+width-86,201),false,false);
                    path.LineTo(new Point(x-141,201),false,false);
                }
                d.DrawGeometry(Shade("#3222FFFF","#0037FFFF",90),null,beam);
            }
            for(int i=0;i<15;i++){
                double x=408+rand.Next(356),y=36+rand.Next(91);
                double scale=.26+rand.NextDouble()*.60;
                d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(scale,scale));
                d.DrawGeometry(Alpha(p[6],166),null,G("M -13,0 Q -4,-8 7,-1 L 15,-5 14,5 7,1 Q -4,8 -13,0 Z"));
                d.Pop();d.Pop();
            }
        }
        static void Shore(DrawingContext d,string[] p,Random rand,int kind){
            d.DrawRectangle(Shade(p[4],p[6],90),null,new Rect(0,154,864,50));
            for(int j=0;j<320;j++){
                double x=rand.Next(864),y=155+rand.NextDouble()*50;
                double width=rand.NextDouble()*31;
                var pen=new Pen(Alpha(j%3==0?p[2]:p[3],rand.Next(28,116)),.32+rand.NextDouble()*1.14);
                d.DrawLine(pen,new Point(x,y),new Point(x+width,y));
            }
            for(int i=0;i<60;i++){
                double x=571+(rand.NextDouble()-.5)*(42+i*.88);
                double y=155+rand.NextDouble()*47;
                d.DrawEllipse(Alpha(p[7],rand.Next(58,207)),null,new Point(x,y),rand.Next(1,15),rand.NextDouble()*.8);
            }
            d.DrawGeometry(B(p[6]),null,G("M 867,116 Q 841,124 815,138 Q 751,151 702,161 L 661,169 751,169 776,172 864,170 Z M 0,131 L 218,147 Q 340,148 458,183 L 330,188 0,185 Z"));
            if(kind!=4)for(int i=0;i<30;i++){
                double x=i<14?205+rand.Next(147):802+rand.Next(63);
                Pine(d,x,x<400?158+(x-240)*.12:148-(x-802)*.39,rand.Next(11,41),B(p[6]));
            }
            if(kind!=4){
                d.DrawGeometry(B(p[6]),null,G("M 765,151 L 765,128 779,118 798,126 798,150 Z M 760,131 L 777,116 790,118 805,130 785,128 778,122 Z"));
                d.DrawRectangle(B("#FFD889"),null,new Rect(770,131,7,7));
                d.DrawRectangle(B("#FFE2AB"),null,new Rect(782,131,3,7));
                d.DrawEllipse(Glow("#FFB960",117),null,new Point(775,134),20,17);
                for(int j=0;j<24;j++)d.DrawEllipse(Alpha("#FFCC89",rand.Next(74,190)),null,new Point(770+rand.Next(9),173+rand.Next(20)),rand.Next(1,8),.48);
                d.DrawGeometry(B(p[6]),null,G("M 558,177 L 590,177 585,181 563,181 Z M 573,176 L 573,148 560,175 Z"));
                d.DrawGeometry(Alpha("#FFF1D4",235),null,G("M 575,150 Q 591,164 586,175 L 575,175 Z"));
            }
        }
        static DrawingGroup Paint(int kind){
            var p=palettes[kind];var rand=new Random(2781+kind);
            var group=new DrawingGroup();
            using(var d=group.Open()){
                var sky=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(C(p[0]),0),new GradientStop(C(p[1]),.45),
                    new GradientStop(C(p[2]),.78),new GradientStop(C(p[5]),1)},85);
                d.DrawRectangle(sky,null,new Rect(0,0,864,204));
                d.DrawEllipse(Glow(p[7],118),null,new Point(562,107),223,136);
                if(kind!=5){
                    for(int i=0;i<120;i++){
                        double x=rand.Next(844),y=rand.Next(109),r=rand.NextDouble()*.88;
                        d.DrawEllipse(Alpha("#FFFFFF",rand.Next(40,200)),null,new Point(x,y),r,r);
                    }
                    if(kind==1||kind==0){
                        d.DrawGeometry(Shade("#0058E0FA",kind==1?"#BC5DFFDE":"#4C80CAFF",78),null,G("M 154,2 C 353,192 419,-37 595,42 C 740,93 769,25 877,16 L 880,-10 130,-10 Z"));
                        d.DrawGeometry(Shade("#005AE0FF","#615EFFE3",80),null,G("M 60,0 C 280,160 476,-20 612,46 Q 750,125 900,1 L 900,-2 50,-11 Z"));
                    }
                    d.DrawEllipse(Glow("#FFEACC",143),null,new Point(571,78),82,78);
                    d.DrawEllipse(Shade("#FFFFFC","#FFEACB",75),null,new Point(571,78),27,27);
                    if(kind==0){
                        d.DrawGeometry(null,new Pen(Alpha("#E5FDFF",198),1.15),G("M 547,69 C 489,89 521,110 588,82 C 670,48 595,57 593,58"));
                        d.DrawEllipse(Brushes.White,null,new Point(611,70),2.3,2.3);
                        d.DrawGeometry(null,new Pen(Shade("#00FFFFFF","#EAFFFFFF",140),1.55),G("M 465,-6 L 364,51 M 759,4 L 707,36"));
                    }
                    for(int i=0;i<13;i++){
                        var at=new Point(221+rand.Next(635),51+rand.Next(64));
                        d.DrawEllipse(Glow(p[2],104),null,at,28+rand.Next(62),1+rand.Next(5));
                    }
                    d.DrawGeometry(B(p[3]),null,G("M 0,162 L 0,65 168,88 214,64 281,91 310,86 333,101 377,64 390,73 406,43 423,65 435,62 492,111 503,109 518,116 556,99 572,111 588,108 610,114 664,79 685,93 723,63 747,82 794,43 864,88 864,163 Z"));
                    d.DrawGeometry(Alpha("#E8F7FF",159),null,G("M 333,101 L 377,64 390,73 406,43 423,65 435,62 469,91 434,71 445,85 425,76 411,64 415,81 400,73 388,89 374,74 Z M 672,102 L 723,63 743,79 725,73 731,87 713,79 Z"));
                    d.DrawGeometry(B(p[4]),null,G("M 0,65 L 227,101 286,80 327,115 354,121 403,88 441,108 455,103 537,141 587,127 633,105 651,109 711,88 803,121 864,89 864,164 0,164 Z"));
                    d.DrawGeometry(B(p[5]),null,G("M 0,89 Q 241,50 332,118 L 397,134 417,127 497,150 594,151 648,131 685,127 709,103 762,127 864,73 864,163 0,163 Z"));
                    if(kind==4)City(d,p,rand);else Woods(d,p,rand,kind==3);
                    Shore(d,p,rand,kind);
                    if(kind==2)Blossom(d,rand);
                    if(kind==3)for(int i=0;i<32;i++){
                        var pt=new Point(303+rand.Next(555),34+rand.Next(163));
                        d.DrawEllipse(Glow("#C5FF76",171),null,pt,10,10);
                        d.DrawEllipse(B("#EDFFC1"),null,pt,1.5,1.5);
                    }
                }else{
                    Depth(d,p,rand);
                    d.DrawGeometry(B(p[5]),null,G("M 0,153 Q 176,80 432,178 T 864,113 L 864,205 0,205 Z"));
                    d.DrawGeometry(B(p[6]),null,G("M 0,136 Q 243,176 520,194 T 864,153 L 864,205 0,205 Z"));
                    for(int j=0;j<24;j++){
                        var f=new Point(432+rand.Next(411),25+rand.Next(177));double r=rand.Next(3,15);
                        d.DrawEllipse(Glow("#69EFFF",45),new Pen(Alpha("#B5FFFF",110),.68),f,r,r);
                        d.DrawEllipse(Brushes.White,null,new Point(f.X-r*.42,f.Y-r*.58),1.4,.9);
                    }
                }
                d.DrawRectangle(Shade("#CB040C26","#00051130",0),null,new Rect(0,0,512,204));
            }
            group.Freeze();return group;
        }
        protected override void OnRender(DrawingContext d){
            double w=ActualWidth,h=ActualHeight;
            if(w<1||h<1)return;
            if(scenes[id]==null)scenes[id]=Paint(id);
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),mini?8:18,mini?8:18));
            double factor=mini?h/204:w/864;
            d.PushTransform(new MatrixTransform(factor,0,0,h/204,mini?w*.5-factor*571:0,0));
            d.DrawDrawing(scenes[id]);d.Pop();d.Pop();
        }
    }
}
