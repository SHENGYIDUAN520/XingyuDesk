using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Xingyu {
    static partial class UI {
        public static readonly string[] Themes={"绯月华章","樱雾绮梦","鎏金山月","晶透","海盐假日","马卡龙梦境","奶油日记","柠檬苏打","月蝶花庭","紫翼花语"};
        public static readonly string[] ThemeCaptions={"月白绯缎","樱雪白瓷","墨岭金辉","亮色晶透","海风珊瑚","柔彩糖果","暖调纸艺","柠黄薄荷","冰蓝花廊","紫晶花影"};
        // Appearance order is independent of the stable IDs saved in preferences.
        internal static readonly int[] ThemeOrder={3,1,2,0,8,4,5,6,7,9};
        internal static bool Illustrated(int theme){return theme==8||theme==9;}
        public static readonly string[] Levels={"完整","轻柔","关闭"};
        public static int Theme {get;private set;}
        static readonly Dictionary<string,LinearGradientBrush> gradients=new Dictionary<string,LinearGradientBrush>();
        public static Color Tint(string value,int theme){
            if(value=="#FDFBFC")return theme==0?Parse("#FFF7EF"):Tint(White,theme);
            Color c=(Color)ColorConverter.ConvertFromString(value);
            if(theme==3)return Crystal(value,c);
            if(theme==1&&theme==Theme)return PetalTint(value,c);
            if(theme==Theme&&ThemeIsLight(theme))return LightThemeTint(value,c,theme);
            Color tinted=c;
            if(c.B>c.G&&c.B>c.R&&c.B-c.R>=6){
                double r=c.R,g=c.G,b=c.B;
                if(theme==1)tinted=Color.FromArgb(c.A,(byte)(r*.53+b*.47),(byte)(g*.71+r*.29),(byte)(b*.97+r*.03));
                else if(theme==2){double l=.2126*r+.7152*g+.0722*b;tinted=Color.FromArgb(c.A,(byte)Math.Min(255,l*1.12+5),(byte)Math.Min(255,l*.98+2),(byte)Math.Min(255,l*.79+4));}
                else {double l=.2126*r+.7152*g+.0722*b;var hue=NightBase(theme,3);
                    tinted=Color.FromArgb(c.A,(byte)Math.Min(255,l*.87+hue.R*.13),(byte)Math.Min(255,l*.87+hue.G*.13),(byte)Math.Min(255,l*.87+hue.B*.13));}
            }
            return theme==Theme&&theme==2?ObsidianTint(value,tinted):tinted;
        }
        public static void ApplyLook(Prefs p){
            if(p.Theme<0||p.Theme>=Themes.Length)p.Theme=0;
            if(p.MotionLevel<0||p.MotionLevel>=Levels.Length)p.MotionLevel=0;
            Motion.Level=p.MotionLevel;
            Motion.Profile=Motion.NormalizeProfile(p.GlobalMotionStyle);Motion.Speed=Math.Max(60,Math.Min(160,p.GlobalMotionSpeed));
            ValidateMaterials(p);
            var material=p.Theme==3?null:Material(p,p.Theme);
            bool glass=material!=null&&material.Glass;
            string accent=MaterialAccent(p,p.Theme);
            int opacity=p.Theme==3?p.GlassOpacity:material.Opacity,blur=p.Theme==3?p.Blur:material.Blur;
            bool refresh=Theme!=p.Theme||DarkGlassEnabled!=glass||AccentHex!=accent||OpacitySetting!=opacity||BlurSetting!=blur;
            Theme=p.Theme;
            Look=p;
            Motion.Quality=p.Quality;
            DarkGlassEnabled=glass;AccentHex=accent;
            OpacitySetting=Math.Max(64,Math.Min(opacity,98));
            BlurSetting=Math.Max(0,Math.Min(blur,48));
            SyncResources();
            if(!refresh)return;
            foreach(var item in brushes)
                if(!item.Value.IsFrozen)item.Value.Color=Tint(item.Key,Theme);
            foreach(var item in gradients){
                var keys=item.Key.Split('|');var b=item.Value;
                if(b.IsFrozen)continue;
                for(int i=0;i<2;i++)b.GradientStops[i].Color=Tint(keys[i],Theme);
            }
            Frost.UpdateLayers();
            IslandPalette.Apply();
        }
        public static RadialGradientBrush Glow(string color){
            var c=B(color).Color;
            return new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
        }
    }

    // Render each theme independently from the current palette.
    sealed class Swatch:FrameworkElement {
        public int Scheme;
        protected override void OnRender(DrawingContext d){
            if(ActualWidth<=0||ActualHeight<=0)return;
            Func<string,Color> color=s=>(Color)ColorConverter.ConvertFromString(s);
            Func<string,Brush> fill=s=>new SolidColorBrush(color(s));
            string[] baseTone={"#172C62","#392054","#10394A","#3066AB"};
            string[] sky={"#558BE2","#905EC9","#218F9A","#75B9F8"};
            string[] horizon={"#89F0FC","#FFC7CF","#A4FFD4","#E5FAFF"};
            string[] dark={"#365795","#674085","#276569","#85A9E4"};
            int t=Scheme;
            if(t!=3){d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),11,11));ThemeArt.Hero(d,t,ActualWidth,ActualHeight,VisualTreeHelper.GetDpi(this).DpiScaleX,true);d.Pop();return;}
            d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),11,11));
            d.PushTransform(new ScaleTransform(ActualWidth/270,ActualHeight/82));
            d.DrawRectangle(new LinearGradientBrush(color(sky[t]),color(horizon[t]),83),null,new Rect(0,0,270,82));
            d.PushTransform(new ScaleTransform(1,ActualWidth*82/(ActualHeight*270),190,30));
            d.DrawEllipse(new RadialGradientBrush(color("#AAFFFFFF"),color("#00FFFFFF")),null,new Point(190,30),47,47);
            d.DrawEllipse(fill("#F8FFFD"),null,new Point(190,30),11,11);
            d.DrawGeometry(null,new Pen(fill("#BDFFFFFF"),.8),Geometry.Parse("M 177,33 Q 132,55 202,29 Q 239,12 201,24"));
            d.Pop();
            d.DrawGeometry(fill(dark[t]),null,Geometry.Parse("M 88,77 L 129,35 L 149,46 L 155,43 L 187,64 L 216,50 L 223,52 L 262,24 L 270,29 V 83 H 88 Z"));
            d.DrawGeometry(fill(baseTone[t]),null,Geometry.Parse("M 42,82 L 78,34 L 121,60 L 139,57 L 197,82 L 221,65 L 233,64 L 270,40 V 84 H 40 Z"));
            d.DrawRectangle(new LinearGradientBrush(color(baseTone[t]),color("#00152848"),0),null,new Rect(0,0,233,82));
            var rng=new Random(29);
            for(int i=0;i<26;i++)d.DrawEllipse(fill("#ABFFFFFF"),null,new Point(rng.Next(87,269),rng.Next(3,39)),.8,.8);
            d.Pop();d.Pop();
        }
    }
    sealed partial class Library {
        void ChangeAppearance(int theme,int motion){
            if(P.Theme==theme&&P.MotionLevel==motion&&(P.Quality!=0||motion==2))return;
            if(motion<2&&P.Quality==0)P.Quality=EffectField.HighRefresh;
            if(motion!=0)hub.StopLaunchCue();
            bool colors=P.Theme!=theme;
            P.Theme=theme;P.MotionLevel=motion;
            UI.ApplyLook(P);
            hub.Save();hub.Reload();if(hub.Air!=null)hub.Air.Configure();
            if(Motion.Enabled){
                Motion.Entrance(content,colors?4:0,0,185);
                if(hub.Dock!=null)hub.Dock.PreviewMotion();
            }
        }
        void Appearance(){
            var startTheme=Switch(P.RandomThemeOnLogin,"开机随机主题",delegate{
                BootTheme.SetEnabled(P,!P.RandomThemeOnLogin,BootTheme.CurrentLoginKey());
                hub.Changed(null);
            });
            startTheme.Name="StartupRandomThemeSwitch";
            startTheme.ToolTip="Windows 每次新登录自动切换主题；同一次登录中重启软件不会重复切换";
            var appearanceTools=UI.Row(UI.T("登录时随机切换主题",12.5,UI.Soft),UI.Margin(startTheme,9,0,0));
            Section("选择主题",appearanceTools,0,8);
            var themes=new UniformGrid{Columns=5,Margin=new Thickness(-5,0,-5,6)};
            for(int i=0;i<UI.Themes.Length;i++){
                int choice=UI.ThemeOrder[i];bool selected=P.Theme==choice;
                var art=new Swatch{Scheme=choice,Height=76,IsHitTestVisible=false};
                var marker=UI.Size(UI.Box(selected?UI.G(UI.Check,11,"#11213C"):null,selected?"#F3FFFFFF":"#221D254A",10,0,"#B2E2F5FF"),19,19);
                var name=UI.T(UI.Themes[choice],15,UI.White,true);
                name.Foreground=UI.ThemeIsLight(choice)&&choice!=3?UI.Paint(UI.ThemeTitle(choice)):Brushes.White;
                var caption=UI.T(UI.ThemeCaptions[choice],11,UI.White);caption.Foreground=UI.ThemeIsLight(choice)&&choice!=3?UI.Paint(UI.Alpha(UI.ThemeTitle(choice),190)):UI.Paint(UI.Alpha(Colors.White,215));var inside=UI.Layers(art,UI.Margin(UI.Row(marker,UI.Margin(UI.Col(name,caption),9)),12));
                var btn=UI.Btn(inside,()=>ChangeAppearance(choice,P.MotionLevel),UI.Themes[choice]+(selected?"  ·  当前主题":""));
                btn.Name="ThemeChoice"+choice;
                btn.BorderThickness=new Thickness(2);btn.BorderBrush=selected?UI.Paint(UI.Parse(UI.AccentHex)):Brushes.Transparent;btn.Padding=new Thickness(2);
                UI.Animate(btn,marker,1.19);
                themes.Children.Add(UI.Margin(btn,5,0,5,6));
            }
            content.Children.Add(themes);
            content.Children.Add(GlassControls());
        }
        int lastLaunchStyle;
        void MotionSettings(){
            var enable=Switch(P.AppLaunchAnimation,"应用启动动画",delegate{
                P.AppLaunchAnimation=!P.AppLaunchAnimation;
                if(!P.AppLaunchAnimation)hub.StopLaunchCue();
                hub.Save();Rebuild(true);
            });
            enable.Name="AppLaunchToggle";
            var shuffle=Switch(P.AppLaunchStyle==3,"随机轮换启动动画",delegate{
                if(P.AppLaunchStyle==3)P.AppLaunchStyle=lastLaunchStyle;
                else {lastLaunchStyle=P.AppLaunchStyle;P.AppLaunchStyle=3;}
                hub.Save();Rebuild(true);
            });
            shuffle.Name="LaunchShuffle";
            var play=UI.LabelBtn(UI.Launch,"播放预览",delegate{
                if(!Motion.Full||!P.AppLaunchAnimation){Toast("请先开启应用启动动画和完整动效");return;}
                if(!hub.Demo)hub.PreviewLaunchCue();
            },true);
            play.Name="PlayLaunchPreview";
            var controls=UI.Row(UI.T("随机轮换",12.5,UI.Soft),UI.Margin(shuffle,8,0,17),
                UI.T("启用",12.5,UI.Soft),UI.Margin(enable,8,0,16),play);
            Section("应用启动动画",controls,0,9);
            var gallery=new UniformGrid{Columns=6,Margin=new Thickness(-4,0,-4,0)};
            foreach(int choice in LaunchCue.Choices){
                int style=choice;bool on=P.AppLaunchStyle==style;
                var sample=new LaunchSample(style);
                var text=UI.Center(UI.T(LaunchCue.Styles[style],12.5,on?UI.Blue:UI.Ink,true));
                var tile=UI.Btn(UI.Col(sample,UI.Margin(text,0,3,0,9)),delegate{
                    lastLaunchStyle=P.AppLaunchStyle=style;hub.Save();Rebuild(true);
                },"选择"+LaunchCue.Styles[style],"#192A44");
                tile.MouseEnter+=delegate{sample.Play();};
                tile.GotKeyboardFocus+=delegate{sample.Play();};
                tile.Name="LaunchChoice"+style;tile.Height=128;tile.Padding=new Thickness(5,0,5,0);
                tile.BorderBrush=on?UI.Paint(UI.Parse(UI.AccentHex)):UI.B("#304260");
                if(on)tile.BorderThickness=new Thickness(1.8);
                gallery.Children.Add(UI.Margin(tile,4,0,4));
            }
            content.Children.Add(gallery);
            string current=!P.AppLaunchAnimation?"启动动画已关闭":!Motion.Full?"完整动效开启后才播放启动动画":
                P.AppLaunchStyle==3?"随机轮换已开启，每轮六款，连续两次不会重复":"已选择「"+LaunchCue.Styles[P.AppLaunchStyle]+"」";
            content.Children.Add(UI.Margin(UI.T(current+"。悬停预览，点击固定风格。",12,UI.Soft),2,9,0,12));
            var buttons=UI.Row();
            for(int i=0;i<UI.Levels.Length;i++){
                int level=i;var option=Filter(UI.Levels[i],(P.Quality==0?2:P.MotionLevel)==i,()=>ChangeAppearance(P.Theme,level));
                option.Name="GlobalMotion"+i;option.Margin=new Thickness(8,0,0,0);buttons.Children.Add(option);
            }
            string note=!SystemParameters.ClientAreaAnimation?"Windows 已关闭动画，当前使用静态界面":
                P.Quality==0?"全局动效已关闭，选择完整或轻柔可重新开启":P.MotionLevel==0?"启动栏随指针起伏，星光、月影与花瓣随主题在前台流动":
                P.MotionLevel==1?"保留短暂淡入淡出，停止位移、放大和场景循环":"立即切换页面，保留按钮高亮与键盘焦点";
            Button profile=null;
            profile=UI.LabelBtn(UI.Down,Motion.Profiles[Motion.NormalizeProfile(P.GlobalMotionStyle)],delegate{
                var m=new ContextMenu();
                for(int i=0;i<Motion.Profiles.Length;i++){
                    int n=i==Motion.Profiles.Length-1?4:i<4?i:i+1;m.Items.Add(UI.Item(Motion.Profiles[n],P.GlobalMotionStyle==n?UI.Check:null,delegate{
                        P.GlobalMotionStyle=n;UI.ApplyLook(P);hub.Save();Rebuild(true);Motion.WindowIn(shell);
                    }));
                }
                UI.Open(m,profile);
            });
            content.Children.Add(GroupPanel(
                SettingRow(UI.Launch,"启动动画大小","相对图标和光效尺寸，自动避让屏幕边界",RangeControl("启动动画大小",P.AppLaunchScale,80,150,v=>{P.AppLaunchScale=v;QueueLook();})),
                SettingRow(UI.Star,"全局动画",note,buttons),
                SettingRow(UI.Apps,"窗口过渡","打开、收起、退出和弹窗时播放",UI.Row(profile,UI.Margin(UI.LabelBtn(UI.Launch,"预览",delegate{Motion.WindowIn(shell);}),9))),
                SettingRow(UI.Clock,"动画速度","数值越高，窗口过渡与启动动画越快",RangeControl("全局动画速度",P.GlobalMotionSpeed,60,160,v=>{P.GlobalMotionSpeed=v;UI.ApplyLook(P);QueueLook();},"%"))));
            var effects=SmallLink("前往特效中心",()=>Navigate("特效中心"));
            effects.Name="OpenEffects";
            content.Children.Add(UI.Margin(UI.End(effects),0,6));
        }
    }
}
