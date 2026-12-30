using System;
using System.Windows;
using System.Windows.Media;

namespace Xingyu {
    static class PaletteContrast {
        static double Luminance(Color c){return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB;}
        internal static double Ratio(Color a,Color b){
            double x=Luminance(a)+.05,y=Luminance(b)+.05;return Math.Max(x,y)/Math.Min(x,y);
        }
        // Preserve the saved selection. Only move the displayed color as far
        // toward the foreground as the current background requires.
        internal static Color Legible(Color raw,Color ink,Color substrate,double ratio){
            if(Ratio(raw,substrate)>=ratio)return raw;
            var pole=Luminance(ink)>.5?Colors.White:Colors.Black;
            double lo=0,hi=1;
            for(int i=0;i<10;i++){
                double mid=(lo+hi)/2;
                if(Ratio(UI.Mix(raw,pole,mid),substrate)>=ratio)hi=mid;else lo=mid;
            }
            return UI.Mix(raw,pole,hi);
        }
    }

    // The live window and in-app previews keep these brushes. Recolouring them preserves
    // the current player, drag capture, hover delay and in-progress window animations.
    static class IslandPalette {
        sealed class Palette {
            public readonly Color Left,Mid,Right,Ink,Sub,Second;
            public readonly bool Dark;
            public Palette(string left,string mid,string right,string ink,string sub,string second,bool dark=false){
                Left=UI.Parse(left);Mid=UI.Parse(mid);Right=UI.Parse(right);
                Ink=UI.Parse(ink);Sub=UI.Parse(sub);Second=UI.Parse(second);Dark=dark;
            }
        }
        static readonly Palette[] designs={
            new Palette("#62152A","#85263D","#59142D","#FFF9EE","#FFDBD9","#FFE19C",true),
            new Palette("#FFE2EA","#FFFAFC","#FFDEE7","#532839","#744454","#864A82"),
            new Palette("#222331","#0F131F","#31291F","#FFFAEE","#DAD5CE","#B8C6EE",true),
            new Palette("#D8F2FF","#F8FAFF","#E3DFFF","#13294E","#344E76","#6849B8"),
            new Palette("#C4F2EC","#F1FEF9","#B7E6F2","#103E51","#26566A","#006A70"),
            new Palette("#C8F5E4","#E5E9FF","#FFDEDE","#233C58","#435471","#994871"),
            new Palette("#F5E0C1","#FFF9EA","#F3D5BB","#4B3022","#694B36","#536639"),
            new Palette("#FFF4B4","#FBFFE4","#C6F1D9","#1F4533","#355940","#87620C"),
            new Palette("#CFEAFF","#F6FBFF","#DFE3FF","#14355C","#36547B","#6245A1"),
            new Palette("#E8D6FF","#FFF8FF","#FBDDF0","#442457","#614371","#984263")
        };
        internal static readonly SolidColorBrush Text=new SolidColorBrush(),Muted=new SolidColorBrush(),
            Accent=new SolidColorBrush(),Secondary=new SolidColorBrush(),Rail=new SolidColorBrush(),
            Tile=new SolidColorBrush(),OnAccent=new SolidColorBrush(),OnCover=new SolidColorBrush(),
            CpuTile=new SolidColorBrush(),RamTile=new SolidColorBrush(),TileEdge=new SolidColorBrush();
        internal static readonly LinearGradientBrush Plate=new LinearGradientBrush(),Rim=new LinearGradientBrush(),
            Cover=new LinearGradientBrush(),Button=new LinearGradientBrush();
        internal static readonly DrawingBrush ExpandedArt=new DrawingBrush(),CompactArt=new DrawingBrush();
        static IslandPalette(){Apply();}
        internal static double Contrast(Color a,Color b){return PaletteContrast.Ratio(a,b);}
        static void Gradient(LinearGradientBrush brush,double x,double y,params Color[] stops){
            brush.StartPoint=new Point(0,0);brush.EndPoint=new Point(x,y);
            var list=new GradientStopCollection();
            for(int i=0;i<stops.Length;i++)list.Add(new GradientStop(stops[i],i/(stops.Length-1d)));
            brush.GradientStops=list;
        }
        static void Pattern(DrawingBrush brush,int theme,bool small,double haze,Color accent){
            var size=new Rect(0,0,small?258:358,small?36:170);
            var group=new DrawingGroup();
            using(var dc=group.Open()){
                dc.PushClip(new RectangleGeometry(size));
                if(haze>0){
                    var wash=new RadialGradientBrush(UI.Alpha(accent,(int)(haze*42)),UI.Alpha(accent,0));
                    dc.DrawEllipse(wash,null,new Point(size.Width*.92,0),size.Width*(.22+.32*haze),size.Height*(.48+.4*haze));
                }
                ThemeArt.Island(dc,theme,size.Width,size.Height,small);
                dc.Pop();
            }
            group.Freeze();brush.ViewboxUnits=BrushMappingMode.Absolute;brush.Viewbox=size;
            brush.Stretch=Stretch.Fill;brush.Drawing=group;
        }
        internal static void Apply(){
            int theme=UI.Theme;var p=designs[theme];
            int alpha=UI.HasGlass?Math.Min(255,226+(int)Math.Round((UI.OpacitySetting-64)*.8)):255;
            double haze=UI.HasGlass?UI.BlurSetting/48d:0;
            var raw=UI.Parse(UI.AccentHex);
            var main=raw;
            if(theme==0&&UI.AccentHex==UI.ThemeDefaultAccents[0])main=UI.Parse("#FFBBC3");
            Color worst=p.Left;
            foreach(var c in new[]{p.Mid,p.Right})if(Contrast(c,p.Ink)<Contrast(worst,p.Ink))worst=c;
            worst=UI.Mix(p.Dark?Colors.White:Colors.Black,worst,alpha/255d);
            // Dark tiles lighten their background. Keep metrics readable on top of
            // the tile, even with a white wallpaper and a near-black custom accent.
            if(p.Dark)worst=UI.Mix(worst,Colors.White,22/255d);
            Text.Color=p.Ink;Muted.Color=PaletteContrast.Legible(p.Sub,p.Ink,worst,4.65);
            Accent.Color=PaletteContrast.Legible(main,p.Ink,worst,4.65);
            Secondary.Color=PaletteContrast.Legible(p.Second,p.Ink,worst,4.65);
            if(UI.AccentHex!=UI.ThemeDefaultAccents[theme]&&Math.Abs(Secondary.Color.R-Accent.Color.R)+Math.Abs(Secondary.Color.G-Accent.Color.G)+
                Math.Abs(Secondary.Color.B-Accent.Color.B)<68){
                var alternative=UI.Parse(p.Dark?"#8BFFE1":"#006955");
                if(!p.Dark&&p.Second.G>p.Second.R)alternative=UI.Parse("#78408F");
                Secondary.Color=PaletteContrast.Legible(alternative,p.Ink,worst,4.65);
            }
            OnAccent.Color=p.Dark?UI.Parse("#17141A"):Colors.White;
            OnCover.Color=OnAccent.Color;
            Rail.Color=UI.Alpha(p.Ink,p.Dark?49:38);
            Tile.Color=p.Dark?UI.Alpha(Colors.White,21):UI.Alpha(Colors.White,155);
            TileEdge.Color=UI.Alpha(p.Ink,p.Dark?22:19);
            CpuTile.Color=p.Dark?UI.Alpha(Accent.Color,21):UI.Alpha(UI.Mix(Colors.White,raw,.10),208);
            RamTile.Color=p.Dark?UI.Alpha(Secondary.Color,22):UI.Alpha(UI.Mix(Colors.White,p.Second,.10),208);
            if(theme==5){
                CpuTile.Color=UI.Parse("#DCF0FFFA");RamTile.Color=UI.Parse("#E6FFF3D4");
            }
            var edge=UI.Mix(raw,p.Ink,.15);
            Color glint=theme==2?UI.Parse("#F4FFE7AE"):p.Dark?UI.Alpha(p.Second,212):UI.Alpha(Colors.White,250);
            Gradient(Plate,1,.26,UI.Alpha(p.Left,alpha),UI.Alpha(p.Mid,alpha+6),UI.Alpha(p.Right,alpha));
            Gradient(Rim,.83,.52,glint,UI.Alpha(edge,122),UI.Alpha(edge,70),glint,UI.Alpha(edge,146));
            Gradient(Cover,.85,1,Accent.Color,Secondary.Color);
            Gradient(Button,.97,.3,Accent.Color,UI.Mix(Accent.Color,p.Ink,.09));
            Pattern(ExpandedArt,theme,false,haze,raw);Pattern(CompactArt,theme,true,haze,raw);
        }
    }

