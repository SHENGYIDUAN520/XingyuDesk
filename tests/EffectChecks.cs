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
        static void EffectChecks(){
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
