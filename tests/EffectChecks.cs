using System;
using System.Windows;

namespace Xingyu {
    sealed partial class EffectField {
        internal double SimulationTime {get{return time;}}
    }
    partial class Preview {
        static int SimulateFrames(int source,int target){
            var cadence=new FrameCadence(target);
            int count=0;
            for(int n=1;n<=source*2;n++){
                double seconds=n/(double)source;
                if(cadence.Advance(seconds)>0)count++;
                if(cadence.Advance(seconds)>0)throw new InvalidOperationException("Duplicate render callback");
            }
            return count;
        }
        static void PerformanceChecks(){
            var smart=PerformancePolicy.Select(0,true,false,0);
            Check(smart.Frames==240&&smart.Density==100&&smart.Label=="桌面高刷","smart active desktop retains native 144/240 Hz");
            Check(PerformancePolicy.Select(0,false,false,999999).Frames==15&&PerformancePolicy.Select(0,false,false,0).Density==35,"smart foreground app caps overlay at 15 FPS");
            Check(PerformancePolicy.Select(0,true,false,44999).Frames==240&&PerformancePolicy.Select(0,true,false,45000).Frames==24&&PerformancePolicy.Select(0,true,false,299999).Frames==24&&PerformancePolicy.Select(0,true,false,300000).Frames==8,"idle thresholds are exact and reversible");
            Check(PerformancePolicy.Select(0,true,false,0).Frames==240&&PerformancePolicy.Select(0,false,true,0).Frames==0,"input restores high refresh; game protection pauses");
            Check(PerformancePolicy.Select(1,true,false,999999).Frames==240&&PerformancePolicy.Select(1,false,true,0).Frames==240&&PerformancePolicy.Select(1,false,false,0).Density==100,"visual priority keeps native refresh and full budget in ordinary foreground apps");
            Check(PerformancePolicy.FullQuality(1,false)&&PerformancePolicy.FullQuality(0,true)&&!PerformancePolicy.FullQuality(0,false)&&!PerformancePolicy.FullQuality(2,false),"foreground focus cannot impose renderer background cap in visual mode");
            foreach(int hz in new[]{60,144,240})
                Check(RenderBudget.Fps(EffectField.HighRefresh,hz,PerformancePolicy.FullQuality(1,false),1920L*1080)==hz,"visual ordinary focused window follows native "+hz+" Hz");
            var left=new System.Drawing.Rectangle(-1920,0,1920,1040);var right=new System.Drawing.Rectangle(0,0,2560,1400);
            var max=new System.Drawing.Rectangle(-1928,-8,1936,1056);
            Check(Displays.CoversWorkArea(left,new[]{max})&&!Displays.CoversWorkArea(right,new[]{max}),"maximize suspends only the covered display");
            Check(!Displays.CoversWorkArea(left,new[]{new System.Drawing.Rectangle(-1850,80,900,700)})&&!Displays.CoversWorkArea(right,new System.Drawing.Rectangle[0]),"ordinary window and empty desktop remain renderable");
            Check(Displays.CoversWorkArea(left,new[]{max,right})&&Displays.CoversWorkArea(right,new[]{max,right}),"two covered monitors suspend both effects");
            Check(PerformancePolicy.Select(2,true,false,0).Frames==60&&PerformancePolicy.Select(2,false,false,0).Frames==6&&PerformancePolicy.Select(2,true,false,45000).Frames==12&&PerformancePolicy.Select(2,true,false,300000).Frames==4,"eco reserves lower budgets in all states");
            Check(PerformancePolicy.IdleAge(5,UInt32.MaxValue-4)==10&&PerformancePolicy.IdleAge(100,90)==10,"input tick wrap computes safe relative elapsed time");
            var grace=new GameGrace();
            Check(!grace.Active(0,false,0)&&grace.Active(0,true,1)&&grace.Active(0,false,1.9)&&!grace.Active(0,false,2.3),"game exit grace prevents rapid Alt+Tab thrash");
            Check(grace.Active(0,true,3)&&!grace.Active(1,true,3.1)&&!grace.Active(0,false,3.2),"visual priority override clears game grace");
            var old=Json.Read<Prefs>("{\"Schema\":3,\"Density\":78,\"Quality\":4,\"MotionLevel\":1,\"Theme\":8,\"IslandEnabled\":true}");
            Check(old.PerformanceMode==0&&old.Density==78&&old.Quality==4&&old.MotionLevel==1,"old profile gets smart mode without altering saved motion or density");
            foreach(int mode in new[]{0,1,2,-1,99}){
                old.PerformanceMode=mode;var cloned=Files.Validate(old.Clone());
                Check(cloned.PerformanceMode==PerformancePolicy.Normalize(mode)&&cloned.Density==78&&cloned.Quality==4&&cloned.MotionLevel==1&&cloned.Theme==8&&cloned.IslandEnabled,"only performance mode is normalized "+mode);
            }
            var data=new Snapshot();
            var p=new Prefs();
            data.GameRoots.Add(@"D:\Games");
            data.Entries.Add(new Entry{Id="g",Category=Groups.Game,Folder=@"D:\Games\Title",Exe=@"D:\Games\Title\Game.exe"});
            data.Entries.Add(new Entry{Id="t",Category=Groups.Play,Folder=@"D:\Games\Title",Exe=@"D:\Games\Title\Launcher.exe"});
            data.Entries.Add(new Entry{Id="broad",Category=Groups.Game,Folder=@"D:\Games"});
            Check(ForegroundPerformance.IsGamePath(@"d:\games\title\GAME.EXE",data,p)&&ForegroundPerformance.IsGamePath(@"D:\Games\Title\bin\Game-Win64.exe",data,p),"windowed game matches exact executable and game folder");
            Check(!ForegroundPerformance.IsGamePath(@"D:\Games\Title\Launcher.exe",data,p)&&!ForegroundPerformance.IsGamePath(@"D:\Games\TitleOther\app.exe",data,p)&&!ForegroundPerformance.IsGamePath(@"D:\Games\unrelated.exe",data,p),"launcher, prefix collisions and broad library roots do not trigger protection");
            Check(!ForegroundPerformance.IsGamePath("",data,p)&&!ForegroundPerformance.IsGamePath("Game.exe",data,p)&&!ForegroundPerformance.IsGamePath(@"D:\Games\Title\setup.msi",data,p),"unavailable or invalid path safely degrades to ordinary foreground");
            var batch=new SceneBatch(1920,1080,1);
            p.Density=80;p.FxMask=(int)Fx.Stars;
            batch.Configure(new SceneOptions(p),35);
            Check(batch.Density==35&&p.Density==80,"GPU runtime budget reduces density without rewriting prefs");
            batch.Configure(new SceneOptions(p),100);
            Check(batch.Density==80&&p.Density==80,"GPU density restores original after policy transition");
        }
        static void PreviewAdaptiveChecks(){
            var governor=new PreviewGovernor();governor.Reset(144);
            governor.Sample(20,1.1);
            Check(governor.Target==144&&governor.Density==100,"ignore initial WPF layout sample");
            governor.Sample(48,1.1);governor.Sample(48,1.1);
            Check(governor.Target==144&&governor.Density==84,"preview sheds drawing work before lowering refresh");
            governor.Sample(48,1.1);governor.Sample(48,1.1);
            Check(governor.Target==144&&governor.Density==68,"second density adjustment retains high refresh");
            for(int n=0;n<4;n++)governor.Sample(48,1.1);
            Check(governor.Target==144,"transient UI congestion never lowers the frame cap prematurely");
            governor.Sample(48,1.1);
            Check(governor.Target==72&&governor.Density==52,"persistent pressure lowers preview to monitor divisor");
            governor.Sample(35,1.1);governor.Sample(35,1.1);
            Check(governor.Target==48,"sustained true overload still protects resources");
            governor.Sample(48,1.1);governor.Sample(48,1.1);
            Check(governor.Target==144&&governor.Density==68,"two stable low-rate samples trigger high-refresh trial");
            governor.Sample(55,1.1);governor.Sample(55,1.1);
            Check(governor.Target==48,"failed trial returns to previously stable cap");
            for(int n=0;n<3;n++)governor.Sample(48,1.1);
            Check(governor.Target==48,"failed trial increases recovery cooldown");
            governor.Sample(48,1.1);
            Check(governor.Target==144,"longer stable recovery retries full cadence");
            for(int n=0;n<4;n++)governor.Sample(143,1.1);
            Check(governor.Density==100&&governor.Target==144,"density restores after sustained recovery");
            governor.Sample(10,3);governor.Sample(10,3);Check(governor.Target==144,"isolated long UI stall cannot lock preview in lower frame cap");
            var clock=new PreviewPacer();int ticks=0;bool valid=true;
            clock.Tick+=dt=>{ticks++;valid&=dt>=0&&dt<=.13;};
            try{
                clock.Start(144,true);
                Check(Until(()=>ticks>=4,1500)&&valid&&clock.Running,"independent preview clock delivers bounded UI pulses");
                clock.Start(72,true);clock.Start(144,true);
                System.Threading.Thread.Sleep(35);
                clock.Stop();var before=ticks;
                Check(!clock.Running&&!Until(()=>ticks!=before,150),"stopped/replaced preview clock drops queued callbacks");
            }finally{clock.Stop();}
            var p=new Prefs{Quality=4,FxMask=(int)Fx.Snow,Density=100,FxOpacity=100,ParticleColor="#86FFE1"};
            var snow=new EffectField(p,true,0);snow.Still(1);
            Paint(snow,864,204);var first=snow.SnowCacheFirst;var clip=snow.PreviewClipIdentity;int count=snow.SnowCacheCount;
            Check(count>20&&snow.FrozenSnowCache&&first!=null&&clip!=null,"snow preview caches immutable per-seed brushes and clip");
            snow.Step(.016);Paint(snow,864,204);
            Check(ReferenceEquals(first,snow.SnowCacheFirst)&&ReferenceEquals(clip,snow.PreviewClipIdentity)&&snow.SnowCacheCount==count,"consecutive frames reuse drawing assets");
            p.ParticleColor="#FF95B3";snow.InvalidateVisual();Paint(snow,864,204);
            Check(!ReferenceEquals(first,snow.SnowCacheFirst)&&ReferenceEquals(clip,snow.PreviewClipIdentity)&&snow.FrozenSnowCache,"color changes invalidate snow cache only");
            Paint(snow,700,204);
            Check(!ReferenceEquals(clip,snow.PreviewClipIdentity)&&snow.SnowCacheCount==count,"size changes invalidate only clip");
        }
        static void EffectChecks(){PerformanceChecks();PreviewAdaptiveChecks();
            const int high=EffectField.HighRefresh;
            Check(RenderBudget.SoftwareFps(high,240,true,1920L*1080)==60&&RenderBudget.SoftwareFps(high,240,false,1920L*1080)==30,"software compatibility fallback stays inside its old 60/30 FPS budget");
            Check(RenderBudget.SoftwareFps(high,144,true,2560L*1440)<60&&RenderBudget.SoftwareFps(high,144,false,2560L*1440)<30&&RenderBudget.SoftwareFps(high,144,true,3840L*2160)<RenderBudget.SoftwareFps(high,144,true,2560L*1440),"software pixel budget lowers rates on larger or multiple screens");
            Check(RenderBudget.Fps(0,240,true,1000000)==0&&RenderBudget.Fps(1,240,true,1000000)==15&&RenderBudget.PreviewFps(high,240)==240,"adaptive budget preserves off and energy saving, unlocks high refresh preview");
            var dense=new Prefs{Density=100};var budgetField=new EffectField(dense,false,0);budgetField.DensityLimit=RenderBudget.Density(false,2560L*1440);
            Check(budgetField.EffectiveDensity==48&&dense.Density==100&&RenderBudget.Density(true,2560L*1440)==65,"runtime density limit preserves the saved intensity preference");
            Check(EffectField.Fps(high,144)==144&&EffectField.Fps(high,240)==240&&EffectField.Fps(high,360)==240,"high refresh follows the screen up to 240 Hz");
            Check(EffectField.Fps(high,60)==60&&EffectField.Fps(high,0)==60&&EffectField.Fps(high,1)==60,"unknown display frequency defaults to 60 Hz");
            Check(SimulateFrames(144,144)==288&&SimulateFrames(240,240)==480&&SimulateFrames(60,240)==120,"one draw per frame clock tick at most");
            Check(SimulateFrames(240,60)==120&&SimulateFrames(240,144)==288&&SimulateFrames(240,237)==474,"independent pacing on mixed refresh screens");
            var cadence=new FrameCadence(240);
            Check(cadence.Advance(1)==.13&&cadence.Advance(1.001)==0&&cadence.Advance(1.0042)>0,"drop missed frames after a stall and bound elapsed time");
            var pulse=new FramePacer();
            try{
                int ticks=0;bool valid=true;
                var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
                pulse.Tick+=delegate(double dt){ticks++;valid&=dispatcher.CheckAccess()&&dt>0&&dt<=.13;};
                pulse.Start(144,true);pulse.Start(144,true);
                Check(pulse.Running&&Until(()=>ticks>=3,2000)&&valid,"high refresh delivers bounded intervals on the UI thread");
                int before=ticks;
                pulse.Start(24);pulse.Start(240,true);
                System.Threading.Thread.Sleep(35); // Leave a wake queued on the blocked UI thread.
                pulse.Start(0);
                Check(!pulse.Running&&!Until(()=>ticks!=before,95),"ignore stale high refresh callbacks after switching modes and stopping");
            }finally{pulse.Stop();}
            var p=new Prefs{Quality=high,EffectsEnabled=true};
            Check(new Prefs().Quality==high&&!new Prefs().EffectsEnabled&&Files.Validate(p.Clone()).Quality==high,
                "automatic high refresh by default without opting into desktop overlays");
            foreach(int grade in new[]{1,2,3,4})foreach(int level in new[]{0,1,2}){
                var old=Files.Validate(new Prefs{Quality=grade,MotionLevel=level,Theme=1,IslandEnabled=true,FxOpacity=46,EffectsEnabled=true});
                Check(old.Quality==high&&old.MotionLevel==level&&old.Theme==1&&old.IslandEnabled&&old.FxOpacity==46&&old.EffectsEnabled,
                    "migrate legacy grade "+grade+" preserving global motion level "+level+" and other preferences");
            }
            foreach(int grade in new[]{0,-1,999}){
                var off=Files.Validate(new Prefs{Quality=grade,MotionLevel=0,EffectsEnabled=true,AudioBars=true});
                Check(off.MotionLevel==2&&off.Quality==0&&!Atmosphere.Allowed(off,false,false,true)&&!AudioStrip.Allowed(off,false,false,true),
                    "disabled or invalid legacy grade "+grade+" cannot enable animation");
            }
            Check(Atmosphere.Allowed(p,false,false,true)&&!Atmosphere.Allowed(p,false,true,true)&&
                !Atmosphere.Allowed(p,true,false,true)&&!Atmosphere.Allowed(p,false,false,false),"high refresh keeps desktop surface, power and fullscreen guards");
            var a=new EffectField(p,false,0);var b=new EffectField(p,false,0);
            for(int n=0;n<144;n++)a.Step(1d/144);
            for(int n=0;n<240;n++)b.Step(1d/240);
            Check(a.SimulationTime>0&&Math.Abs(a.SimulationTime-b.SimulationTime)<1e-10,"particle motion speed is independent of refresh rate");
            p.FxMask=(int)Fx.Trail;
            for(int x=0;x<=12;x++)a.Pointer(new Point(x,100),false);
            Check(a.LiveSparks==4,"small high-frequency pointer movements accumulate into a trail");
            using(var h=new Hub(true){P=new Prefs{Theme=3},Data=new Snapshot()}){
                UI.ApplyLook(h.P);
                var w=new Library(h);h.Window=w;
                var root=(FrameworkElement)w.Content;w.Content=null;
                w.Navigate("特效中心");
                Paint(root,w.Width,w.Height);
                Check(w.Fits&&h.P.Quality==high&&!h.P.EffectsEnabled,"high refresh fits the effects page without enabling desktop overlays");
                w.EndTest();
            }
        }
    }
}
