using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Xingyu {
    partial class Library {
        internal void TabForTest(int tab){OpenSettings(tab);}
        internal void DockPageForTest(int tab){pinsTab=tab;Navigate("启动栏");}
        internal void RecipeForTest(int id){ChooseScene(id);}
        internal double Overflow{get{return scroller.ScrollableHeight;}}
    }
    partial class Preview {
        static void ClockProbe(){
            foreach(int hz in new[]{144,240}){
                var timer=new FramePacer();int delivered=0;double elapsed=0;
                var times=new System.Collections.Generic.List<double>();
                timer.Tick+=delegate(double delta){elapsed+=delta;delivered++;times.Add(delta*1000);};
                try{
                    timer.Start(hz,true);
                    Pump(3250);
                    timer.Stop();
                    times.Sort();
                    Console.WriteLine("UI timer only requested={0} callbacks={1} measured={2:0.00}/s median={3:0.00}ms p95={4:0.00}ms",
                        hz,delivered,delivered/elapsed,times[times.Count/2],times[times.Count*95/100]);
                    Check(delivered>hz*2.5&&delivered<hz*3.8&&elapsed>2.8&&elapsed<4,"bounded "+hz+" Hz dispatch without a redraw backlog");
                }finally{timer.Stop();}
            }
        }
        static void RendererChecks(){
            const int high=EffectField.HighRefresh;
            foreach(int hz in new[]{60,75,90,100,120,144,165,180,200,239,240,360}){
                int target=Math.Min(hz,240);
                Check(RenderBudget.Fps(high,hz,true,3840L*2160)==target&&
                    RenderBudget.Fps(high,hz,false,1920L*1080)==30&&RenderBudget.PreviewFps(high,hz)==target,
                    "high-refresh display policy at "+hz+" Hz");
            }
            Check(RenderBudget.Fps(high,0,true,0)==60&&RenderBudget.Fps(high,1,true,0)==60&&RenderBudget.Fps(0,144,true,0)==0,
                "missing display timing and animation-off fallback");
            Check(Displays.RefreshLabel(360)=="360 Hz"&&Library.RateLabel(high,360)=="360 Hz  ·  240 FPS"&&
                Library.RateLabel(high,0)=="默认 60 FPS"&&Displays.RefreshLabel(1)=="刷新率未知",
                "show actual monitor timing separately from capped or unknown targets");
            var silent=new Prefs{Quality=high,FxMask=(int)(Fx.Bubbles|Fx.Trail|Fx.Dock),EffectsEnabled=true};
            silent.Strengths["Bubbles"]=silent.Strengths["Trail"]=0;
            Check(!Atmosphere.Allowed(silent,false,false,true)&&!new SceneOptions(silent).Interactive,
                "zero intensity sleeps without sampling mouse or changing layer switches");
            silent.Strengths["Trail"]=80;
            Check(Atmosphere.Powered(silent)==Fx.Trail&&Atmosphere.Allowed(silent,false,false,true)&&new SceneOptions(silent).Interactive,
                "mouse-only scene wakes on positive intensity");
            var paused=new ScenePreview(silent,still:true);
            paused.Field.PreviewInput(new Point(10,22),true);
            Check(paused.Field.LiveSparks==0,"paused preview cannot queue invisible pointer bursts");
            Check(RenderBudget.Scale(1920L*1080,240)==1&&RenderBudget.Scale(3840L*2160,240)<.6&&RenderBudget.Scale(7680L*4320,240)>=.33,
                "retain full 1080p at 240 Hz, bound 4K and 8K fill cost");
            var ramp=new RefreshGovernor();
            ramp.Reset(240);ramp.Sample(58,.82);ramp.Sample(240,.03);
            Check(ramp.Target==240&&ramp.Density==100,"a single stutter does not oscillate quality");
            for(int i=0;i<2;i++)ramp.Sample(125,.9);
            Check(ramp.Density<100&&ramp.Target==240,"reduce particles before reducing refresh");
            for(int i=0;i<2;i++)ramp.Sample(127,.82);
            Check(ramp.Target==120,"persistent pressure selects a clean refresh divisor");
            for(int i=0;i<12;i++)ramp.Sample(ramp.Target,.2);
            Check(ramp.Target==240&&ramp.Density==100,"stable workload restores the full frame target");
            ramp.Reset(144);Check(ramp.Target==144&&ramp.Density==100,"new screen does not inherit previous pressure");
            var p=new Prefs{Density=100,Quality=high,FxMask=(int)Atmosphere.World,EffectsEnabled=true};
            var options=new SceneOptions(p);
            p.FxMask=0;
            Check(options.Power(Fx.Snow)>0&&options.Interactive,"render snapshots do not read mutable UI preferences");
            var a=new SceneBatch(1920,1080,0);
            var b=new SceneBatch(1920,1080,0);
            a.Configure(options,100);b.Configure(options,100);
            for(int j=0;j<144;j++)a.Advance(1d/144);
            for(int j=0;j<240;j++)b.Advance(1d/240);
            Check(Math.Abs(a.Time-b.Time)<1e-9&&a.Values.SequenceEqual(b.Values),"144 and 240 Hz simulations agree on positions and speed");
            Check(a.BaseCount>600&&SceneBatch.FloatCount==2560&&a.Values.All(v=>!Single.IsNaN(v)&&!Single.IsInfinity(v)),
                "shader constants, seeds and instance counts remain bounded");
            int full=a.BaseCount;
            a.Configure(options,42);
            Check(a.BaseCount<full&&a.Density==42&&p.Density==100,"temporary overload cannot rewrite user density");
            p.FxMask=(int)Atmosphere.Interactive;
            a.Configure(new SceneOptions(p),100);
            Check(a.Advance(.01)==0,"pointer-only GPU scene has no continuous background work");
            a.Point(100,100,false);a.Point(115,100,true);
            Check(a.Advance(.01)>=10,"desktop click creates visible bounded sparks");
            for(int i=0;i<500;i++)a.Point(i,i*.55,i%2==1);
            Check(a.Advance(.01)<=100,"pointer stress respects the GPU constant-buffer size");
            for(int i=0;i<21;i++)a.Advance(.13);
            Check(a.Advance(.01)==0,"GPU pointer scene clears and returns to idle");
            foreach(Fx kind in Enum.GetValues(typeof(Fx))){
                if((kind&SceneRecipe.Scenery)==0)continue;
                var pref=new Prefs{FxMask=(int)kind,Density=92};
                var frame=new SceneBatch(3840,2160,2);
                frame.Configure(new SceneOptions(pref),100);
                int shown=frame.Advance(.01);
                pref.Strengths[kind.ToString()]=0;
                frame.Configure(new SceneOptions(pref),100);
                Check(shown>0&&frame.Advance(.01)==0,"GPU layer intensity and zero strength "+kind);
            }
            Check(GpuCanvas.ShaderBytes>0,"embedded vertex and pixel shaders compile on this Windows host");
            var previous=UI.Look;
            try{
                var bins=Enumerable.Repeat(.76,48).ToArray();
                using(var fast=new AudioStrip())using(var normal=new AudioStrip()){
                    fast.Configure(0,100,true);normal.Configure(0,100,true);
                    for(int i=0;i<240;i++)fast.ShowLevels(bins,false,1d/240);
                    for(int i=0;i<30;i++)normal.ShowLevels(bins,false,1d/30);
                    Check(Math.Abs(fast.CurrentAt(1)-normal.CurrentAt(1))<1e-6&&fast.PalettePhase==normal.PalettePhase,
                        "spectrum envelope and color speed are refresh independent");
                    var quiet=Enumerable.Repeat(.08,48).ToArray();
                    var none=new double[0];
                    for(int i=0;i<240;i++)fast.ShowLevels(none,false,1d/240);
                    for(int i=0;i<90;i++)fast.ShowLevels(quiet,false,1d/240);
                    Check(fast.CurrentAt(1)>.04,"a quiet frequency can rise above the visibility threshold at 240 Hz");
                }
            }finally{UI.ApplyLook(previous);}
        }
        static void GalleryChecks(){
            using(var picker=new LaunchCue()){
                int last=picker.Choose(0);
                for(int round=0;round<6;round++){
                    var played=Enumerable.Range(0,6).Select(i=>picker.Choose(3)).ToArray();
                    Check(played.Distinct().Count()==6&&!played.Contains(3)&&played[0]!=last,"launch shuffle without a repeat at boundary "+round);
                    last=played[5];
                }
            }
            var old=Files.Validate(Json.Read<Prefs>("{\"Schema\":3,\"Quality\":4,\"AppLaunchStyle\":3,\"Pins\":[\"a\"]}"));
            Check(old.AppLaunchScale==100&&old.AppLaunchStyle==3&&old.Pins[0]=="a","1.2.3 profile keeps shuffle and default 100% launch scale");
            foreach(int scale in new[]{80,100,150}){
                var bounds=new System.Drawing.Rectangle(-3840,-120,3840,2160);
                foreach(double dpi in new[]{1,1.25,1.5,2,3,4}){
                    var upper=LaunchCueWindow.Place(bounds,new System.Drawing.Point(-3800,-96),dpi,scale);
                    var lower=LaunchCueWindow.Place(bounds,new System.Drawing.Point(-4,2038),dpi,scale);
                    Check(bounds.Contains(upper)&&bounds.Contains(lower)&&upper.Width==lower.Width&&upper.Height==upper.Width,
                        "launch size "+scale+" stays in negative-coordinate work area at scale "+dpi);
                }
            }
            var p=new Prefs{Quality=4,FxMask=(int)(Fx.Dock|Fx.Ripple|Fx.Bubbles),Density=89,Speed=41,ParticleColor="#FF4466",FxOpacity=91};
            p.Strengths["Snow"]=0;
            var original=p.Clone();
            foreach(var scene in SceneRecipe.All){
                scene.Apply(p);
                Check(SceneRecipe.All[SceneRecipe.Selected(p)]==scene&&p.Has(Fx.Dock)&&p.Has(Fx.Ripple)&&!p.EffectsEnabled&&p.Quality==4,
                    "preset preserves interface, interaction and desktop opt-in "+scene.Name);
            }
            p.FxMask|=(int)Fx.Shine;SceneRecipe.Restore(p,original);
            Check(p.Has(Fx.Shine)&&p.Has(Fx.Bubbles)&&p.Strength(Fx.Snow)==0&&p.Density==89&&p.Speed==41&&p.FxOpacity==91&&p.ParticleColor=="#FF4466",
                "scene undo restores parameters and zero-strength overrides, leaving unrelated changes intact");
        }
        static void StudioChecks(){
            RendererChecks();GalleryChecks();
            using(var h=new Hub(true){DesktopHidden=true,Hotkey="Ctrl + Alt + 空格",Ready=true}){
                Populate(h);h.P.Quality=4;h.P.IslandEnabled=true;
                var w=new Library(h);h.Window=w;
                var root=(FrameworkElement)w.Content;w.Content=null;
                Action layout=delegate{
                    root.Measure(new Size(w.Width,w.Height));root.Arrange(new Rect(0,0,w.Width,w.Height));root.UpdateLayout();
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                    root.UpdateLayout();
                };
                Action<string> click=delegate(string name){
                    var button=LogicalTreeHelper.FindLogicalNode(root,name) as Button;
                    if(button==null||!button.IsEnabled)throw new InvalidOperationException("Missing studio action "+name);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
                };
                for(int i=0;i<UI.Themes.Length;i++){
                    h.P.Theme=i;UI.ApplyLook(h.P);
                    int theme=i;
                    w.TabForTest(0);layout();
                    for(int tab=0;tab<6;tab++){
                        click("SettingTab"+tab);
                        Check(w.Fits&&root.ActualWidth>0&&h.P.Theme==theme,"single-screen settings page "+tab+" on theme "+theme);
                    }
                    click("OpenAppearanceBackup");
                    Check(w.Fits,"appearance migration subpage fits theme "+theme);
                    foreach(string name in new[]{"ExportAppearance","ImportAppearance","UndoAppearance"}){
                        var action=LogicalTreeHelper.FindLogicalNode(root,name) as Button;
                        Check(action!=null&&action.ActualWidth>0&&!action.IsEnabled,"safe demo appearance migration action "+name+" theme "+theme);
                    }
                    click("CloseAppearanceBackup");
                    w.TabForTest(3);layout();click("IslandModulePage");
                    var original=IslandModules.Parts(h.P);
                    var options=new[]{"Cpu","Ram","Gpu","Temperature","Network","Battery"};
                    foreach(var id in options)click("IslandModule"+id);
                    Check(w.Fits&&IslandModules.Parts(h.P.Clone())==(original^(IslandParts.All^IslandParts.Media)),
                        "six module switches change only their own settings, theme "+i);
                    foreach(var id in options)click("IslandModule"+id);
                    click("IslandModulePage");
                    Check(w.Fits&&IslandModules.Parts(h.P)==original&&LogicalTreeHelper.FindLogicalNode(root,"IslandScaleSlider")!=null,
                        "module settings restore and return to basic island settings, theme "+i);
                    w.Navigate("特效中心");layout();
                    for(int tab=0;tab<3;tab++){
                        click("LayerTab"+tab);
                        var timing=LogicalTreeHelper.FindLogicalNode(root,"DisplayTiming") as TextBlock;
                        Check(LogicalTreeHelper.FindLogicalNode(root,"PerformanceMode0")!=null&&LogicalTreeHelper.FindLogicalNode(root,"PerformanceMode1")!=null&&LogicalTreeHelper.FindLogicalNode(root,"PerformanceMode2")!=null,"three optional smart performance controls available on theme "+theme);
                        Check(w.Fits&&timing!=null&&timing.Text.Length!=0&&timing.ActualWidth>0&&
                            LogicalTreeHelper.FindLogicalNode(root,"OpenGlobalMotion")!=null&&
                            Enumerable.Range(0,5).All(n=>LogicalTreeHelper.FindLogicalNode(root,"FrameGrade"+n)==null),
                            "automatic timing replaces the five grades and fits editor "+tab+" on theme "+theme);
                    }
                    w.Navigate("启动栏");layout();
                    for(int tab=0;tab<3;tab++){
                        click("DockTab"+tab);
                        Check(w.Fits,"dock settings page "+tab+" fits theme "+theme);
                    }
                }
                w.DockPageForTest(1);layout();
                bool enabled=h.P.AudioBars;
                click("AudioStyle2");Check(h.P.AudioStyle==2&&h.P.AudioBars==enabled,"audio samples select a style without changing audio capture preferences");
                w.Navigate("特效中心");layout();
                int priorDensity=h.P.Density,priorQuality=h.P.Quality,priorMotion=h.P.MotionLevel;
                foreach(int mode in new[]{2,1,0}){
                    click("PerformanceMode"+mode);
                    Check(h.P.PerformanceMode==mode&&h.P.Clone().PerformanceMode==mode&&h.P.Density==priorDensity&&h.P.Quality==priorQuality&&h.P.MotionLevel==priorMotion&&w.Fits,"performance selection preserves existing preferences "+mode);
                }
                int originalMask=h.P.FxMask;
                click("SceneChoice1");click("SceneChoice4");
                Check(h.P.Has(Fx.Rain)&&!h.P.Has(Fx.Snow)&&!h.P.EffectsEnabled,"gallery edits never opt into the desktop");
                click("UndoScene");Check(h.P.Has(Fx.Snow),"first undo returns to previous scene");
                click("UndoScene");Check(h.P.FxMask==originalMask,"second undo restores initial profile");
                click("LayerTab1");click("LayerBubbles");
                Check(h.P.Has(Fx.Bubbles)&&h.P.Clone().Has(Fx.Bubbles),"bubble layer works through the visible switch");
                click("DesktopEffects");Check(h.P.EffectsEnabled&&h.P.Quality==4,"explicit apply to desktop keeps high refresh");
                click("OpenGlobalMotion");click("GlobalMotion2");
                Check(!Motion.Enabled&&h.P.Has(Fx.Bubbles)&&h.P.MotionLevel==2&&h.P.EffectsEnabled,"global off retains scene configuration");
                click("OpenEffects");click("DesktopEffects");click("DesktopEffects");
                Check(!Motion.Enabled&&h.P.MotionLevel==2&&h.P.EffectsEnabled&&!Atmosphere.Allowed(h.P,false,false,true),
                    "re-applying desktop effects cannot override global off");
                click("OpenGlobalMotion");click("GlobalMotion1");click("OpenEffects");
                Check(!Motion.Full&&h.P.MotionLevel==1&&!Atmosphere.Allowed(h.P,false,false,true),
                    "global gentle animation retains high refresh without a running scene");
                click("DesktopEffects");click("DesktopEffects");
                Check(h.P.MotionLevel==1&&h.P.Quality==4,"desktop toggle preserves reduced motion");
                click("OpenGlobalMotion");click("GlobalMotion0");click("OpenEffects");click("DesktopEffects");
                Check(!h.P.EffectsEnabled&&h.P.Quality==4&&w.Fits,"stop desktop while retaining high refresh interactions");
                h.P.Quality=0;Files.Validate(h.P);UI.ApplyLook(h.P);
                w.TabForTest(1);layout();click("ThemeChoice1");
                Check(h.P.Theme==1&&h.P.MotionLevel==2&&!Motion.Enabled,"change themes without re-enabling a legacy off setting");
                foreach(int t in new[]{8,9}){
                    click("ThemeChoice"+t);
                    Check(h.P.Theme==t&&UI.IsLightPalette&&w.Fits&&!Motion.Enabled,
                        "illustrated light theme "+t+" is selectable without overriding motion off");
                }
                click("SettingTab2");click("GlobalMotion0");
                Check(h.P.Quality==4&&h.P.MotionLevel==0&&h.P.Has(Fx.Bubbles)&&!h.P.EffectsEnabled,
                    "full animation explicitly restores automatic high refresh and retains layers");
                w.TabForTest(2);layout();
                foreach(int style in LaunchCue.Choices){
                    click("LaunchChoice"+style);
                    Check(h.P.AppLaunchStyle==style&&Files.Validate(h.P.Clone()).AppLaunchStyle==style&&w.Fits,"select, persist and lay out launch style "+style);
                }
                click("LaunchShuffle");Check(h.P.AppLaunchStyle==3,"shuffle button preserves stable settings value");
                click("LaunchShuffle");Check(h.P.AppLaunchStyle==6,"shuffle off returns to last selected style");
                click("AppLaunchToggle");Check(!h.P.AppLaunchAnimation,"gallery can disable launch animations independently");
                foreach(double dpi in new[]{1.25,1.5,1.75,2,2.5,3,4}){
                    VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
                    bool fits=true;
                    foreach(int n in new[]{0,1,2,3,4,5}){w.TabForTest(n);layout();fits&=w.Fits;}
                    w.Navigate("特效中心");layout();fits&=w.Fits;
                    for(int n=0;n<3;n++){w.DockPageForTest(n);layout();fits&=w.Fits;}
                    Check(fits,"studio and all settings pages fit at "+(dpi*100)+"% DPI");
                }
                w.EndTest();
            }
        }
        static void StudioPreview(){
            render=true;Directory.CreateDirectory(target);
            using(var h=new Hub(true){DesktopHidden=true,Hotkey="Ctrl + Alt + 空格",Ready=true}){
                Populate(h);h.P.Quality=4;h.P.IslandEnabled=true;h.P.MotionLevel=0;
                var w=new Library(h);h.Window=w;
                var root=(FrameworkElement)w.Content;w.Content=null;
                Action<string> draw=delegate(string name){
                    w.ExampleClock();Save(Paint(root,w.Width,w.Height),name);
                    Console.WriteLine(name+" scroll="+w.Overflow);
                };
                foreach(int theme in new[]{3,2,5,1,8,9}){
                    h.P.Theme=theme;UI.ApplyLook(h.P);w.Navigate("特效中心");w.ShowGroup(0);
                    w.RecipeForTest(theme==2?1:theme==5||theme==1?2:0);draw("studio-"+theme);
                    if(theme==3){
                        w.ShowGroup(1);w.RecipeForTest(4);draw("studio-weather");
                        w.ShowGroup(2);w.RecipeForTest(5);draw("studio-interface");
                    }
                    for(int t=0;t<6;t++){w.TabForTest(t);draw("settings-"+theme+"-"+t);}
                    w.TabForTest(3);
                    ((Button)LogicalTreeHelper.FindLogicalNode(root,"IslandModulePage")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    draw("island-modules-"+theme);
                    ((Button)LogicalTreeHelper.FindLogicalNode(root,"IslandModulePage")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(theme==3)for(int t=0;t<3;t++){w.DockPageForTest(t);draw("dock-settings-"+t);}
                }
                w.EndTest();
            }
        }
    }
}
