using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xingyu {
    sealed class SceneRecipe {
        internal const Fx Scenery=Atmosphere.World&~Atmosphere.Interactive;
        internal static readonly SceneRecipe[] All={
            new SceneRecipe("星屿月夜","星光与流星  ·  平静的湖边夜色",Fx.Stars,"#98DFFF",52,55,73),
            new SceneRecipe("极光雪岭","飞雪与极光  ·  雪山上空的光幕",Fx.Snow|Fx.Aurora,"#86FFE1",64,45,79),
            new SceneRecipe("樱落晚霞","花瓣与微光  ·  风吹落整片春色",Fx.Petals|Fx.Particles,"#FFB4D4",63,53,87),
            new SceneRecipe("萤火深林","萤火与星点  ·  林间浮动的暖光",Fx.Fireflies|Fx.Stars,"#B3F693",57,42,86),
            new SceneRecipe("细雨霓虹","细雨与光点  ·  夜幕下的城市",Fx.Rain|Fx.Particles,"#ABBCFF",69,54,81),
            new SceneRecipe("深海浮光","气泡与流光  ·  阳光穿过海面",Fx.Bubbles|Fx.Silk,"#77EEFF",62,48,79)
        };
        internal readonly string Name,Description,Color;
        internal readonly Fx Layers;
        internal readonly int Density,Speed,Opacity;
        SceneRecipe(string name,string description,Fx layers,string color,int density,int speed,int opacity){
            Name=name;Description=description;Layers=layers;Color=color;Density=density;Speed=speed;Opacity=opacity;
        }
        internal static int Selected(Prefs p){
            return Array.FindIndex(All,s=>((Fx)p.FxMask&Scenery)==s.Layers);
        }
        internal void Apply(Prefs p){
            p.FxMask=(p.FxMask&~(int)Scenery)|(int)Layers;
            p.ParticleColor=Color;p.Density=Density;p.Speed=Speed;p.FxOpacity=Opacity;
            foreach(Fx fx in Enum.GetValues(typeof(Fx)))if((Layers&fx)!=0&&p.Strength(fx)==0)p.Strengths[fx.ToString()]=70;
        }
        internal static void Restore(Prefs p,Prefs snapshot){
            p.FxMask=(p.FxMask&~(int)Scenery)|(snapshot.FxMask&(int)Scenery);
            p.ParticleColor=snapshot.ParticleColor;p.Density=snapshot.Density;p.Speed=snapshot.Speed;p.FxOpacity=snapshot.FxOpacity;
            foreach(Fx fx in Enum.GetValues(typeof(Fx)))if((Scenery&fx)!=0){
                string key=fx.ToString();int value;
                if(snapshot.Strengths.TryGetValue(key,out value))p.Strengths[key]=value;else p.Strengths.Remove(key);
            }
        }
    }

    sealed partial class Library {
        ScenePreview preview;
        int effectsTab;
        bool previewPaused;
        double stageTime=.6;
        readonly List<Prefs> sceneHistory=new List<Prefs>();
        TextBlock rateText,refreshBadge,effectStatus,performanceStatus;
        string rateDevice;
        static readonly string[] slices={"环境","天气与鼠标","界面"};
        static readonly Fx[] layers={Fx.Snow,Fx.Stars,Fx.Petals,Fx.Fireflies,Fx.Aurora,Fx.Particles,
            Fx.Rain,Fx.Bubbles,Fx.Silk,Fx.Trail,Fx.Ripple,Fx.Burst,Fx.Dock,Fx.Shine,Fx.Sky};
        static readonly string[] titles={"冬日飞雪","星海幻梦","樱花飘落","萤火森林","极光幻彩","光点粒子",
            "绵绵细雨","晶莹气泡","柔和流光","光粒拖尾","点击涟漪","星光绽放","启动栏弹性","悬浮高光","星空动效"};
        static readonly string[] symbols={"\uE9CA",UI.Star,"\uE8D9","\uE706","\uE790","\uE734",
            "\uE9C4","\uE91B","\uE9D9","\uE962","\uE91B","\uE735",UI.Apps,"\uE734","\uE706"};
        readonly DispatcherTimer fxSave=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(160)};
        bool fxQueued;
        void UpdateFx(bool rebuild){
            if(preview!=null)stageTime=preview.Field.FrameTime;
            if(rebuild){
                fxSave.Stop();hub.Save();UI.ApplyLook(P);
                if(hub.Air!=null)hub.Air.Configure();
                if(hub.Dock!=null)hub.Dock.RefreshShelf();
                Rebuild(true);
            }else{
                if(preview!=null)preview.Refresh();
                if(effectStatus!=null)effectStatus.Text=StateHint();
                if(!fxQueued){fxQueued=true;fxSave.Tick+=delegate{
                    fxSave.Stop();hub.Save();
                    if(hub.Air!=null)hub.Air.Update();
                };}
                fxSave.Stop();fxSave.Start();
            }
        }
        void ToggleEffect(Fx f){
            P.FxMask^=(int)f;UpdateFx(true);
            if(hub.Dock!=null&&f==Fx.Dock&&P.Has(f))hub.Dock.PreviewMotion();
        }
        void ToggleWorld(){
            P.EffectsEnabled=!P.EffectsEnabled;
            if(P.EffectsEnabled){
                if(((Fx)P.FxMask&Atmosphere.World)==0)P.FxMask|=(int)Fx.Stars;
                if(P.FxOpacity==0)P.FxOpacity=75;
            }
            UpdateFx(true);
        }
        void ChooseScene(int index){
            if(index<0){
                if(sceneHistory.Count==0)return;
                int last=sceneHistory.Count-1;
                SceneRecipe.Restore(P,sceneHistory[last]);sceneHistory.RemoveAt(last);
            }else{
                if(sceneHistory.Count>=12)sceneHistory.RemoveAt(0);
                sceneHistory.Add(new Prefs{Density=P.Density,Speed=P.Speed,FxOpacity=P.FxOpacity,FxMask=P.FxMask,
                    Strengths=new Dictionary<string,int>(P.Strengths),ParticleColor=P.ParticleColor});
                SceneRecipe.All[index].Apply(P);
            }
            UpdateFx(true);
        }
        string StateHint(){
            if(!SystemParameters.ClientAreaAnimation)return "Windows 动画已关闭";
            if(P.Quality==0||P.MotionLevel==2)return "已关闭动效";
            if(P.MotionLevel==1)return "轻柔模式";
            if(Motion.Suspended)return hub.Air!=null&&hub.Air.Budget.Label=="游戏保护"?"游戏保护 · 已暂停":"已暂停";
            if(!P.EffectsEnabled)return "仅预览";
            if(P.FxOpacity==0)return "不透明度为零";
            if(((Fx)P.FxMask&Atmosphere.World)==0)return "未选择桌面效果";
            if(Atmosphere.Powered(P)==0)return "图层强度为零";
            if(hub.Air!=null&&hub.Air.Budget.Frames==0&&hub.Air.Budget.Label=="最大化暂停")return "最大化暂停";
            if(hub.Air!=null&&hub.Air.Fallback)return "兼容渲染";
            return hub.Air!=null&&hub.Air.Budget.Label!=null?hub.Air.Budget.Label:"桌面已启用";
        }
        static Button Segment(string label,bool active,Action action,string glyph=null){
            var t=UI.T(label,13,active?UI.Blue:UI.Soft,active);
            var line=UI.Center(UI.Row(glyph==null?null:UI.Margin(UI.Glyph(glyph,14,active?UI.Blue:UI.Soft),0,0,7),t));
            var b=UI.Btn(line,action,label,active?"#284271":null);
            if(active){
                b.Background=UI.Paint(UI.Alpha(UI.Parse(UI.AccentHex),UI.IsLightPalette?31:64));
                b.BorderBrush=UI.Paint(UI.Alpha(UI.Parse(UI.AccentHex),UI.IsLightPalette?76:126));
            }
            b.Height=33;b.Padding=new Thickness(11,0,11,0);return b;
        }
        FrameworkElement Recipes(int selected){
            var row=new UniformGrid{Columns=6,Margin=new Thickness(-4,10,-4,12)};
            for(int n=0;n<SceneRecipe.All.Length;n++){
                int k=n;var s=SceneRecipe.All[n];bool on=n==selected;
                var inner=UI.Columns(47,-1);
                UI.Place(inner,new SceneArt(n,true){Height=41});
                UI.Place(inner,UI.Margin(UI.T(s.Name,13,on?UI.Blue:UI.Ink,true),9),1);
                var b=UI.Btn(inner,delegate{ChooseScene(k);},s.Description+"\n套用场景配色和参数，保留鼠标与界面效果","#192A44");
                b.Name="SceneChoice"+n;b.Padding=new Thickness(7,0,5,0);b.Height=57;
                b.BorderBrush=on?UI.Paint(UI.Parse(UI.AccentHex)):UI.B("#304260");
                if(on)b.BorderThickness=new Thickness(1.7);
                row.Children.Add(UI.Margin(b,4,0,4));
            }
            return row;
        }
        static FrameworkElement Adjust(string caption,int initial,int min,int max,Action<int> update,bool compact=false){
            var track=new Slider{Minimum=min,Maximum=max,TickFrequency=1,Value=initial,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
                Height=25,SmallChange=1,LargeChange=5,Cursor=System.Windows.Input.Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(track,caption);
            var label=UI.Num(initial+"%",12,UI.Blue,true);label.TextAlignment=TextAlignment.Right;
            track.ValueChanged+=delegate{int n=(int)Math.Round(track.Value);label.Text=n+"%";update(n);};
            var row=UI.Columns(compact?0:78,-1,44);
            if(!compact)UI.Place(row,UI.T(caption,12.5,UI.Ink,true));
            UI.Place(row,track,1);UI.Place(row,label,2);
            return row;
        }
        FrameworkElement LayerTile(int n){
            Fx fx=layers[n];bool on=P.Has(fx);string label=titles[n];
            var head=UI.Columns(23,-1,42);
            UI.Place(head,EffectGlyph(n,on?UI.Blue:UI.Mute));
            UI.Place(head,UI.Margin(UI.T(label,13,UI.Ink,true),6),1);
            var toggle=Switch(on,label,()=>ToggleEffect(fx));
            toggle.Name="Layer"+fx;
            toggle.LayoutTransform=new ScaleTransform(.82,.82);
            UI.Place(head,UI.End(toggle),2);
            var slider=Adjust(label+"强度",P.Strength(fx),0,100,v=>{P.Strengths[fx.ToString()]=v;UpdateFx(false);},true);
            slider.Opacity=on?1:.58;slider.Margin=new Thickness(0,1,0,0);
            var tile=UI.Box(UI.Col(head,slider),"#192A44",11,0);
            if(on){
                var tone=UI.Parse(UI.AccentHex);
                tile.Background=UI.Paint(UI.Alpha(tone,UI.IsLightPalette?25:52));
                tile.BorderBrush=UI.Paint(UI.Alpha(tone,104));tile.BorderThickness=new Thickness(1);
            }
            tile.Padding=new Thickness(10,6,10,3);tile.Height=58;
            tile.Margin=new Thickness(3,3,3,3);return tile;
        }
        FrameworkElement LayerEditor(){
            var tabs=UI.Row();
            for(int i=0;i<slices.Length;i++){
                int n=i;
                var b=Segment(slices[i],i==effectsTab,delegate{
                    effectsTab=n;if(preview!=null)stageTime=preview.Field.FrameTime;Rebuild(true);
                });
                b.Name="LayerTab"+n;tabs.Children.Add(UI.Margin(b,2,0,0,0));
            }
            var header=UI.Columns(0,-1);
            UI.Place(header,UI.T("效果图层",15,UI.White,true));UI.Place(header,UI.End(tabs),1);
            var tiles=new UniformGrid{Columns=2,Margin=new Thickness(-3,7,-3,-3)};
            int first=effectsTab*6;
            for(int n=first;n<Math.Min(first+6,layers.Length);n++)tiles.Children.Add(LayerTile(n));
            var body=UI.Col(header,tiles);
            if(effectsTab==2){
                var open=UI.LabelBtn(UI.Launch,"设置应用启动动画",delegate{OpenSettings(2);});
                body.Children.Add(UI.Margin(UI.Center(open),0,13));
            }
            return UI.Box(body,"#192A44",16,14,"#304260");
        }
        internal static string RateLabel(int quality,int hz){
            int target=RenderBudget.PreviewFps(quality,hz);
            if(target==0)return "已暂停";
            if(quality!=EffectField.HighRefresh)return "目标 "+target+" FPS";
            if(hz<=1)return "默认 "+target+" FPS";
            return hz>target?hz+" Hz  ·  "+target+" FPS":"跟随屏幕  ·  "+hz+" Hz";
        }
        void UpdateRate(bool force=true){
            if(rateText==null&&refreshBadge==null&&(skyBanner==null||!SkyLife.AnimatedTheme||P.Quality!=EffectField.HighRefresh))return;
            var screen=Displays.ScreenOf(this);
            if(!force&&screen.DeviceName==rateDevice)return;
            rateDevice=screen.DeviceName;
            int hz=Displays.RefreshRate(screen);
            if(skyBanner!=null)skyBanner.DisplayChanged(hz);
            if(refreshBadge!=null)refreshBadge.Text=Displays.RefreshLabel(hz);
            if(rateText==null)return;
            int quality=Motion.Full?P.Quality:0;
            rateText.Text=quality==0?"静态":Displays.RefreshLabel(hz);
            rateText.ToolTip=String.Join("\n",System.Windows.Forms.Screen.AllScreens.Select((s,i)=>{
                int refresh=Displays.RefreshRate(s);
                return "显示器 "+(i+1)+"    "+s.Bounds.Width+" × "+s.Bounds.Height+"    "+Displays.RefreshLabel(refresh)+
                    (quality==0?"":"    目标 "+EffectField.Fps(quality,refresh)+" FPS");
            }));
            if(preview!=null)preview.DisplayChanged(hz);
        }
        static readonly string[] performanceLabels={"智能","画质优先","节能"};
        internal void RefreshPerformanceStatus(){
            if(performanceStatus==null||page!="特效中心")return;
            if(effectStatus!=null)effectStatus.Text=StateHint();
            int mode=PerformancePolicy.Normalize(P.PerformanceMode);
            var budget=hub.Air==null?PerformancePolicy.Select(mode,false,false,0):hub.Air.Budget;
            string status=budget.Label??"待采样";
            performanceStatus.Text=Motion.Suspended?"当前："+StateHint():!P.EffectsEnabled?"后台上限 "+PerformancePolicy.Select(mode,false,false,0).Frames+" FPS · 不影响预览":
                "当前："+status+" · "+budget.Frames+" FPS 上限";
        }
        FrameworkElement Performance(){
            var motion=SmallLink("全局动画",()=>OpenSettings(2));
            motion.Name="OpenGlobalMotion";
            var top=UI.Columns(0,-1,0);UI.Place(top,UI.T("性能与色彩",15,UI.White,true));UI.Place(top,motion,2);
            rateText=UI.T("",12.5,UI.Blue,true);rateText.Name="DisplayTiming";
            UI.Place(top,UI.Center(rateText),1);
            var colors=ColorOptions(P.ParticleColor,new[]{"#98DFFF","#86FFE1","#FFB4D4","#ABBCFF","#FFD18E"},delegate(string c){P.ParticleColor=c;UpdateFx(true);});
            var palette=UI.Columns(45,-1);
            UI.Place(palette,UI.T("色彩",12.5,UI.Ink,true));UI.Place(palette,UI.End(colors),1);
            var modes=new UniformGrid{Columns=3};
            for(int n=0;n<performanceLabels.Length;n++){
                int chosen=n;
                var option=Segment(performanceLabels[n],P.PerformanceMode==n,delegate{P.PerformanceMode=chosen;UpdateFx(true);});
                option.Name="PerformanceMode"+n;option.Padding=new Thickness(4,0,4,0);option.Margin=new Thickness(2,0,2,0);
                option.ToolTip=n==0?"活跃桌面原刷新率 · 后台 15 FPS · 无输入 45 秒降载 · 游戏保护":
                    n==1?"普通窗口和桌面均保持屏幕原刷新率；最大化遮挡或全屏时暂停桌面特效":"优先省资源，前台最多 60 FPS，后台 6 FPS，长时间闲置 4 FPS";
                modes.Children.Add(option);
            }
            performanceStatus=UI.T("",11.5,UI.Soft);performanceStatus.Name="PerformanceStatus";
            RefreshPerformanceStatus();
            var timing=UI.Box(modes,null,11,3);timing.Background=UI.Paint(UI.Alpha(UI.Parse(UI.AccentHex),UI.IsLightPalette?18:38));timing.ToolTip=performanceStatus;
            var panel=UI.Col(top,UI.Margin(timing,0,10,0,14),
                Adjust("粒子密度",P.Density,1,100,v=>{P.Density=v;UpdateFx(false);}),
                UI.Margin(Adjust("移动速度",P.Speed,1,100,v=>{P.Speed=v;UpdateFx(false);}),0,10,0,10),
                Adjust("不透明度",P.FxOpacity,0,100,v=>{P.FxOpacity=v;UpdateFx(false);}),
                UI.Margin(palette,0,12));
            return UI.Box(panel,"#192A44",16,16,"#304260");
        }
        void Effects(){
            var top=UI.Columns(0,-1,0);
            UI.Place(top,UI.T("特效中心",24.5,UI.White,true));
            var state=UI.Tag(StateHint(),UI.Blue);
            effectStatus=state.Child as TextBlock;
            UI.Place(top,UI.Margin(state,14),1).HorizontalAlignment=HorizontalAlignment.Left;
            var undo=sceneHistory.Count==0?null:SmallLink("撤销场景",()=>ChooseScene(-1),UI.Back);
            if(undo!=null)undo.Name="UndoScene";
            var apply=Switch(P.EffectsEnabled,"应用到桌面",ToggleWorld);apply.Name="DesktopEffects";
            UI.Place(top,UI.Row(undo,UI.Margin(UI.T("应用到桌面",13,UI.Ink,true),18,0,11),apply),2);
            content.Children.Add(UI.Margin(top,0,2,0,13));
            int selected=SceneRecipe.Selected(P);
            int art=selected>=0?selected:P.Has(Fx.Rain)?4:P.Has(Fx.Bubbles)?5:P.Has(Fx.Petals)?2:P.Has(Fx.Snow)?1:P.Has(Fx.Fireflies)?3:0;
            var recipe=SceneRecipe.All[art];
            preview=new ScenePreview(P,art,selected<0?"自定义组合":recipe.Name,
                selected<0?"图层可自由叠加，鼠标移入画面试试":recipe.Description,previewPaused,value=>previewPaused=value);
            preview.Field.Still(stageTime);
            content.Children.Add(preview);
            content.Children.Add(Recipes(selected));
            var editor=UI.Columns(-1,12,341);
            UI.Place(editor,LayerEditor());UI.Place(editor,Performance(),2);
            content.Children.Add(editor);UpdateRate();
            string note=effectsTab==2?"界面图层直接作用于启动栏和应用库。进入设置可预览启动动画。":
                effectsTab==1?"在预览区移动或单击鼠标体验交互。桌面只响应壁纸区域内的操作。":
                "预览背景不会替换壁纸。可叠加多个图层，独立调整每层强度。全屏、锁屏或系统节电时暂停。";
            content.Children.Add(UI.Margin(UI.T(note,12,UI.Soft),2,10,0,3));
        }
        static FrameworkElement EffectGlyph(int n,string color){
            string[] paths={
                "M 12,2 V 22 M 3.35,7 L 20.65,17 M 20.65,7 L 3.35,17 M 9,4 L 12,7 L 15,4 M 9,20 L 12,17 L 15,20 M 3.5,10.5 L 7.5,9.5 L 6.5,5.5 M 17.5,18.5 L 16.5,14.5 L 20.5,13.5 M 3.5,13.5 L 7.5,14.5 L 6.5,18.5 M 17.5,5.5 L 16.5,9.5 L 20.5,10.5",
                "M 10,3 Q 10.7,10.4 18,12 Q 10.8,13.6 10,21 Q 9,13.5 2.2,12 Q 9.1,10.4 10,3 Z M 18,2 V 8 M 15,5 H 21",
                "M 12,11 C 2,1 14,-1 15,4 Q 16,6 13,11 C 21,0 27,14 15,13 C 27,16 15,27 12,15 C 10,27 -2,18 9,13 C -4,15 3,1 11,11 Z M 12,12 L 12,13",
                "M 5,12 Q 10,13 13,19 Q 5,24 5,12 Z M 7,10 Q 11,6 15,10 Q 18,14 14,17 M 12,8 C 11,-1 6,2 7,9 M 16,12 C 27,13 21,21 15,16 M 19,2 V 8 M 16,5 H 22",
                "M 2,14 Q 5,2 11,11 T 22,6 M 2,19 Q 6,8 11,16 T 22,11 M 3,7 Q 6,1 10,5",
                "M 7,4 A 3,3 0 1 0 7.01,4 M 17,10 A 4.5,4.5 0 1 0 17.01,10 M 5,16 A 2,2 0 1 0 5.01,16 M 18,3 V 6 M 16.5,4.5 H 19.5",
                "M 6,14 C 0,14 0,6 6,6 Q 10,-1 15,6 C 23,4 26,14 18,14 Z M 8,17 L 6,21 M 13,17 L 11,22 M 18,17 L 16,21",
                "M 9,7 A 7,7 0 1 0 9.01,7 M 5,13 Q 6,10 9,10 M 17,2 A 4,4 0 1 0 17.01,2 M 19,16 A 2,2 0 1 0 19.01,16",
                "M 2,9 C 5,2 10,17 14,9 S 22,9 22,9 M 2,15 C 5,8 10,23 14,15 S 22,15 22,15",
                "M 2,19 Q 6,5 12,6 M 5,22 Q 10,11 14,11 M 16,2 Q 17,6 21,7 Q 17,8 16,13 Q 15,8 11,7 Q 15,6 16,2 Z",
                "M 12,2 C 11,4 7,8 7,11 A 5,5 0 0 0 17,11 C 17,8 13,4 12,2 Z M 5,14 C -3,17 4,22 12,22 C 20,22 27,17 19,14 M 7,17 Q 12,20 17,17",
                "M 12,1 L 14,9 22,12 14,14 12,22 9,14 2,12 9,9 Z M 19,2 L 19,7 M 16.5,4.5 H 21.5 M 5,17 L 5,21 M 3,19 H 7"
            };
            if(n>=paths.Length)return UI.Glyph(symbols[n],17,color);
            var path=new System.Windows.Shapes.Path{Width=19,Height=19,Stretch=Stretch.Uniform,Data=Geometry.Parse(paths[n]),
                Stroke=UI.B(color),StrokeThickness=1.45,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            return UI.Center(path);
        }
        public void RefreshPreviewDisplay(){UpdateRate();if(refreshIslandScale!=null)refreshIslandScale();}
        public void PowerChanged(){
            if(preview!=null)preview.Refresh();
            if(!IsVisible||ClosingNow)return;
            if(page=="首页"||page=="游戏库"||page=="特效中心")Rebuild(true);
            else ShowStatus(hub.Sync!=null&&hub.Sync.Busy);
        }
    }
}
