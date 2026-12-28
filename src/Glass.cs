using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace Xingyu {
    [Flags] public enum Fx { Snow=1,Stars=2,Petals=4,Fireflies=8,Aurora=16,Trail=32,Ripple=64,Burst=128,Dock=256,Shine=512,Sky=1024,Particles=2048,Silk=4096 }
    static partial class UI {
        public static Prefs Look=new Prefs();
        public static bool IsGlass {get{return Theme==3;}}
        public static int OpacitySetting=82,BlurSetting=24;
        public static string AccentHex="#2562D6";
        public static readonly string[] Accents={"#2562D6","#6546D5","#972AB1","#B72F65","#BB4F19","#007A73"};
        public static string Hex(string s,string fallback){
            return Regex.IsMatch(s??"",@"^#[a-fA-F0-9]{6}$")?s.ToUpperInvariant():fallback;
        }
        public static Color Parse(string s){return (Color)ColorConverter.ConvertFromString(s);}
        public static Color Alpha(Color c,int a){return Color.FromArgb((byte)Math.Max(0,Math.Min(a,255)),c.R,c.G,c.B);}
        public static Color Mix(Color a,Color b,double s){
            s=Math.Max(0,Math.Min(1,s));double t=1-s;
            return Color.FromArgb((byte)(a.A*t+b.A*s),(byte)(a.R*t+b.R*s),(byte)(a.G*t+b.G*s),(byte)(a.B*t+b.B*s));
        }
        public static Color Accent {get{
            Color c=Parse(AccentHex);
            double l=.2126*c.R+.7152*c.G+.0722*c.B;
            if(l>102)c=Mix(c,Parse("#183359"),Math.Min(.88,(l-102)/(l-46)));
            return c;
        }}
        public static SolidColorBrush Paint(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
        public static SolidColorBrush Art(string value){
            if(!IsGlass)return B(value);
            return Paint(Daylight(value));
        }
        public static LinearGradientBrush ArtGradient(string a,string b,double angle=0){
            if(!IsGlass)return Gradient(a,b,angle);
            return new LinearGradientBrush(Daylight(a),Daylight(b),angle);
        }
        static Color Daylight(string key){
            switch(key){
                case "#142453":return Parse("#4385E1");case "#4C74C0":return Parse("#7DC1FA");case "#9BD6FF":return Parse("#CCFBFF");
                case "#302056":return Parse("#6652B6");case "#725DCD":return Parse("#E48BD5");case "#FFB5D7":return Parse("#FFD5B8");
                case "#4C6EB5":return Parse("#93B7EB");case "#92B9F0":return Parse("#CBEBFF");
                case "#587DBC":return Parse("#76ABE2");case "#425F9F":return Parse("#6091CC");
                case "#9AC5F3":return Parse("#B8F6FF");case "#263F79":return Parse("#3A8CCD");
                case "#1C3165":return Parse("#5281BE");case "#374D86":return Parse("#446EB7");
                case "#294377":return Parse("#316BB2");case "#3E5590":return Parse("#488CBF");
                case "#203767":return Parse("#235693");case "#172E58":return Parse("#21578D");case "#1E305C":return Parse("#3167AE");
                case "#152949":case "#1B2E54":return Parse("#183F77");case "#132341":return Parse("#14355F");
                case "#F719315B":return Parse("#F7EDF9FF");case "#D420396C":return Parse("#E2D5EBFF");
                case "#FB2E275A":return Parse("#F7FAF1FF");case "#DF322B60":return Parse("#E7E5DBFF");
                case "#1B263A72":return Parse("#16D6EEFF");case "#00263B7A":return Parse("#00D6EEFF");
                case "#A8DCFBFF":return Parse("#DAFFFCDF");case "#C5E2FC":return Parse("#FFF4D4");
                case "#B48189FF":return Parse("#80FFF9EF");
                default:return Parse(key);
            }
        }
        // Existing color tokens remain the source of truth for the original three night themes.
        static Color Crystal(string key,Color c){
            switch(key){
                case "#FAFCFF":case "#F1F8FF":return Parse("#123265");
                case "#E0EDFF":case "#DBE9FF":case "#DFE6FF":return Parse("#2F4E76");
                case "#4CAEC9FF":return Parse("#3444649E");
                case White:return Parse("#112644");
                case Ink:case "#DCEDFF":case "#C3DFFF":case "#F0EBFF":return Parse("#193354");
                case Soft:return Parse("#415672");
                case Pale:return Parse("#293F61");
                case Mute:case "#A6BADA":case "#99B1D7":case "#829BD1":return Parse("#4A6180");
                case Blue:case "#6288FF":case "#759BE6":case "#779DF7":case "#7091CE":case "#446A9B":
                case "#99CAFF":case "#A5EAFF":case "#536FEA":case "#ACF1FF":return Accent;
                case Purple:case "#CCC0FF":return Parse("#6842BC");
                case Mint:return Parse("#008668");
                case Yellow:return Parse("#A05F00");
                case "#0D152A":case "#131F39":return Alpha(Mix(Parse("#E1EFFF"),Accent,.045),130);
                case "#101B30":case "#162642":case "#0C1428":return Colors.Transparent;
                case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":return Alpha(Colors.White,158);
                case "#111F37":case "#0C1A32":return Parse("#BBFFFFFF");
                case "#132645":return Parse("#EDFFFFFF");
                case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Alpha(Mix(Colors.White,Accent,.10),201);
                case "#1A2943":case "#F12A4369":return Parse("#F8F6FAFF");
                case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Parse("#E6FFFFFF");
                case "#15233D":case "#16243D":return Parse("#89F9FCFF");
                case "#162441":return Parse("#BDFFFFFF");
                case "#234165":return Parse("#C3C2E4FF");
                case "#403451":return Parse("#C6FFE2D5");
                case "#392C60":case "#2B3260":return Parse("#CFDFD9FF");
                case "#303854":return Parse("#C5D5DFF4");
                case "#16464B":return Parse("#BAAFF1DE");
                case "#416FD9":case "#6850D5":case "#35548E":return Accent;
                case "#D82C3362":return Parse("#D9FFFFFF");
                case "#374E89":case "#253460":return Alpha(Mix(Colors.White,Accent,.095),198);
                case "#3862A3":case "#365B9B":case "#34548C":return Alpha(Mix(Colors.White,Accent,.25),227);
                case "#4A679F":case "#374B6A":case "#587ABA":case "#344565":case "#516588":case "#7094CC":return Alpha(Accent,85);
                case "#536986":case "#648AB0E2":case "#453C517B":case "#304260":case "#2A3B57":case "#2B3E5E":
                case "#2E405E":case "#394F78":case "#354C75":case "#31415F":return Parse("#E5FFFFFF");
                case "#3C4C69":return Parse("#91A4BE");
                case "#D1DEF4":return Colors.White;
                case "#283652":case "#253653":case "#253752":case "#263550":case "#273750":case "#293957":case "#293C59":
                case "#2A3A54":case "#3B4B68":case "#3B4D69":case "#509EB9EE":case "#1A99CFFF":case "#8A99CFFF":
                    return Parse("#30607DAC");
                case "#B6050C1D":return Parse("#78243656");
                case "#F2355189":case "#F121345B":case "#F016223E":case "#EE272850":return Colors.Transparent;
                case "#C2C0EDFF":case "#657597D4":case "#365779BD":case "#9D9B93EF":return Parse("#DAFFFFFF");
                case "#454EA9FF":case "#83498BFF":return Alpha(Accent,58);
                case "#12CBFAFF":case "#01284870":return Alpha(Colors.White,8);
                case "#00081F":return Parse("#243C65");
                case "#60DCC2":case "#FF9FBE":case "#75C9FF":case "#93ACFF":case "#75DBF9":case "#D5A4FF":case "#A7A3FF":
                case "#F6C38D":case "#69DCC9":case "#AFC5E7":case "#B6B6EE":case "#83C6FF":case "#6FDCCC":case "#B8ABFF":case "#FFA6B8":
                    return Mix(c,Parse("#0B214A"),.48);
                default:return c;
            }
        }
        static void SyncResources(){
            if(Application.Current==null)return;
            var r=Application.Current.Resources;
            string[] keys={"Pop","PopLine","PopText","Hot","Over","Edge","Thumb","Hover","Track","Focus","Knob"};
            string[] light={"#F2F5FAFF","#DBFFFFFF","#1A3154","#2D6184DF","#176B9FF5","#5C659FEE","#7292ADCF","#97AFCA","#306680A5",AccentHex,"#FFFFFF"};
            string[] dark={"#FA192641","#485D81","#EFF5FF","#344C70","#146FAAFF","#494F98FF","#405674","#829EC3","#586D88","#91C6FF","#EFF6FF"};
            for(int i=0;i<keys.Length;i++){
                var value=IsGlass?Parse(light[i]):Tint(dark[i],Theme);
                if(IsGlass&&i==9)value=Accent;
                if(IsGlass&&(i==3||i==4||i==5))value=Alpha(Accent,i==3?34:i==4?20:73);
                r["XY"+keys[i]]=Paint(value);
            }
        }
    }
    // Blur just the light field. Wallpaper stays behind a per-pixel alpha window and is never captured.
    sealed class Frost:Grid {
        static readonly List<WeakReference> layers=new List<WeakReference>();
        readonly bool dock;
        double radius;
        public Frost(bool bar,double corner) {
            dock=bar;radius=corner;IsHitTestVisible=false;
            SizeChanged+=delegate{Cut();};
            layers.RemoveAll(w=>!w.IsAlive);layers.Add(new WeakReference(this));Repaint();
        }
        void Cut(){if(ActualWidth>0&&ActualHeight>0)Clip=new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),radius,radius);}
        internal static void UpdateLayers(){
            foreach(var w in layers.ToArray()){
                var f=w.Target as Frost;if(f!=null)f.Repaint();else layers.Remove(w);
            }
        }
        void Repaint(){
            Children.Clear();Visibility=UI.IsGlass?Visibility.Visible:Visibility.Collapsed;
            if(!UI.IsGlass)return;
            int a=(int)Math.Round(2.55*UI.OpacitySetting);
            var tint=UI.Mix(UI.Parse("#EEFAFF"),UI.Accent,.037);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(Colors.White,a+14),0),
                new GradientStop(UI.Alpha(tint,a+4),.54),
                new GradientStop(UI.Alpha(UI.Parse("#EBECFF"),a),1)},53);
            Children.Add(plate);
            // The slider controls the intensity and spread of the internal light, not the wallpaper.
            double diffusion=UI.BlurSetting/48d;
            var haze=new Grid{IsHitTestVisible=false,Opacity=diffusion};
            Color[] shades={UI.Parse("#53C1FE"),UI.Parse("#957AFE"),UI.Accent};
            for(int i=0;i<3;i++){
                var bloom=new Ellipse{Height=(dock?72:275)*(1+diffusion*.22),Width=(dock?220:432)*(1+diffusion*.45)};
                bloom.Fill=new RadialGradientBrush(new GradientStopCollection{new GradientStop(UI.Alpha(shades[i],i==2?105:145),0),new GradientStop(UI.Alpha(shades[i],i==2?75:110),.42),new GradientStop(UI.Alpha(shades[i],0),1)});
                bloom.HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Right:HorizontalAlignment.Center;
                bloom.VerticalAlignment=i==1?VerticalAlignment.Top:VerticalAlignment.Bottom;
                bloom.Margin=dock?new Thickness(0,-23,0,-21):new Thickness(-50,-80,-63,-96);
                haze.Children.Add(bloom);
            }
            if(UI.BlurSetting>0)haze.Effect=new BlurEffect{Radius=UI.BlurSetting,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
            haze.CacheMode=new BitmapCache(1);
            Children.Add(haze);
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1.4),
                BorderBrush=new LinearGradientBrush(UI.Parse("#FEFFFFFF"),UI.Parse("#83FFFFFF"),68),
                Background=new LinearGradientBrush(UI.Parse("#4DFFFFFF"),UI.Parse("#00FFFFFF"),81)});
            Cut();
        }
    }
    sealed partial class Library {
        readonly DispatcherTimer appearanceTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};
        bool lookDirty;
        void QueueLook(){
            if(!lookDirty){appearanceTimer.Tick+=CommitLook;lookDirty=true;}
            appearanceTimer.Stop();appearanceTimer.Start();
        }
        void CommitLook(object sender,EventArgs e){
            appearanceTimer.Stop();appearanceTimer.Tick-=CommitLook;lookDirty=false;
            UI.ApplyLook(P);hub.Save();
            if(hub.Dock!=null&&hub.Dock.IsVisible)hub.Dock.RefreshShelf();
        }
        internal static FrameworkElement RangeControl(string name,int initial,int lo,int hi,Action<int> update,string unit="%"){
            var slider=new Slider{Minimum=lo,Maximum=hi,TickFrequency=1,IsSnapToTickEnabled=true,
                Value=Math.Max(lo,Math.Min(hi,initial)),Width=169,Height=26,SmallChange=1,LargeChange=5,Cursor=Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(slider,name);
            var value=UI.Num(((int)slider.Value)+unit,12.5,UI.Blue,true);value.Width=52;value.TextAlignment=TextAlignment.Right;
            slider.ValueChanged+=delegate{int n=(int)Math.Round(slider.Value);value.Text=n+unit;update(n);};
            return UI.Row(slider,value);
        }
        FrameworkElement ColorOptions(string current,string[] values,Action<string> choose){
            var row=UI.Row();
            foreach(string option in values){
                string c=option;
                bool chosen=current==c;
                var dot=UI.Size(UI.Box(chosen?UI.G(UI.Check,12,"#FFFFFF"):null,null,12),23,23);
                dot.Background=UI.Paint(UI.Parse(c));
                var rim=UI.Size(UI.Box(UI.Center(dot),null,16,0,chosen?UI.Blue:null),31,31);
                var btn=UI.Btn(rim,()=>choose(c),c);
                UI.Animate(btn,dot,1.1);row.Children.Add(UI.Margin(btn,4));
            }
            row.Children.Add(UI.Margin(SmallLink("自定",delegate{
                Ask("自定义色彩","输入六位十六进制颜色，例如 #3478F6。",current,delegate(string value){
                    string code=UI.Hex(value.StartsWith("#")?value:"#"+value,"");
                    if(code==""){Toast("颜色格式不正确");return;}choose(code);
                });
            },UI.Edit),8));
            return row;
        }
        FrameworkElement GlassControls(){
            return GroupPanel(SettingRow("\uE790","强调色","用于选中项、按钮、焦点与滑块",ColorOptions(P.Accent,UI.Accents,delegate(string c){
                    P.Accent=c;UI.ApplyLook(P);hub.Changed(null);
                })),
                SettingRow("\uE7B3","玻璃透明度","数值越高，背景越通透",RangeControl("玻璃透明度",100-P.GlassOpacity,2,36,v=>{P.GlassOpacity=100-v;QueueLook();})),
                SettingRow("\uE91B","柔光模糊","0 关闭柔光，数值越大光晕越柔和明亮；不模糊桌面壁纸",RangeControl("柔光模糊",P.Blur,0,48,v=>{P.Blur=v;UI.ApplyLook(P);QueueLook();}," px")));
        }
    }
}
