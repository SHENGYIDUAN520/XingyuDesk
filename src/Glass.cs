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
    [Flags] public enum Fx { Snow=1,Stars=2,Petals=4,Fireflies=8,Aurora=16,Trail=32,Ripple=64,Burst=128,Dock=256,Shine=512,Sky=1024,Particles=2048,Silk=4096,Rain=8192,Bubbles=16384 }
    static partial class UI {
        public static Prefs Look=new Prefs();
        public static bool IsGlass {get{return Theme==3;}} // original bright crystal palette
        public static bool HasGlass {get{return Theme==3||DarkGlassEnabled;}}
        public static bool IsLightPalette {get{return ThemeIsLight(Theme);}}
        internal static bool ThemeIsLight(int theme){return theme==0||theme==1||theme==3||theme>=4;}
        internal static Color ThemeTitle(int theme){return Parse(theme==0?"#572B35":theme==1?"#633B48":theme==4?"#234C5E":theme==5?"#274D65":theme==6?"#5A3728":theme==7?"#345346":theme==8?"#16345B":theme==9?"#442857":"#FFFFFF");}
        public static bool DarkGlassEnabled;
        public static readonly string[] ThemeDefaultAccents={"#A72D43","#D05B7C","#E5BD61","#2562D6","#E07553","#2879A4","#B17745","#378D70","#215EAB","#78439F"};
        internal static readonly int[] DefaultOpacity={88,87,94,82,88,84,86,80,92,93};
        internal static readonly int[] DefaultBlur={24,28,18,24,30,38,22,36,30,32};
        internal static readonly int[] MaterialThemes={0,1,2,4,5,6,7,8,9};
        static int MaterialIndex(int theme){return theme>=0&&theme<Themes.Length&&theme!=3?theme:0;}
        static ThemeMaterial DefaultMaterial(int theme){
            return new ThemeMaterial{Glass=true,Accent=ThemeDefaultAccents[theme],Opacity=DefaultOpacity[theme],Blur=DefaultBlur[theme]};
        }
        internal static void ResetThemeMaterial(Prefs p){
            ValidateMaterials(p);
            if(p.Theme==3){
                var defaults=new Prefs();
                p.Accent=defaults.Accent;p.GlassOpacity=defaults.GlassOpacity;p.Blur=defaults.Blur;
            }else{
                int t=MaterialIndex(p.Theme);
                var material=Material(p,t);var defaults=DefaultMaterial(t);
                material.Glass=defaults.Glass;material.Accent=defaults.Accent;
                material.Opacity=defaults.Opacity;material.Blur=defaults.Blur;
            }
        }
        internal static ThemeMaterial Material(Prefs p,int theme){
            int t=MaterialIndex(theme);string key=t.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(p.ThemeMaterials==null)p.ThemeMaterials=new Dictionary<string,ThemeMaterial>();
            ThemeMaterial value;
            if(!p.ThemeMaterials.TryGetValue(key,out value)||value==null){value=DefaultMaterial(t);p.ThemeMaterials[key]=value;}
            value.Accent=Hex(value.Accent,ThemeDefaultAccents[t]);
            value.Opacity=Math.Max(64,Math.Min(98,value.Opacity));value.Blur=Math.Max(0,Math.Min(48,value.Blur));
            return value;
        }
        internal static void ValidateMaterials(Prefs p){
            if(p.ThemeMaterials==null||p.ThemeDesignRevision<2){
                p.ThemeMaterials=new Dictionary<string,ThemeMaterial>();p.ThemeDesignRevision=2;
            }
            if(p.ThemeDesignRevision<4){
                // These slots were retired. Preserve the other four themes and all user preferences.
                foreach(string retired in new[]{"0","4","5","7"})p.ThemeMaterials.Remove(retired);
                p.ThemeDesignRevision=4;
            }
            if(p.ThemeDesignRevision<5){
                // Update old recommended defaults to the reference colors; keep true custom choices.
                ThemeMaterial tc,bl;
                if(p.ThemeMaterials.TryGetValue("0",out tc)&&tc!=null&&Hex(tc.Accent,"")=="#57F4E0")tc.Accent=ThemeDefaultAccents[0];
                if(p.ThemeMaterials.TryGetValue("4",out bl)&&bl!=null){
                    if(Hex(bl.Accent,"")=="#1264DC")bl.Accent=ThemeDefaultAccents[4];
                    if(bl.Opacity==96)bl.Opacity=DefaultOpacity[4];
                    if(bl.Blur==10)bl.Blur=DefaultBlur[4];
                }
                p.ThemeDesignRevision=5;
            }
            if(p.ThemeDesignRevision<6){
                // Replace the two retired dark themes with fresh pastel designs.
                p.ThemeMaterials.Remove("5");p.ThemeMaterials.Remove("7");p.ThemeDesignRevision=6;
            }
            if(p.ThemeDesignRevision<7){
                ThemeMaterial candy;
                if(p.ThemeMaterials.TryGetValue("5",out candy)&&candy!=null){
                    if(Hex(candy.Accent,"")=="#9165C8")candy.Accent=ThemeDefaultAccents[5];
                    if(candy.Opacity==76)candy.Opacity=DefaultOpacity[5];
                    if(candy.Blur==42)candy.Blur=DefaultBlur[5];
                }
                p.ThemeDesignRevision=7;
            }
            if(p.ThemeDesignRevision<8){
                p.ThemeMaterials.Remove("0");p.ThemeMaterials.Remove("4");p.ThemeDesignRevision=8;
            }
            if(p.ThemeDesignRevision<9){
                string[] oldAccents={"#F4AFC4","#B74478","#D5AB65"};
                int[] oldOpacity={88,78,90},oldBlur={35,34,26};
                for(int n=0;n<3;n++){
                    ThemeMaterial m;
                    if(!p.ThemeMaterials.TryGetValue(n.ToString(System.Globalization.CultureInfo.InvariantCulture),out m)||m==null)continue;
                    if(Hex(m.Accent,"")==oldAccents[n])m.Accent=ThemeDefaultAccents[n];
                    if(m.Opacity==oldOpacity[n])m.Opacity=DefaultOpacity[n];
                    if(m.Blur==oldBlur[n])m.Blur=DefaultBlur[n];
                }
                p.ThemeDesignRevision=9;
            }
            if(p.ThemeDesignRevision<11){
                // Only revision 10 used celadon in slot 2. Older gold profiles may
                // have deliberately selected any of these values. Do not remap them.
                ThemeMaterial previous;
                if(p.ThemeDesignRevision==10&&p.ThemeMaterials.TryGetValue("2",out previous)&&previous!=null){
                    if(Hex(previous.Accent,"")=="#267D71")previous.Accent=ThemeDefaultAccents[2];
                    if(previous.Opacity==86)previous.Opacity=DefaultOpacity[2];
                    if(previous.Blur==30)previous.Blur=DefaultBlur[2];
                }
                p.ThemeDesignRevision=11;
            }
            foreach(string key in p.ThemeMaterials.Keys.Where(k=>!MaterialThemes.Any(n=>n.ToString(System.Globalization.CultureInfo.InvariantCulture)==k)).ToArray())p.ThemeMaterials.Remove(key);
            foreach(int n in MaterialThemes)Material(p,n);
        }
        internal static string MaterialAccent(Prefs p,int theme){return theme==3?Hex(p.Accent,ThemeDefaultAccents[3]):Material(p,theme).Accent;}
        internal static Color NightAccent {
            get {
                var col=Parse(AccentHex);
                if(Theme==2)return PaletteContrast.Legible(col,Colors.White,Parse("#2B2D39"),5);
                double l=.2126*col.R+.7152*col.G+.0722*col.B;
                return l<145?Mix(col,Colors.White,Math.Min(.65,(145-l)/Math.Max(1,255-l))):col;
            }
        }
        static readonly string[][] NightPalettes={
            new[]{"#F7EEE6","#FFF7F0","#C76C77","#E09D9E","#F1D4B9"},
            new[]{"#FFF8FA","#FFFFFF","#F4CFDA","#EAB0C0","#FAEBE7"},
            new[]{"#0B0E17","#1C2130","#27232A","#EFBD6D","#778DBE"},
            new[]{"#EEFAFF","#E1EFFF","#EBECFF","#53C1FE","#957AFE"},
            new[]{"#C4E9EC","#E3F7F5","#80C6D4","#62BED2","#F1BA9A"},
            new[]{"#D7EEFC","#E2F8EB","#FCDFB8","#F9ADAB","#8CD5EA"},
            new[]{"#F6E9D6","#FFF7E7","#E4C4A1","#EEC382","#DFAF9A"},
            new[]{"#F5F8D9","#FFFBE5","#C7EEDC","#F6E59B","#A9E2D1"},
            new[]{"#E5F3FF","#F8FCFF","#A7C7EC","#58AEF4","#9FAFFF"},
            new[]{"#F1E7FF","#FFF9FF","#D6B8E4","#D693DC","#F4A4CB"}
        };
        internal static Color NightBase(int theme,int index){return Parse(NightPalettes[Math.Max(0,Math.Min(Themes.Length-1,theme))][index]);}
        static Color ObsidianTint(string key,Color c){
            var baseColor=NightBase(2,0);var mid=NightBase(2,1);var accent=NightAccent;
            switch(key){
                case White:case "#FAFCFF":case "#EFF5FF":return Parse("#FFF8EA");
                case Pale:case Ink:case "#E0EDFF":return Parse("#EBE9E6");
                case Soft:case "#99B1D7":return Parse("#C3C6D2");
                case Mute:return Parse("#AAAFBE");
                case Mint:return Parse("#8ED9BE");
                case "#131F39":return Parse("#AD101421");
                case "#0D152A":return Parse("#D1090D16");
                case "#111F37":case "#0C1A32":return Parse("#C30B0E19");
                case "#132645":return Parse("#F5161A27");
                case "#344565":case "#4A679F":return Alpha(accent,90);
                case "#304260":case "#31415F":case "#354C75":return Alpha(Mix(accent,Colors.White,.36),53);
                case "#648AB0E2":case "#453C517B":return Alpha(accent,84);
                case "#365B9B":case "#34548C":case "#3862A3":return Alpha(Mix(mid,accent,.23),228);
                case "#253460":case "#374E89":return Alpha(Mix(mid,accent,.085),231);
                case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse("#DA2E3341");
                case "#3C4C69":return Parse("#FF485060");
                case "#D1DEF4":return Parse("#FFD1D7E2");
                case "#35548E":return Mix(mid,accent,.38);
                case "#416FD9":return Mix(accent,Colors.White,.40);
                case "#6850D5":return accent;
                case "#7FA1C4FF":return Alpha(Mix(accent,Colors.White,.65),214);
                case "#192A44":case "#1D304F":case "#192942":case "#16233C":return Parse("#E31C212F");
                case "#17263F":case "#1F3456":case "#1A2944":case "#1A2B47":case "#1B2C4C":return Parse("#E8202533");
                case "#15233D":case "#16243D":case "#162441":return Parse("#EF161B28");
                case "#3B4B68":case "#293C59":case "#273750":case "#253752":return Alpha(Mix(accent,Colors.White,.38),31);
                case "#12CBFAFF":case "#C9D6FCFF":return Alpha(Mix(accent,Colors.White,.56),c.A);
                case "#00081F":return Parse("#040712");
                // Frost draws the primary tinted plate. Avoid an opaque layer above it.
                case "#101B30":case "#162642":case "#0C1428":
                case "#F2355189":case "#F121345B":case "#F016223E":case "#EE272850":return DarkGlassEnabled?Colors.Transparent:baseColor;
                case "#192A45":return Alpha(Mix(mid,baseColor,.35),207);
                case "#1A2943":case "#F12A4369":case "#D82C3362":return Alpha(Mix(baseColor,mid,.52),245);
                case "#283652":case "#253653":case "#263550":case "#293957":
                case "#2A3A54":case "#3B4D69":return Alpha(accent,50);
                case "#536986":return Alpha(Mix(accent,Colors.White,.12),112);
                case Blue:case "#6288FF":case "#759BE6":case "#779DF7":case "#7091CE":case "#446A9B":
                case "#99CAFF":case "#A5EAFF":case "#536FEA":case "#ACF1FF":return accent;
                case "#454EA9FF":case "#83498BFF":return Alpha(accent,90);
                case "#C2C0EDFF":case "#657597D4":case "#365779BD":case "#9D9B93EF":return Alpha(Mix(accent,Colors.White,.32),140);
                default:return c;
            }
        }
        static Color PetalTint(string key,Color c){
            switch(key){
                case "#101B30":case "#162642":case "#0C1428":
                case "#F2355189":case "#F121345B":case "#F016223E":case "#EE272850":
                    return DarkGlassEnabled?Colors.Transparent:Parse("#FFF9FA");
                case White:case "#FAFCFF":case "#F1F8FF":return Parse("#633B48");
                case Ink:case "#DCEDFF":case "#C3DFFF":case "#F0EBFF":case "#E0EDFF":case "#DBE9FF":case "#DFE6FF":return Parse("#68424B");
                case Soft:return Parse("#815563");
                case Pale:return Parse("#68424B");
                case Mute:case "#A6BADA":case "#99B1D7":case "#829BD1":return Parse("#805D68");
                case "#0D152A":case "#131F39":return Parse("#E3F9E6EB");
                case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":
                case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Parse("#E9FFFCFC");
                case "#111F37":case "#0C1A32":return Parse("#F3FFFFFF");
                case "#132645":return Parse("#FFFFFFFE");
                case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse("#E4F8DBE2");
                case "#536986":case "#648AB0E2":case "#453C517B":case "#304260":case "#31415F":return Parse("#A6E5B9C4");
                case "#283652":case "#253653":case "#253752":case "#263550":case "#273750":case "#293957":case "#293C59":
                case "#2A3A54":case "#3B4B68":case "#3B4D69":return Parse("#50CB97A6");
                case "#454EA9FF":case "#83498BFF":return Alpha(Accent,62);
                default:return Crystal(key,c);
            }
        }
        internal static Brush MacaronCard(int index){
            string[][] tones={new[]{"#E6F7FF","#C3E6F9"},new[]{"#E9FFF8","#B9EFDA"},new[]{"#FFF8DB","#FBE4AD"},new[]{"#FFF0EE","#F9CFC3"}};
            var shade=tones[(index%4+4)%4];
            return new LinearGradientBrush(Alpha(Parse(shade[0]),240),Alpha(Parse(shade[1]),219),36);
        }
        static Color LightThemeTint(string key,Color c,int theme){
            if(theme==0){
                // Ivory/red lacquer surfaces have a red accent but remain readable with dark text.
                switch(key){
                    case "#0D152A":return Parse("#F06B1F31");case "#131F39":return Parse("#ED8F2B43");
                    case "#111F37":case "#0C1A32":case "#132645":return Parse("#F3FFF7EE");
                    case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":return Parse("#E9FFF5ED");
                    case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Parse("#F2FBEDE3");
                    case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse("#E6EABDC0");
                }
            }
            if(theme==4){
                // Ocean holiday has teal functional surfaces and a restrained coral accent.
                switch(key){
                    case "#0D152A":case "#131F39":return Parse("#CCA3D9DE");
                    case "#111F37":case "#0C1A32":case "#132645":return Parse("#EBF2FFFF");
                    case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":return Parse("#DDF3FCFB");
                    case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Parse("#DDF1FAF7");
                    case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse("#E0F5D7C4");
                }
            }
            if(theme==5){
                // Separate functional surfaces by hue instead of pink-purple tinting every panel.
                switch(key){
                    case "#0D152A":return Parse("#D8C3EDD8");
                    case "#131F39":return Parse("#E0D7F8E6");
                    case "#111F37":case "#0C1A32":return Parse("#F1F2FCFF");
                    case "#132645":return Parse("#F9E3F4FF");
                    case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":return Parse("#DBFFF5DD");
                    case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Parse("#E8E9F7FC");
                    case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse("#E6CFEFE6");
                    case "#536986":case "#648AB0E2":case "#453C517B":case "#304260":case "#31415F":return Parse("#AC9DCFD9");
                }
            }
            if(Illustrated(theme)){
                bool moon=theme==8;
                switch(key){
                    case "#0D152A":case "#131F39":return Parse(moon?"#DBD2E9FF":"#DCE9D7FD");
                    case "#111F37":case "#0C1A32":case "#132645":return Parse(moon?"#F5FCFEFF":"#F5FFFCFF");
                    case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":return Parse("#DEFFFFFF");
                    case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Parse(moon?"#E1D0E8FF":"#E1EDD7FA");
                    case "#1B2C4C":case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":return Parse(moon?"#E5F5FAFF":"#E5FFF6FF");
                    case Soft:case Mute:case "#A6BADA":case "#99B1D7":case "#829BD1":return Parse(moon?"#405B7A":"#694F78");
                    case Mint:return Parse(moon?"#076F87":"#985574");
                }
            }
            var t=ThemeTitle(theme);var b=NightBase(theme,0);var light=NightBase(theme,1);var mid=NightBase(theme,2);
            switch(key){
                case "#101B30":case "#162642":case "#0C1428":case "#F2355189":case "#F121345B":case "#F016223E":case "#EE272850":return DarkGlassEnabled?Colors.Transparent:b;
                case White:case "#FAFCFF":case "#F1F8FF":return t;
                case Ink:case Pale:case "#DCEDFF":case "#C3DFFF":case "#F0EBFF":case "#E0EDFF":case "#DBE9FF":case "#DFE6FF":return Mix(t,Colors.Black,.05);
                case Soft:case Mute:case "#A6BADA":case "#99B1D7":case "#829BD1":return Mix(t,Colors.White,.25);
                case "#0D152A":case "#131F39":return Alpha(b,165);
                case "#192A44":case "#17263F":case "#1F3456":case "#1A2944":case "#16233C":case "#1A2B47":case "#192942":case "#192A45":case "#1D304F":case "#1B2C4C":return Alpha(light,209);
                case "#111F37":case "#0C1A32":case "#132645":case "#1A2943":case "#F12A4369":return Alpha(light,240);
                case "#243553":case "#263858":case "#263755":case "#273C5E":case "#1B2C47":return Alpha(Mix(light,mid,.4),225);
                case "#536986":case "#648AB0E2":case "#453C517B":case "#304260":case "#31415F":return Alpha(mid,185);
                case "#283652":case "#253653":case "#253752":case "#263550":case "#273750":case "#293957":case "#293C59":case "#2A3A54":case "#3B4B68":case "#3B4D69":return Alpha(t,48);
                default:return Crystal(key,c);
            }
        }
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
            if(!IsLightPalette)return B(value);
            return Paint(Daylight(value));
        }
        public static LinearGradientBrush ArtGradient(string a,string b,double angle=0){
            if(!IsLightPalette)return Gradient(a,b,angle);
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
            Color[] obsidian=null;
            if(Theme==2){
                var gold=NightAccent;
                obsidian=new[]{Parse("#FC151925"),Alpha(gold,83),Parse("#FFF8EA"),Alpha(gold,57),
                    Alpha(gold,27),Alpha(gold,85),Alpha(gold,98),Alpha(gold,190),Alpha(gold,58),gold,Parse("#FFF9EB")};
            }
            for(int i=0;i<keys.Length;i++){
                if(obsidian!=null){r["XY"+keys[i]]=Paint(obsidian[i]);continue;}
                var value=Parse(light[i]);
                if(i==9)value=Accent;
                if(i==3||i==4||i==5)value=Alpha(Accent,i==3?34:i==4?20:73);
                if(Theme==1){if(i==0)value=Parse("#FAFFFAFA");if(i==1)value=Parse("#E8E8BEC9");if(i==2)value=Parse("#633B48");if(i==6)value=Alpha(Accent,96);if(i==7)value=Alpha(Accent,186);}
                if(Theme==0||Theme>=4){if(i==0)value=Alpha(NightBase(Theme,1),250);if(i==1)value=Alpha(NightBase(Theme,2),220);if(i==2)value=ThemeTitle(Theme);if(i==6||i==7)value=Alpha(Accent,i==6?92:171);}
                r["XY"+keys[i]]=Paint(value);
            }
            var rail=Theme==0?Parse("#FFE7D9"):IsLightPalette?Accent:NightAccent;
            r["XYNavThumb"]=Paint(Alpha(rail,IsLightPalette?85:100));
            r["XYNavHover"]=Paint(Alpha(rail,195));
            var mainRail=IsLightPalette?Accent:NightAccent;
            r["XYMainThumb"]=Paint(Alpha(mainRail,IsLightPalette?90:105));
            r["XYMainHover"]=Paint(Alpha(mainRail,205));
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
        void PaintPetal(){
            int a=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Parse("#FFFFFF"),a+8),0),
                new GradientStop(UI.Alpha(UI.Parse("#FFF9F7"),a),.52),
                new GradientStop(UI.Alpha(UI.Parse("#F4CBD8"),a),1)},38);
            Children.Add(plate);double soft=UI.BlurSetting/48d;
            if(soft>0){
                var haze=new Grid{IsHitTestVisible=false,Opacity=soft};
                foreach(var pair in new[]{new[]{"#EDB1C2","0"},new[]{"#FAD9C7","1"}}){
                    var bloom=new Ellipse{Width=(dock?150:500)*(1+soft*.4),Height=(dock?80:330)*(1+soft*.25)};
                    var c=UI.Parse(pair[0]);bloom.Fill=new RadialGradientBrush(UI.Alpha(c,95),UI.Alpha(c,0));
                    bloom.HorizontalAlignment=pair[1]=="0"?HorizontalAlignment.Right:HorizontalAlignment.Left;
                    bloom.VerticalAlignment=pair[1]=="0"?VerticalAlignment.Top:VerticalAlignment.Bottom;
                    bloom.Margin=new Thickness(-32);haze.Children.Add(bloom);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(1,dock));
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1.3),
                BorderBrush=new LinearGradientBrush(UI.Parse("#F8FFFFFF"),UI.Parse("#A8E2B1BE"),60),
                Background=new LinearGradientBrush(UI.Parse("#36FFFFFF"),UI.Parse("#00FFFFFF"),90)});
            Cut();
        }
        void PaintSilk(){
            int a=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Parse("#FEF5EA"),a+6),0),
                new GradientStop(UI.Alpha(UI.Parse("#F8EBDD"),a),.57),
                new GradientStop(UI.Alpha(UI.Parse("#DC9498"),a),1)},dock?4:35);
            Children.Add(plate);double soft=UI.BlurSetting/48d;
            if(soft>0){
                var haze=new Grid{Opacity=soft,IsHitTestVisible=false};
                for(int i=0;i<2;i++){
                    var color=UI.Parse(i==0?"#C74755":"#FFE1C0");
                    var bloom=new Ellipse{Width=(dock?170:400)*(1+.3*soft),Height=(dock?65:245)*(1+.3*soft)};
                    bloom.Fill=new RadialGradientBrush(UI.Alpha(color,96),UI.Alpha(color,0));
                    bloom.HorizontalAlignment=i==0?HorizontalAlignment.Right:HorizontalAlignment.Left;
                    bloom.VerticalAlignment=i==0?VerticalAlignment.Bottom:VerticalAlignment.Top;
                    bloom.Margin=new Thickness(-30);haze.Children.Add(bloom);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(0,dock));
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1.4),
                BorderBrush=new LinearGradientBrush(UI.Parse("#F5FFFDF5"),UI.Parse("#BCB96770"),64)});
            Cut();
        }
        void PaintCoast(){
            int a=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Parse("#D7F6F1"),a+8),0),
                new GradientStop(UI.Alpha(UI.Parse("#94D7DF"),a),.48),
                new GradientStop(UI.Alpha(UI.Parse("#78BECE"),a),.80),
                new GradientStop(UI.Alpha(UI.Parse("#F2CDB4"),a),1)},dock?7:62);
            Children.Add(plate);
            double soft=UI.BlurSetting/48d;
            if(soft>0){
                var haze=new Grid{Opacity=soft,IsHitTestVisible=false};
                for(int i=0;i<2;i++){
                    var shade=UI.Parse(i==0?"#FFFFFF":"#F6B095");
                    var bloom=new Ellipse{Width=(dock?180:440)*(1+soft*.35),Height=(dock?74:270)*(1+soft*.25)};
                    bloom.Fill=new RadialGradientBrush(UI.Alpha(shade,115),UI.Alpha(shade,0));
                    bloom.HorizontalAlignment=i==0?HorizontalAlignment.Left:HorizontalAlignment.Right;
                    bloom.VerticalAlignment=i==0?VerticalAlignment.Top:VerticalAlignment.Bottom;
                    bloom.Margin=new Thickness(-28);haze.Children.Add(bloom);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(4,dock));
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1.4),
                BorderBrush=new LinearGradientBrush(UI.Parse("#F2FFFFFF"),UI.Parse("#AA74BCCB"),75)});
            Cut();
        }
        void PaintMacaron(){
            int a=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Parse("#B9F1DA"),a+4),0),
                new GradientStop(UI.Alpha(UI.Parse("#C9EFFF"),a),.34),
                new GradientStop(UI.Alpha(UI.Parse("#FCE6AA"),a),.68),
                new GradientStop(UI.Alpha(UI.Parse("#F8BEB4"),a),1)},dock?10:40);
            Children.Add(plate);
            double diffusion=UI.BlurSetting/48d;
            if(diffusion>0){
                var haze=new Grid{IsHitTestVisible=false,Opacity=diffusion};
                string[] hues={"#8EDFC0","#9FD9FC","#FFE093","#F7A6BA"};
                for(int i=0;i<hues.Length;i++){
                    var shade=UI.Parse(hues[i]);var bloom=new Ellipse{Width=(dock?145:445)*(1+diffusion*.30),Height=(dock?66:245)*(1+diffusion*.3)};
                    bloom.Fill=new RadialGradientBrush(UI.Alpha(shade,120),UI.Alpha(shade,0));
                    bloom.HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Center:i==2?HorizontalAlignment.Center:HorizontalAlignment.Right;
                    bloom.VerticalAlignment=i<2?VerticalAlignment.Top:VerticalAlignment.Bottom;
                    bloom.Margin=new Thickness(-25);haze.Children.Add(bloom);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(5,dock));
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1.4),
                BorderBrush=new LinearGradientBrush(UI.Parse("#F5FFFFFF"),UI.Parse("#AAA3CFE7"),65),
                Background=new LinearGradientBrush(UI.Parse("#17FFFFFF"),UI.Parse("#00FFFFFF"),90)});
            Cut();
        }
        void PaintObsidian(){
            int alpha=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Parse("#25293A"),alpha+4),0),
                new GradientStop(UI.Alpha(UI.Parse("#101420"),alpha),.34),
                new GradientStop(UI.Alpha(UI.Parse("#0B0E17"),alpha+5),.73),
                new GradientStop(UI.Alpha(UI.Parse("#26212B"),alpha),1)},dock?9:58);
            Children.Add(plate);
            double strength=UI.BlurSetting/48d;
            if(strength>0){
                var haze=new Grid{IsHitTestVisible=false};
                for(int i=0;i<2;i++){
                    var tint=i==0?UI.Mix(UI.NightAccent,UI.Parse("#CE8E48"),.39):UI.Parse("#577BBB");
                    double size=(dock?190:490)*(.74+.56*strength);
                    var halo=new Ellipse{Width=size,Height=size*(dock?.45:.78),
                        Fill=new RadialGradientBrush(UI.Alpha(tint,(int)(strength*(i==0?94:80))),UI.Alpha(tint,0)),
                        HorizontalAlignment=i==0?HorizontalAlignment.Right:HorizontalAlignment.Left,
                        VerticalAlignment=i==0?VerticalAlignment.Top:VerticalAlignment.Bottom,
                        Margin=new Thickness(-size*.12,-size*.20,-size*.1,-size*.16)};
                    haze.Children.Add(halo);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(2,dock));
            var gold=UI.NightAccent;
            var edge=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.Mix(gold,Colors.White,.46),209),0),
                new GradientStop(UI.Alpha(gold,61),.27),
                new GradientStop(UI.Alpha(gold,127),.6),
                new GradientStop(UI.Alpha(gold,45),.79),
                new GradientStop(UI.Alpha(UI.Mix(gold,Colors.White,.3),189),1)},dock?7:27);
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(dock?1.25:1),BorderBrush=edge});
            Cut();
        }
        void PaintNight(){
            int theme=UI.Theme,a=(int)Math.Round(UI.OpacitySetting*2.55);
            var plate=new Border{CornerRadius=new CornerRadius(radius)};
            plate.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Alpha(UI.NightBase(theme,1),a+10),0),
                new GradientStop(UI.Alpha(UI.NightBase(theme,0),a),.58),
                new GradientStop(UI.Alpha(UI.NightBase(theme,2),a),1)},theme==0?32:120);
            Children.Add(plate);
            double diffusion=UI.BlurSetting/48d;
            if(diffusion>0){
                var haze=new Grid{IsHitTestVisible=false,Opacity=diffusion};
                for(int i=0;i<2;i++){
                    var glow=new Ellipse{Width=(dock?180:430)*(1+.5*diffusion),Height=(dock?66:260)*(1+.4*diffusion)};
                    var color=UI.NightBase(theme,i+3);
                    glow.Fill=new RadialGradientBrush(new GradientStopCollection{
                        new GradientStop(UI.Alpha(color,theme==0?88:74),0),new GradientStop(UI.Alpha(color,30),.42),new GradientStop(UI.Alpha(color,0),1)});
                    glow.HorizontalAlignment=i==0?HorizontalAlignment.Right:HorizontalAlignment.Left;
                    glow.VerticalAlignment=i==0?VerticalAlignment.Top:VerticalAlignment.Bottom;
                    glow.Margin=dock?new Thickness(0,-19,0,-15):new Thickness(-35,-60,-48,-70);
                    haze.Children.Add(glow);
                }
                haze.CacheMode=new BitmapCache(1);Children.Add(haze);
            }
            Children.Add(new ThemeDecoration(theme,dock));
            Children.Add(new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(theme==0?1.1:1.5),
                BorderBrush=new LinearGradientBrush(UI.Alpha(UI.Mix(UI.NightAccent,Colors.White,.44),theme==0?160:198),UI.Alpha(UI.NightAccent,theme==0?52:94),theme==0?64:124),
                Background=new LinearGradientBrush(UI.Alpha(Colors.White,theme==0?11:15),UI.Alpha(Colors.White,0),92)});
            Cut();
        }
        void Repaint(){
            Children.Clear();Visibility=UI.HasGlass?Visibility.Visible:Visibility.Collapsed;
            if(!UI.HasGlass)return;
            if(UI.Theme==2){PaintObsidian();return;}
            if(UI.Illustrated(UI.Theme)){Children.Add(new IllustratedPlate(UI.Theme,dock,radius));Cut();return;}
            if(!UI.IsGlass){if(UI.Theme==0)PaintSilk();else if(UI.Theme==1)PaintPetal();else if(UI.Theme==4)PaintCoast();else if(UI.Theme==5)PaintMacaron();else PaintNight();return;}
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
            var picker=SmallLink("自定",()=>PickColor(current,choose),UI.Edit);
            picker.Name="CustomColorPickerButton";
            System.Windows.Automation.AutomationProperties.SetName(picker,"打开可视化颜色选择器");
            picker.ToolTip="可视化选色，无需记住 HEX 颜色代码";
            row.Children.Add(UI.Margin(picker,8));
            return row;
        }
        FrameworkElement GlassControls(){
            bool crystal=P.Theme==3;
            var material=crystal?null:UI.Material(P,P.Theme);
            string accent=UI.MaterialAccent(P,P.Theme);
            int opacity=crystal?P.GlassOpacity:material.Opacity;
            int blur=crystal?P.Blur:material.Blur;
            Action<string> color=delegate(string c){
                if(crystal)P.Accent=c;else material.Accent=c;
                UI.ApplyLook(P);hub.Changed(null);
            };
            var options=new List<UIElement>();
            if(!crystal)options.Add(SettingRow("\uE7B3","主题材质","主题玻璃或不透明材质，独立保存",
                Switch(material.Glass,"主题玻璃",delegate{material.Glass=!material.Glass;UI.ApplyLook(P);hub.Changed(null);})));
            var swatches=(crystal&&UI.Accents.Contains(accent)?UI.Accents:(crystal?new[]{accent}:new[]{UI.ThemeDefaultAccents[P.Theme],accent}).Concat(UI.Accents).Distinct().ToArray());
            options.Add(SettingRow("\uE790","强调色","只影响当前主题；切换主题时保留各自颜色",ColorOptions(accent,swatches,color)));
            options.Add(SettingRow("\uE7B3","玻璃透明度","数值越高，背景越通透",RangeControl("玻璃透明度",100-opacity,2,36,v=>{
                if(crystal)P.GlassOpacity=100-v;else material.Opacity=100-v;UI.ApplyLook(P);QueueLook();
            })));
            options.Add(SettingRow("\uE91B","柔光模糊","控制内部光晕的柔和度与扩散；不模糊桌面壁纸",RangeControl("柔光模糊",blur,0,48,v=>{
                if(crystal)P.Blur=v;else material.Blur=v;UI.ApplyLook(P);QueueLook();
            }," px")));
            if(!crystal&&!material.Glass)for(int i=1;i<options.Count;i++)options[i].IsEnabled=false;
            var reset=UI.LabelBtn(UI.Refresh,"恢复默认",delegate{
                appearanceTimer.Stop();
                if(lookDirty){appearanceTimer.Tick-=CommitLook;lookDirty=false;}
                UI.ResetThemeMaterial(P);UI.ApplyLook(P);hub.Changed(null);
            });
            reset.Name="ThemeResetButton";
            System.Windows.Automation.AutomationProperties.SetName(reset,"恢复当前主题默认参数");
            reset.ToolTip="仅恢复当前主题材质、强调色、透明度和柔光；保留其他设置";
            options.Add(SettingRow(UI.Refresh,"恢复默认参数","仅重置当前主题外观，保留其他主题与动效设置",reset));
            return GroupPanel(options.ToArray());
        }
    }
}
