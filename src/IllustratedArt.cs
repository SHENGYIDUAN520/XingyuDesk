using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xingyu {
    // The two pictures are wide header crops embedded in both executables.
    // Decode on demand, once per size class. Never open a file on the user's desktop.
    static class IllustratedArt {
        static readonly int[] widths={384,896,1920,3072};
        static readonly BitmapSource[,] images=new BitmapSource[2,widths.Length];
        internal static BitmapSource Image(int theme,double pixels){
            if(!UI.Illustrated(theme))throw new ArgumentOutOfRangeException("theme");
            int i=0;
            while(i<widths.Length-1&&pixels>widths[i])i++;
            lock(images){
                var cached=images[theme-8,i];
                if(cached!=null)return cached;
                string file=theme==8?"Xingyu.MoonGarden.jpg":"Xingyu.VioletWings.jpg";
                using(var input=typeof(IllustratedArt).Assembly.GetManifestResourceStream(file)){
                    var bitmap=new BitmapImage();
                    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth=widths[i];bitmap.StreamSource=input;
                    bitmap.EndInit();bitmap.Freeze();
                    return images[theme-8,i]=bitmap;
                }
            }
        }
        // A tile crops both edges around the face. In a banner, leave the moon and
        // the wing tips visible on the right and the counters on a solid left field.
        internal static Rect Placement(int theme,double w,double h,bool tile){
            double aspect=3072d/(theme==8?792:832);
            double width=Math.Max(h*aspect,Math.Min(w*.69,h*aspect*1.03)),height=width/aspect;
            double x=tile?Math.Max(w-width,w*.805-width*(theme==8?.744:.758)):w-width;
            return new Rect(x,(h-height)*.43,width,height);
        }
        static LinearGradientBrush Fade(Color left,Color right,double start,double end){
            return new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(left,start),new GradientStop(right,end)},0);
        }
        static ImageBrush Foliage(int theme,double width,double opacity){
            // Only the garden / cherry branches on the left. The island's track
            // artwork and the content on the glass should never cover a second face.
            return new ImageBrush(Image(theme,width)){
                ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Viewbox=new Rect(0,0,.48,1),
                Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Left,Opacity=opacity};
        }
        internal static void Hero(DrawingContext d,int theme,double w,double h,double dpi,bool tile,bool stage){
            Rect bounds=new Rect(0,0,w,h);
            var baseColor=UI.NightBase(theme,0);var mid=UI.NightBase(theme,1);
            var glow=UI.NightBase(theme,3);
            d.DrawRectangle(new LinearGradientBrush(UI.Mix(mid,glow,.12),baseColor,36),null,bounds);
            if(stage){
                d.DrawRectangle(Foliage(theme,w*dpi/.48,.43),null,bounds);
                d.DrawRectangle(new LinearGradientBrush(UI.Alpha(baseColor,65),UI.Alpha(baseColor,140),90),null,bounds);
                Emblem(d,theme,w*.5,h*.50,14,0);
                return;
            }
            Rect target=Placement(theme,w,h,tile);
            var bitmap=Image(theme,target.Width*dpi);
            // Use an absolute mask so the fade stays attached to the image edge
            // when a narrow viewport clips it. Only static layers draw the bitmap.
            if(!tile){
                var ramp=new LinearGradientBrush(Colors.Transparent,Colors.White,
                    new Point(target.Left,0),new Point(target.Left+target.Width*.35,0)){
                    MappingMode=BrushMappingMode.Absolute};
                d.PushOpacityMask(ramp);
            }
            d.DrawImage(bitmap,target);
            if(!tile)d.Pop();
            if(tile){
                d.DrawRectangle(Fade(UI.Alpha(baseColor,246),UI.Alpha(baseColor,0),.54,.74),null,bounds);
            }else{
                d.DrawRectangle(Fade(UI.Alpha(baseColor,223),UI.Alpha(baseColor,0),.39,.64),null,bounds);
                var sheen=new LinearGradientBrush(UI.Alpha(glow,46),UI.Alpha(glow,0),75);
                d.DrawRectangle(sheen,null,bounds);
                Emblem(d,theme,w*.51,h*.28,10,-18);
                Emblem(d,theme,w*.465,h*.76,6,19);
                var stroke=new Pen(Fade(UI.Alpha(glow,115),UI.Alpha(glow,0),.20,.65),1);
                d.DrawRoundedRectangle(null,stroke,new Rect(.5,.5,w-1,h-1),16,16);
            }
        }
        static readonly Geometry butterfly=Shape("M0,0 C-2,-6 -12,-9 -9,-3 Q-8,1 -3,1 C-11,6 -3,11 0,2 C3,11 11,6 3,1 Q8,1 9,-3 C12,-9 2,-6 0,0 Z");
        static readonly Geometry petal=Shape("M0,1 C-6,-4 -4,-10 -1,-10 L0,-8.7 L1,-10 C4,-10 6,-4 0,1Z");
        static Geometry Shape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        internal static void Emblem(DrawingContext d,int theme,double x,double y,double radius,double tilt){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(tilt));
            d.PushTransform(new ScaleTransform(radius/10,radius/10));
            var light=UI.Parse(theme==8?"#267BCD":"#B44FAD");
            d.DrawEllipse(new RadialGradientBrush(UI.Alpha(light,116),UI.Alpha(light,0)),null,new Point(),19,19);
            var edge=new Pen(UI.Paint(UI.Alpha(Colors.White,192)),.53);
            var brush=new LinearGradientBrush(Colors.White,UI.Alpha(light,213),90);
            if(theme==8){
                d.DrawGeometry(brush,edge,butterfly);
                d.DrawLine(new Pen(Brushes.White,1),new Point(0,-1),new Point(0,4));
            }else{
                for(int i=0;i<5;i++){
                    d.PushTransform(new RotateTransform(72*i));d.DrawGeometry(brush,edge,petal);d.Pop();
                }
                d.DrawEllipse(UI.Paint(UI.Parse("#FFE1A1")),null,new Point(),2.1,2.1);
            }
            d.Pop();d.Pop();d.Pop();
        }
        internal static void Plate(DrawingContext d,int theme,Rect bounds,bool dock,double radius){
            int alpha=(int)Math.Round(UI.OpacitySetting*2.55);
            var baseColor=UI.NightBase(theme,0);var mid=UI.NightBase(theme,1);
            var accent=UI.Accent;var second=UI.NightBase(theme,4);
            var gradient=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Mix(mid,accent,.07),alpha),0),
                new GradientStop(UI.Alpha(baseColor,alpha+6),.53),
                new GradientStop(UI.Alpha(UI.Mix(mid,second,.1),alpha),1)},dock?8:55);
            d.DrawRectangle(gradient,null,bounds);
            double w=bounds.Width,h=bounds.Height,haze=UI.BlurSetting/48d;
            if(!dock){
                d.DrawRectangle(Foliage(theme,896,.04+.065*haze),null,bounds);
            }
            var aura=new RadialGradientBrush(UI.Alpha(second,(int)(58*haze)),UI.Alpha(second,0));
            d.DrawEllipse(aura,null,new Point(w*.9,h*.06),w*.4,h*.66);
            var rim=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(accent,176),0),new GradientStop(UI.Alpha(second,59),.4),
                new GradientStop(UI.Alpha(Colors.White,98),.8),new GradientStop(UI.Alpha(accent,134),1)},18);
            d.DrawRoundedRectangle(null,new Pen(rim,1),new Rect(.5,.5,w-1,h-1),radius,radius);
            if(dock&&w>70){
                d.PushOpacity(.75);
                Emblem(d,theme,w-13,11,6,20);Emblem(d,theme,12,h-11,5,-25);
                d.Pop();
            }
        }
    }
    sealed class IllustratedPlate:FrameworkElement {
        readonly int theme;
        readonly bool dock;
        readonly double radius;
        public IllustratedPlate(int theme,bool dock,double radius){
            this.theme=theme;this.dock=dock;this.radius=radius;IsHitTestVisible=false;
        }
        protected override void OnRender(DrawingContext d){
            if(ActualWidth>=2&&ActualHeight>=2)
                IllustratedArt.Plate(d,theme,new Rect(RenderSize),dock,radius);
        }
    }
}
