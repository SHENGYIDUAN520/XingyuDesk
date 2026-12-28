using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xingyu {
    sealed partial class Library {
        ScenePreview preview;
        int effectsTab;
        static readonly string[] slices={"桌面氛围","鼠标与光效","启动栏与应用库"};
        static readonly string[] grades={"关闭","节能","均衡","华丽","高刷"};
        static readonly Fx[] featured={Fx.Snow,Fx.Stars,Fx.Petals,Fx.Fireflies,Fx.Aurora,Fx.Particles};
        static readonly Fx[] other={Fx.Trail,Fx.Ripple,Fx.Burst,Fx.Silk,Fx.Dock,Fx.Shine,Fx.Sky};
        static readonly string[] titles={"冬日飞雪","星海幻梦","樱花飘落","萤火森林","极光幻彩","光点粒子",
            "光粒拖尾","点击涟漪","星光绽放","柔和流光","启动栏弹性","悬浮高光","星空与湖面"};
        static readonly string[] symbols={"\uE9CA",UI.Star,"\uE8D9","\uE706","\uE790","\uE734",
            "\uE962","\uE91B","\uE735","\uE9D9",UI.Apps,"\uE734","\uE706"};
        readonly DispatcherTimer fxSave=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(250)};
        bool fxQueued;
        void UpdateFx(bool rebuild){
            if(preview!=null)preview.Refresh();
            if(rebuild){
                fxSave.Stop();hub.Save();UI.ApplyLook(P);
                if(hub.Air!=null)hub.Air.Configure();
                if(hub.Dock!=null){hub.Dock.RefreshShelf();if(P.Quality>0&&P.Has(Fx.Dock))hub.Dock.PreviewMotion();}
                Rebuild(true);
            }else{
                if(!fxQueued){fxQueued=true;fxSave.Tick+=delegate{
                    fxSave.Stop();hub.Save();
                    if(hub.Air!=null)hub.Air.Update();
                };}
                fxSave.Stop();fxSave.Start();
            }
        }
        void SetGrade(int grade){
            P.Quality=Math.Max(0,Math.Min(grade,grades.Length-1));
            if(P.Quality>0&&P.MotionLevel!=0)P.MotionLevel=0;
            UpdateFx(true);
        }
        void ToggleEffect(Fx f){P.FxMask^=(int)f;UpdateFx(true);}
        void ToggleWorld(){
            P.EffectsEnabled=!P.EffectsEnabled;
            if(P.EffectsEnabled){
                if(P.Quality==0)P.Quality=2;
                P.MotionLevel=0;
                if(((Fx)P.FxMask&Atmosphere.World)==0)P.FxMask|=(int)Fx.Stars;
            }
            UpdateFx(true);
        }
        string StateHint(){
            if(!SystemParameters.ClientAreaAnimation)return "Windows 已关闭动画，当前为静态预览";
            if(P.Quality==0||P.MotionLevel==2)return "所有动效已关闭，选择档位即可恢复";
            if(P.MotionLevel==1)return "当前为轻柔模式，选择档位可恢复场景";
            if(Motion.Suspended)return "已暂停，退出节能或全屏状态后恢复";
            if(!P.EffectsEnabled)return "仅在此处预览，桌面特效未开启";
            if(((Fx)P.FxMask&Atmosphere.World)==0)return "请至少选一项桌面或鼠标效果";
            return "回到桌面即可查看，切换应用时自动暂停";
        }
        void Effects(){
            var state=UI.Row(UI.T("应用到桌面",13,UI.Ink,true),UI.Margin(Switch(P.EffectsEnabled,"应用到桌面",ToggleWorld),12));
            TitleLine("特效中心",StateHint(),state);
            var top=UI.Columns(-1,13,326);
            preview=new ScenePreview(P);
            UI.Place(top,preview);
            var gradeRow=new UniformGrid{Columns=grades.Length,Margin=new Thickness(-2,0,-2,0)};
            for(int i=0;i<grades.Length;i++){
                int n=i;
                bool active=(P.MotionLevel==2?0:P.Quality)==i;
                var b=Filter(grades[i],active,delegate{SetGrade(n);});
                b.Margin=new Thickness(2,0,2,0);b.Padding=new Thickness(5,0,5,0);
                if(i==EffectField.HighRefresh)b.ToolTip="自适应渲染：桌面最高 60 FPS，普通窗口最高 30 FPS；按分辨率降低实际帧率和粒子密度。";
                gradeRow.Children.Add(b);
            }
            bool high=P.Quality==EffectField.HighRefresh&&P.MotionLevel==0;
            var desc=UI.T(high?"按显示面积自适应，保留原特效设置":"关闭可停止桌面和界面的全部动画",11.8,UI.Soft);
            string fps=P.Quality>0&&P.MotionLevel==0?"最高 "+Math.Min(RenderBudget.DesktopMax,EffectField.Fps(P.Quality))+" 帧/秒":"静态";
            var line=UI.Columns(-1,0);UI.Place(line,UI.T("性能档位",14,UI.White,true));UI.Place(line,UI.T(fps,12,UI.Blue),1);
            var tone=ColorOptions(P.ParticleColor,new[]{"#98DFFF","#80E8CE","#FFB4D4","#C3ABFF","#FFD18E"},
                delegate(string c){P.ParticleColor=c;UpdateFx(true);});
            var colors=UI.Columns(41,-1);
            UI.Place(colors,UI.T("色彩",12.5,UI.Soft,true));UI.Place(colors,UI.End(tone),1);
            var opts=UI.Col(line,UI.Margin(gradeRow,0,12,0,8),desc,UI.Margin(colors,0,14));
            UI.Place(top,UI.Box(opts,"#192A44",16,16,"#304260"),2);
            content.Children.Add(top);
            var tabs=UI.Row();
            for(int i=0;i<3;i++){
                int at=i;var tab=Filter(slices[i],i==effectsTab,delegate{
                    effectsTab=at;Rebuild(true);
                    if(Motion.Enabled&&content.Children.Count>3)Motion.Entrance((FrameworkElement)content.Children[3],5,0,154);
                });
                tab.Margin=new Thickness(0,0,7,0);tabs.Children.Add(tab);
            }
            var choice=UI.Columns(-1,0);
            UI.Place(choice,tabs);
            UI.Place(choice,UI.T("独立开关   ·   可多选叠加",12,UI.Soft),1);
            content.Children.Add(UI.Margin(choice,0,16,0,6));
            var tiles=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
            int first=effectsTab==0?0:effectsTab==1?6:10,limit=effectsTab==0?6:effectsTab==1?10:13;
            tiles.Height=197;tiles.VerticalAlignment=VerticalAlignment.Top;
            for(int i=first;i<limit;i++){
                int n=i;Fx key=i<6?featured[n]:other[n-6];bool enabled=P.Has(key);
                var row=UI.Columns(36,-1,0);
                string[] colorset={"#75C9FF","#A7A3FF","#FF9FBE","#60DCC2","#93ACFF","#F6C38D"};
                var symbol=UI.Size(UI.Box(EffectGlyph(n,colorset[n%6]),"#24"+colorset[n%6].Substring(1),10),32,32);
                UI.Place(row,symbol);UI.Place(row,UI.Margin(UI.T(titles[n],13.5,UI.White,true),6),1);
                UI.Place(row,Switch(enabled,titles[n],delegate{ToggleEffect(key);}),2);
                var slider=RangeControl(titles[n]+"强度",P.Strength(key),0,100,delegate(int v){
                    P.Strengths[key.ToString()]=v;UpdateFx(false);
                });
                var card=UI.Box(UI.Col(row,UI.Margin(UI.Center(slider),0,5)),enabled?"#1A2B47":"#192A44",14,12,enabled?"#7091CE":"#304260");
                card.Height=90;card.VerticalAlignment=VerticalAlignment.Top;card.Margin=new Thickness(5,4,5,4);
                tiles.Children.Add(card);
            }
            content.Children.Add(tiles);
            var controls=new UniformGrid{Columns=3};
            controls.Children.Add(UI.Center(UI.Col(UI.T("全局密度",12.5,UI.Ink,true),UI.Margin(RangeControl("粒子密度",P.Density,1,100,v=>{P.Density=v;UpdateFx(false);}),0,3))));
            controls.Children.Add(UI.Center(UI.Col(UI.T("移动速度",12.5,UI.Ink,true),UI.Margin(RangeControl("动画速度",P.Speed,1,100,v=>{P.Speed=v;UpdateFx(false);}),0,3))));
            controls.Children.Add(UI.Center(UI.Col(UI.T("特效不透明度",12.5,UI.Ink,true),UI.Margin(RangeControl("特效不透明度",P.FxOpacity,0,100,v=>{P.FxOpacity=v;UpdateFx(false);}),0,3))));
            content.Children.Add(UI.Margin(UI.Box(controls,"#192A44",14,13,"#304260"),0,9));
            string help=effectsTab==0?"切换应用或进入全屏、节能状态时自动暂停。特效不接收点击，也不会修改壁纸。":
                effectsTab==1?"鼠标特效只响应桌面和预览区。开启涟漪、星光绽放后，可在上方点击体验。":
                "启动栏弹性和悬浮高光会作用于实际按钮，星空与湖面用于首页和游戏库。";
            content.Children.Add(UI.Margin(UI.T(help,12,UI.Soft),2,12,0,6));
        }
        static FrameworkElement EffectGlyph(int n,string color){
            string[] paths={
                "M 12,2 V 22 M 3.35,7 L 20.65,17 M 20.65,7 L 3.35,17 M 9,4 L 12,7 L 15,4 M 9,20 L 12,17 L 15,20 M 3.5,10.5 L 7.5,9.5 L 6.5,5.5 M 17.5,18.5 L 16.5,14.5 L 20.5,13.5 M 3.5,13.5 L 7.5,14.5 L 6.5,18.5 M 17.5,5.5 L 16.5,9.5 L 20.5,10.5",
                "M 10,3 Q 10.7,10.4 18,12 Q 10.8,13.6 10,21 Q 9,13.5 2.2,12 Q 9.1,10.4 10,3 Z M 18,2 V 8 M 15,5 H 21",
                "M 12,11 C 2,1 14,-1 15,4 Q 16,6 13,11 C 21,0 27,14 15,13 C 27,16 15,27 12,15 C 10,27 -2,18 9,13 C -4,15 3,1 11,11 Z M 12,12 L 12,13",
                "M 5,12 Q 10,13 13,19 Q 5,24 5,12 Z M 7,10 Q 11,6 15,10 Q 18,14 14,17 M 12,8 C 11,-1 6,2 7,9 M 16,12 C 27,13 21,21 15,16 M 19,2 V 8 M 16,5 H 22",
                "M 2,14 Q 5,2 11,11 T 22,6 M 2,19 Q 6,8 11,16 T 22,11 M 3,7 Q 6,1 10,5",
                "M 7,4 A 3,3 0 1 0 7.01,4 M 17,10 A 4.5,4.5 0 1 0 17.01,10 M 5,16 A 2,2 0 1 0 5.01,16 M 18,3 V 6 M 16.5,4.5 H 19.5"
            };
            if(n>=paths.Length)return UI.Glyph(symbols[n],17,color);
            var path=new System.Windows.Shapes.Path{Width=19,Height=19,Stretch=Stretch.Uniform,Data=Geometry.Parse(paths[n]),
                Stroke=UI.B(color),StrokeThickness=1.45,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            return UI.Center(path);
        }
        public void RefreshPreviewDisplay(){if(preview!=null)preview.DisplayChanged();}
        public void PowerChanged(){
            if(preview!=null)preview.Refresh();
            if(!IsVisible||ClosingNow)return;
            if(page=="首页"||page=="游戏库"||page=="特效中心")Rebuild(true);
            else ShowStatus(hub.Sync!=null&&hub.Sync.Busy);
        }
    }
}