    static partial class ThemeArt {
        static void Glint(DrawingContext d,double x,double y,double radius,string colour){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(radius,radius));
            Path(d,"M 0,-1 Q .07,-.09 .8,0 Q .07,.09 0,1 Q -.07,.09 -.8,0 Q -.07,-.09 0,-1 Z",B(colour));
            d.Pop();d.Pop();
        }
        internal static void Island(DrawingContext d,int theme,double w,double h,bool small){
            // Motifs live along the trim. Leave the centre clear for titles and metrics.
            d.PushOpacity(small?.72:.85);
            if(small){
                var fade=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Colors.White,0),new GradientStop(Colors.Transparent,.27),
                    new GradientStop(Colors.Transparent,.73),new GradientStop(Colors.White,1)},new Point(0,0),new Point(0,h)){
                    MappingMode=BrushMappingMode.Absolute};
                d.PushOpacityMask(fade);
            }
            switch(theme){
                case 0:
                    d.PushTransform(new TranslateTransform(w,h));
                    Path(d,"M -147,0 C -58,-1 -48,-28 0,-20 V 0 Z",G("#22DB5B60","#BADB6472",0));
                    Path(d,"M -118,0 C -66,-2 -49,-21 0,-16",null,P("#BDFFD2A0",.9));
                    d.Pop();
                    d.DrawEllipse(B("#BAFFF1BC"),null,new Point(w*.73,small?0:3),small?4:7,small?4:7);
                    d.DrawEllipse(B("#BA952C40"),null,new Point(w*.73-2,0),small?3:6,small?3:6);
                    Glint(d,w*.73+13,5,3,"#FAFFE9BF");
                    break;
                case 1:
                    d.PushOpacity(.66);
                    Path(d,"M 0,3 Q 28,13 78,-5",null,P("#AA9B5469",.85));
                    Flower(d,12,8,small?5:9,28,true);Flower(d,28,4,small?4:6,-12,true);
                    Flower(d,w-8,h-11,small?7:14,15,true);Flower(d,w-25,h-4,7,44,true);
                    for(int i=0;i<4;i++)Leaf(d,w-44-i*23,h-4-i%2*3,i%2==0?-30:12,"#AFE998B3",8,2);
                    d.Pop();break;
                case 2:
                    var moon=new Point(w*.79,small?4:8);
                    double radius=small?2.3:4.8;
                    d.DrawEllipse(Glow("#83F4BC61"),null,moon,22,13);
                    d.DrawEllipse(G("#FFF5CA","#E3A651",55),null,moon,radius,radius);
                    d.DrawEllipse(null,P("#B1F5D490",.7),moon,radius+2,radius+2);
                    Glint(d,moon.X-13,5,small?2:3,"#FFFDEBC0");
                    d.PushTransform(new TranslateTransform(w,h));
                    Path(d,"M -160,1 C -97,-10 -58,6 -1,-15 M -114,1 C -80,-3 -45,4 0,-11",null,P("#A1E4B366",.8));
                    Path(d,"M -97,1 Q -35,0 0,-7",null,P("#68E8C078",.6));
                    d.Pop();break;
                case 3:
                    Path(d,"M 0,0 H 117 L 15,16 Z M 0,0 H 49 L 0,32 Z",G("#DBFFFFFF","#2A95CFFF",40));
                    d.PushTransform(new TranslateTransform(w,h));
                    Path(d,"M -116,0 L 0,-34 V 0 Z M -55,0 L 0,-15 V 0 Z",G("#809997FF","#92FFFFFF",25));
                    Path(d,"M -90,0 L 0,-30 M -33,0 L 0,-12",null,P("#CEFFFFFF",1.25));
                    d.Pop();Glint(d,w-15,9,5,"#FFFFFF");Glint(d,w-23,5,2,"#FFFFFF");break;
                case 4:
                    d.PushTransform(new TranslateTransform(0,h));
                    Path(d,"M 0,-18 Q 41,2 87,-4 T 180,1 H 0 Z",G("#AA4DBBBC","#1250B8DC",0));
                    Path(d,"M 0,-14 Q 50,8 119,-3",null,P("#FAFFFFFF",1.4));
                    d.Pop();
                    d.PushTransform(new TranslateTransform(w,h));
                    Path(d,"M -160,0 Q -106,-14 -70,-8 T 0,-21 V 0 Z",G("#225AC5CE","#A72BA8C8",0));
                    Path(d,"M -110,0 Q -86,-10 -55,-6 T 0,-15",null,P("#E6FFFFFF",1.4));
                    d.Pop();
                    d.DrawEllipse(B("#BAFFAD7B"),null,new Point(w*.75,-2),small?6:10,small?6:10);break;
                case 5:
                    foreach(var v in new[]{new[]{12d,2d,13d},new[]{33d,-4d,10d},new[]{w-11,h-4,14d},new[]{w-36,h+1,10d}}){
                        var center=new Point(v[0],v[1]);double r=v[2]*(small?.67:1);
                        d.DrawEllipse(B(v[2]>11?"#AAFFC7D6":"#BBFFEB98"),P("#F7FFFFFF",1.6),center,r,r);
                        d.DrawEllipse(B("#AAFFFFFF"),null,new Point(center.X-r*.3,center.Y-r*.21),r*.26,r*.16);
                    }
                    Glint(d,w*.68,6,4,"#FFFFFF");break;
                case 6:
                    var seam=P("#85BA8552",.8).Clone();seam.DashStyle=new DashStyle(new[]{3d,4d},0);
                    d.DrawLine(seam,new Point(10,4),new Point(w-10,4));
                    d.DrawLine(seam,new Point(10,h-4),new Point(w-10,h-4));
                    d.PushTransform(new TranslateTransform(w,h));
                    Path(d,"M -55,0 Q -24,-2 -1,-21",null,P("#B693724C",1));
                    for(int i=0;i<4;i++)Leaf(d,-10-i*10,-15+i*4,i%2==0?-54:20,"#B8889866",11,2.8);
                    d.Pop();break;
                case 8:
                case 9:
                    string trim=theme==8?"#AD4788D2":"#ACB06F9D";
                    var filament=P(trim,.8);
                    d.PushTransform(new TranslateTransform(w,0));
                    Path(d,"M -101,0 C -67,13 -25,-1 0,19",null,filament);
                    Glint(d,-76,5,3,trim);
                    IllustratedArt.Emblem(d,theme,-28,7,small?5:8,15);
                    d.Pop();
                    d.PushTransform(new TranslateTransform(0,h));
                    Path(d,"M 0,-19 Q 28,0 93,-4",null,filament);
                    Glint(d,63,-4,3.5,trim);
                    IllustratedArt.Emblem(d,theme,16,-10,small?5:8,-25);
                    d.Pop();break;
                case 7:
                    d.PushOpacity(.75);
                    Citrus(d,5,4,small?8:15);Leaf(d,14,6,-15,"#9C65B480",13,3);
                    d.Pop();
                    for(int i=0;i<8;i++){
                        double r=1.8+(i%3)*1.25;
                        d.DrawEllipse(B("#4FFFFFFF"),P("#D8FFFFFF",1),new Point(w-7-i*10,h-4-(i*11)%9),r,r);
                    }
                    break;
            }
            if(small)d.Pop();
            d.Pop();
        }
    }
}
