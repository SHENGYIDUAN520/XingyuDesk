using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Xingyu {
    static partial class UI {
        public static readonly string[] Themes={"星海蓝","暮光紫","极光青","晶透"};
        public static readonly string[] Levels={"完整","轻柔","关闭"};
        public static int Theme {get;private set;}
        static readonly Dictionary<string,LinearGradientBrush> gradients=new Dictionary<string,LinearGradientBrush>();
        public static Color Tint(string value,int theme){
            Color c=(Color)ColorConverter.ConvertFromString(value);
            if(theme==3)return Crystal(value,c);
            if(theme==0||c.B<=c.G||c.B<=c.R||c.B-c.R<6)return c;
            double r=c.R,g=c.G,b=c.B;
            // Shift blue surfaces and accents together. Preserve semantic colors and real app art.
            if(theme==1)
                return Color.FromArgb(c.A,(byte)(r*.53+b*.47),(byte)(g*.71+r*.29),(byte)(b*.97+r*.03));
            return Color.FromArgb(c.A,(byte)(r*.86+g*.14),(byte)(g*.42+b*.58),(byte)(b*.62+g*.38));
        }
        public static void ApplyLook(Prefs p){
            if(p.Theme<0||p.Theme>=Themes.Length)p.Theme=0;
            if(p.MotionLevel<0||p.MotionLevel>=Levels.Length)p.MotionLevel=0;
            Motion.Level=p.MotionLevel;
            Motion.Profile=Math.Max(0,Math.Min(4,p.GlobalMotionStyle));Motion.Speed=Math.Max(60,Math.Min(160,p.GlobalMotionSpeed));
            bool refresh=Theme!=p.Theme||AccentHex!=p.Accent||OpacitySetting!=p.GlassOpacity||BlurSetting!=p.Blur;
            Theme=p.Theme;
            Look=p;
            Motion.Quality=p.Quality;
            AccentHex=Hex(p.Accent,"#2562D6");
            OpacitySetting=Math.Max(64,Math.Min(p.GlassOpacity,98));
            BlurSetting=Math.Max(0,Math.Min(p.Blur,48));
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
        }
        public static RadialGradientBrush Glow(string color){
            var c=B(color).Color;
            return new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
        }
    }

    // Compact vector previews keep the other two colorways visible at all times.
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
            d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),11,11));
            d.PushTransform(new ScaleTransform(ActualWidth/270,ActualHeight/82));
            d.DrawRectangle(new LinearGradientBrush(color(sky[t]),color(horizon[t]),83),null,new Rect(0,0,270,82));
            d.DrawEllipse(new RadialGradientBrush(color("#AAFFFFFF"),color("#00FFFFFF")),null,new Point(190,30),47,47);
            d.DrawEllipse(fill("#F8FFFD"),null,new Point(190,30),11,11);
            d.DrawGeometry(null,new Pen(fill("#BDFFFFFF"),.8),Geometry.Parse("M 177,33 Q 132,55 202,29 Q 239,12 201,24"));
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
            if(motion<2&&P.Quality==0)P.Quality=2;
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
            Section("外观与动效",SmallLink("进入特效中心",()=>Navigate("特效中心")),0,8);
            var themes=new UniformGrid{Columns=4,Margin=new Thickness(-5,0,-5,10)};
            for(int i=0;i<UI.Themes.Length;i++){
                int choice=(i+3)%4;bool selected=P.Theme==choice;
                var art=new Swatch{Scheme=choice,Height=78,IsHitTestVisible=false};
                var marker=UI.Size(UI.Box(selected?UI.G(UI.Check,11,"#11213C"):null,selected?"#F3FFFFFF":"#221D254A",10,0,"#B2E2F5FF"),19,19);
                var name=UI.T(UI.Themes[choice],15,UI.White,true);
                name.Foreground=Brushes.White;
                var inside=UI.Layers(art,UI.Margin(UI.Row(marker,UI.Margin(name,9)),16));
                var btn=UI.Btn(inside,()=>ChangeAppearance(choice,P.MotionLevel),UI.Themes[choice]+(selected?"  ·  当前主题":""));
                btn.BorderThickness=new Thickness(2);btn.BorderBrush=UI.B(selected?"#DAF3FF":"#374B6A");btn.Padding=new Thickness(2);
                UI.Animate(btn,marker,1.19);
                themes.Children.Add(UI.Margin(btn,5,0,5));
            }
            content.Children.Add(themes);
            if(UI.IsGlass)content.Children.Add(UI.Margin(GlassControls(),0,0,0,9));
            var buttons=UI.Row();
            for(int i=0;i<UI.Levels.Length;i++){
                int level=i;var option=Filter(UI.Levels[i],(P.Quality==0?2:P.MotionLevel)==i,()=>ChangeAppearance(P.Theme,level));
                option.Margin=new Thickness(8,0,0,0);buttons.Children.Add(option);
            }
            string note=!SystemParameters.ClientAreaAnimation?"Windows 已关闭动画，当前使用静态界面":
                P.Quality==0?"全局动效已关闭，选择完整或轻柔可重新开启":P.MotionLevel==0?"启动栏随指针起伏，星空和湖面在前台缓缓流动":
                P.MotionLevel==1?"保留短暂淡入淡出，停止位移、放大和场景循环":"立即切换页面，保留按钮高亮与键盘焦点";
            content.Children.Add(GroupPanel(SettingRow(UI.Star,"动画效果",note,buttons)));
            Button profile=null;
            profile=UI.LabelBtn(UI.Down,Motion.Profiles[Math.Max(0,Math.Min(4,P.GlobalMotionStyle))],delegate{
                var m=new ContextMenu();
                for(int i=0;i<Motion.Profiles.Length;i++){
                    int n=i;m.Items.Add(UI.Item(Motion.Profiles[n],P.GlobalMotionStyle==n?UI.Check:null,delegate{
                        P.GlobalMotionStyle=n;UI.ApplyLook(P);hub.Save();Rebuild(true);Motion.WindowIn(shell);
                    }));
                }
                UI.Open(m,profile);
            });
            content.Children.Add(UI.Margin(GroupPanel(
                SettingRow(UI.Star,"全局过渡风格","打开、收起、退出、页面和弹窗切换；随机不连续重复",profile),
                SettingRow(UI.Clock,"动画速度","数值越高，过渡越短",RangeControl("全局动画速度",P.GlobalMotionSpeed,60,160,v=>{P.GlobalMotionSpeed=v;UI.ApplyLook(P);QueueLook();},"%")),
                SettingRow(UI.Launch,"预览窗口过渡","立即播放当前进入动画",UI.LabelBtn(UI.Launch,"播放预览",delegate{Motion.WindowIn(shell);}))),0,9,0,0));
        }
    }
}
