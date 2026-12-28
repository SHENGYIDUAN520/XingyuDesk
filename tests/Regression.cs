using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using RectI=System.Drawing.Rectangle;

namespace Xingyu {
    partial class Library {
        internal void TypeForTest(string s){query.Text=s;}
        internal void ChooseResult(int index){SelectResult(index);}
        internal int Materialized {get{return currentButtons.Count(x=>x!=null);}}
        internal bool IsRealized(int n){return currentButtons[n]!=null;}
        internal void GradeForTest(int n){SetGrade(n);}
        internal void ToggleForTest(Fx fx){ToggleEffect(fx);}
        internal void ShowGroup(int n){effectsTab=n;Rebuild(false);}
        internal object Heading {get{return content.Children[0];}}
        internal string Caption {get{return searchCount==null?"":searchCount.Text;}}
        internal void EndTest(){ReleaseRows();debounce.Stop();}
    }
    partial class Preview {
        internal static bool Until(Func<bool> complete,int waitMs){
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
            timer.Tick+=delegate{if(complete()||sw.ElapsedMilliseconds>waitMs)frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);timer.Stop();return complete();
        }
        static void SoftLightChecks(){
            var previous=UI.Look;
            try{
                var p=new Prefs{Theme=3,Blur=0}; UI.ApplyLook(p);
                foreach(bool dock in new[]{true,false}){
                    int w=dock?600:660,h=dock?72:360;
                    var panel=new Frost(dock,22);
                    var low=Paint(panel,w,h);var a=new byte[w*h*4];low.CopyPixels(a,w*4,0);
                    p.Blur=48;UI.ApplyLook(p);
                    var high=Paint(panel,w,h);var b=new byte[w*h*4];high.CopyPixels(b,w*4,0);
                    int changed=0;long delta=0;
                    for(int i=0;i<a.Length;i+=4){int d=Math.Abs(a[i]-b[i])+Math.Abs(a[i+1]-b[i+1])+Math.Abs(a[i+2]-b[i+2]);if(d>=12)changed++;delta+=d;}
                    Check(changed>w*h/8&&delta>w*h*3,"soft light has a visible pixel-level effect on "+(dock?"dock":"library"));
                    p.Blur=0;UI.ApplyLook(p);
                }
            }finally{UI.ApplyLook(previous);}
        }
        static void StorageChecks(){
            SoftLightChecks();
            Files.Data=Path.Combine(target,"profile-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Files.Data);
            File.WriteAllText(Files.Config,"{\"Schema\":2,\"Pins\":[\"local-a\"],\"PinsSet\":true,\"Theme\":2,\"Size\":2,\"Gap\":60,\"FutureField\":\"keep\"}");
            var pref=Files.Settings();
            Check(pref.Theme==2&&pref.Size==2&&pref.Gap==60&&pref.Pins.Single()=="local-a","migrate 1.1 settings without losing pins or theme");
            pref.Update(new Snapshot());Check(Files.Save(pref)&&File.Exists(Files.Config+".pre-1.2.0")&&File.ReadAllText(Files.Config).Contains("FutureField"),"retain pre-upgrade settings and unknown fields");
            pref.Gap=36;Check(Files.Save(pref)&&File.Exists(Files.Config+".bak"),"atomic write with previous settings");
            File.WriteAllText(Files.Config,"{broken");
            var restored=Files.Settings();
            Check(restored.Gap==60&&restored.Theme==2&&Files.Warning!="","recover from a malformed primary file");
            Check(Files.Save(restored)&&Directory.GetFiles(Files.Data,"preferences.recovery-*.json").Length==1,"preserve malformed bytes separately");
            File.WriteAllText(Files.Config,"{\"Schema\":3,\"Pins\":null,\"Stars\":null,\"GlassOpacity\":-300,\"Blur\":500,\"Accent\":\"wrong\",\"Strengths\":null,\"Speed\":800,\"Recent\":{\"item\":-1}}");
            var repaired=Files.Settings();
            Check(repaired.Pins.Count==0&&repaired.GlassOpacity==64&&repaired.Blur==48&&repaired.Speed==100&&repaired.Accent=="#2562D6"&&repaired.Strengths!=null&&repaired.Recent.Count==0,"repair missing and out-of-range preferences");
            File.WriteAllText(Files.Config,"{\"Schema\":3,\"Pins\":[\"external\"]}");
            Check(!Files.Save(repaired)&&File.ReadAllText(Files.Config).Contains("external"),"do not overwrite concurrent preference changes");
            File.WriteAllText(Files.Config,"{\"Schema\":5,\"Pins\":[]}");
            Check(!Files.Save(Files.Settings()),"protect unknown future schemas");
            File.WriteAllText(Files.Cache,"{\"Entries\":[null]}");Check(Files.Cached().Entries.Count==0,"reject invalid cached entries");
            Files.Log("check",new IOException("sample"));long n=new FileInfo(Path.Combine(Files.Data,"errors.log")).Length;
            Files.Log("check",new IOException("sample"));
            Check(new FileInfo(Path.Combine(Files.Data,"errors.log")).Length==n,"throttle repeated logs");
            Files.Data=Path.Combine(target,"index-"+Guid.NewGuid().ToString("N"));
            Files.Settings();
        }
        static void Identities(){
            string root=Path.GetFullPath(Path.Combine(target,"VirtualPrograms"));
            var a=new Package{Key="product-a",Name="Twin",Folder=Path.Combine(root,"one"),Kind="桌面软件"};
            var b=new Package{Key="product-b",Name="Twin",Folder=Path.Combine(root,"two"),Kind="桌面软件"};
            var data=new Snapshot();data.Installed.Add(a);
            string exe=Path.Combine(b.Folder,"Twin.exe");
            var e=new Entry{Id="exe:"+Files.Norm(exe),Name="Twin",Exe=exe,Folder=b.Folder};
            Check(Management.Find(data,e)==null,"uninstall matching refuses name-only false positives");
            data.Installed.Add(b);
            Check(Management.Find(data,e)==b,"same name resolves to its unique folder");
            var amb=new Package{Key="product-c",Name="Twin",Folder=b.Folder,Kind=b.Kind};data.Installed.Add(amb);
            Check(Management.Find(data,e)==null,"refuse ambiguous installation folder");
            e.ProductId=Management.Id(b);
            Check(Management.Find(data,e)==b,"verified product ID disambiguates a shared path");
            e.ProductId=Management.Id(a);Check(Management.Find(data,e)==null,"mismatched product ID and path refused");
            var moved=new Package{Key=b.Key,Name=b.Name,Folder=a.Folder,Kind=b.Kind};
            Check(Management.Locate(data,moved)==null,"reject stale installation details");
            var otherView=new Package{Key=b.Key,Name=b.Name,Folder=b.Folder,Kind=b.Kind,Bit32=true};
            Check(Management.Locate(data,otherView)==null,"registry view forms part of identity");
            var sys=new Package{Kind="系统组件",Component=true,Key="fake"};
            Check(Management.Removal(sys)==null,"component uninstall unavailable");
            var game=new Entry{Id="steam:1001"};var steam=new Package{Key="Steam App 1001",Kind="Steam"};
            data.Installed.Add(steam);
            Check(Management.Find(data,game)==steam,"Steam product ID");
            var shop=new Entry{Id="store:sample.item!entry",Link="Sample.Item!Entry"};
            var store=new Package{Key=shop.Link,Kind="商店应用"};data.Installed.Add(store);
            Check(Management.Find(data,shop)==store,"Store application ID");
        }
        static void Compatibility(){
            Files.Data=Path.Combine(target,"upgrade-"+Guid.NewGuid().ToString("N"));
            var p=Files.Settings();
            Check(p.Theme==3&&!p.CleanDesktop&&!p.EffectsEnabled,"crystal defaults do not touch desktop on fresh install");
            var prior=new Entry{Id="exe:demo",Name="Original",Category=Groups.Work,Source="示例数据"};
            var update=prior.Copy();update.Name="Updated";
            var next=new Snapshot{Producer=Files.Version};next.Entries.Add(update);
            var h=new Hub(true){P=p,Data=new Snapshot()};h.Data.Entries.Add(prior);
            p.PinsSet=true;p.Pins.Add(prior.Id);
            h.Updated(next,false);
            Check(h.Pins.Single().Title(p)=="Original"&&p.Names.Count==0,"carry older labels in local cache without editing user names");
            var reread=Files.Cached();
            p.Names[prior.Id]="My title";
            Check(reread.Entries.Single().LegacyDisplay=="Original"&&reread.Entries.Single().Title(p)=="My title","manual name takes precedence after index reload");
            var original=h.Data;h.ScanFailed("本次未读到应用");
            Check(h.Data==original&&h.Ready&&h.LastWarning!="","failed scan preserves usable results and surfaces status");
            h.Dispose();
            var manual=new List<string>{"gone","keep"};
            Check(!Library.ReplaceManual(manual,"gone",Path.Combine(Files.Data,"missing.exe"))&&manual[0]=="gone","invalid replacement keeps the old manual entry");
            Check(Library.ReplaceManual(manual,"gone",Files.Self)&&manual[0]==Files.Self&&manual[1]=="keep","relink only the explicitly selected record");
            var delta=new ChangeSet();
            for(int i=0;i<175;i++)delta.Include(Path.Combine(Files.Data,i+".exe"));
            Check(delta.Paths.Count<=160&&delta.Needs(Feeds.Full),"bounded event queue schedules a full review on overflow");
            bool blocked=false;
            try{new Catalog(p,true).Run();}catch(InvalidOperationException){blocked=true;}
            Check(blocked,"sample catalog cannot enumerate the machine on fallback");
        }
        static void CacheAndScreens(){
            var lru=new Icons.CacheStore(2,1000000);
            var bmp=BitmapSource.Create(32,32,96,96,PixelFormats.Bgra32,null,new byte[4096],128);
            lru["a"]=bmp;lru["b"]=bmp;BitmapSource item=lru["a"];lru["c"]=bmp;
            Check(lru.Count==2&&lru["b"]==null&&lru["a"]!=null,"LRU evicts least recently used icon");
            var small=new Icons.CacheStore(20,4096);
            small["a"]=bmp;small["b"]=bmp;
            Check(small.Count==1&&small.Bytes==4096,"icon byte cap");
            lru.Trim(new[]{"c"},10);Check(lru.Count==1&&lru["c"]==bmp,"discard unused icons");
            Icons.Images["changed"]=bmp;Icons.Invalidate(new[]{"changed"});
            Check(Icons.Images["changed"]==null,"invalidate updated icon");
            var work=new RectI(-1920,40,1872,1040);
            var pos=Displays.Place(work,900,100,1.5,18,false);
            Check(work.Contains(pos)&&pos.Bottom==work.Bottom-27&&pos.Left==-1659,"left-side display, top and side taskbars, 150% DPI");
            var tiny=new RectI(0,0,800,560);
            Check(tiny.Contains(Displays.Place(tiny,1380,915,2.0,0,true)),"large window fits small workspace");
            Check(Displays.Covers(new RectI(-1920,0,1920,1080),new RectI(-1920,0,1920,1080))&&!Displays.Covers(work,new RectI(-1920,0,1920,1080)),"distinguish fullscreen from work area");
            Check(Displays.DesktopClass("WorkerW")&&Displays.DesktopClass("Progman")&&!Displays.DesktopClass("ApplicationFrameWindow"),"Explorer desktop foreground guard");
            Check((DesktopLayer.StyleMask&0x08000020)==0x08000020,"transparent non-activating overlay style");
            Check(DesktopLease.NeedsRestore(false,true,true)&&!DesktopLease.NeedsRestore(true,true,true)&&!DesktopLease.NeedsRestore(false,true,false),"restore only a visibility change still owned by this app");
        }
        static byte[] Pixels(BitmapSource bitmap){
            byte[] bytes=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(bytes,bitmap.PixelWidth*4,0);return bytes;
        }
        static void AnimationChecks(){
            var p=new Prefs{Theme=3,Quality=2,EffectsEnabled=true};
            UI.ApplyLook(p);
            Check(Atmosphere.Allowed(p,false,false,true),"ambient effects remain on desktop surface while ordinary apps have focus");
            Check(Displays.BorderedMaximized(true,0x17CF0000)&&!Displays.BorderedMaximized(false,0x17CF0000)&&!Displays.BorderedMaximized(true,unchecked((int)0x90000000)),"maximized framed apps are not mistaken for borderless fullscreen");
            Check(!Atmosphere.Allowed(p,false,false,false)&&!Atmosphere.Allowed(p,true,false,true)&&!Atmosphere.Allowed(p,false,true,true),"pause when desktop surface unavailable, fullscreen or power saver");
            p.Quality=0;UI.ApplyLook(p);
            Check(!Motion.Enabled&&!Atmosphere.Allowed(p,false,false,true),"global off disables interaction and desktop motion");
            p.Quality=2;UI.ApplyLook(p);
            Check(EffectField.Fps(0)==0&&EffectField.Fps(1)==15&&EffectField.Fps(2)==24&&EffectField.Fps(3)==36,"quality frame limits");
            foreach(Fx key in new[]{Fx.Snow,Fx.Stars,Fx.Petals,Fx.Fireflies,Fx.Aurora,Fx.Particles,Fx.Silk}){
                p.FxMask=(int)key;var scene=new EffectField(p,false,1);
                scene.Still(.4);var before=Pixels(Paint(scene,356,174));scene.Still(2.3);
                var after=Pixels(Paint(scene,356,174));
                Check(before.Any(v=>v!=0)&&!before.SequenceEqual(after),"distinct rendered frames for "+key);
                p.Strengths[key.ToString()]=0;scene.Still(3.1);
                Check(!Pixels(Paint(scene,356,174)).Any(v=>v!=0),"independent zero intensity for "+key);
            }
            p.FxMask=(int)(Fx.Trail|Fx.Burst|Fx.Ripple);
            var field=new EffectField(p,false,0);
            field.Pointer(new Point(112,80),true);field.Step(.1);
            Check(field.LiveSparks>6&&!field.IsHitTestVisible,"combined pointer effects on noninteractive surface");
            for(int i=0;i<400;i++)field.Pointer(new Point(i,20),true);
            Check(field.LiveSparks<=100,"bounded pointer spark buffer");
            for(int i=0;i<26;i++)field.Step(.12);
            Check(field.LiveSparks==0,"pointer particles expire");
        }
        static void Lists(){
            var h=new Hub(true){P=new Prefs{Theme=3,Quality=2,PinsSet=true,Sort="名称"},Data=new Snapshot()};
            UI.ApplyLook(h.P);
            for(int i=0;i<2000;i++){
                h.Data.Entries.Add(new Entry{Id="virtual-"+i,Name="Aster "+i.ToString("0000"),Category=Groups.Work});
                h.Data.Installed.Add(new Package{Name="Aster "+i.ToString("0000"),Key="item-"+i,Kind="桌面软件"});
            }
            var w=new Library(h);h.Window=w;var root=(FrameworkElement)w.Content;w.Content=null;
            Action layout=delegate{Paint(root,w.Width,w.Height);};
            w.Navigate("全部应用");layout();
            Check(w.ResultCount==2000&&w.RealizedRows>0&&w.RealizedRows<16&&w.Materialized<60,"virtualize 2,000 app cards");
            w.ChooseResult(1999);layout();
            Check(w.IsRealized(1999)&&w.Materialized<60,"keyboard realizes last result without materializing intermediate rows");
            w.Navigate("安装清单");layout();
            Check(w.RealizedRows>0&&w.RealizedRows<22,"virtualize 2,000 package rows");
            object packageHeading=w.Heading;
            w.ExampleSearch("Aster 1999");layout();
            Check(w.Heading==packageHeading&&w.Caption.StartsWith("1 项")&&w.RealizedRows==1,"update only package rows while querying");
            w.ExampleSearch("no match");layout();w.ExampleSearch("");layout();
            Check(w.Heading==packageHeading&&w.Caption.StartsWith("2000 项")&&w.RealizedRows>0,"clear package search without rebuilding filters");
            w.Navigate("首页");layout();
            int calls=w.QueryRuns;w.TypeForTest("A");w.TypeForTest("Ast");w.TypeForTest("Aster 19");
            Check(w.QueryRuns==calls,"defer intermediate query keystrokes");
            Check(Until(()=>w.QueryRuns==calls+1,2000)&&w.ResultCount==100,"coalesce rapid input to latest query");
            object oldHeader=w.Heading;
            w.ExampleSearch("Aster 1999");layout();
            Check(w.Heading==oldHeader&&w.ResultCount==1,"preserve search header on incremental results");
            w.Navigate("特效中心");layout();Check(w.Fits,"effects center fits viewport");
            w.ShowGroup(1);layout();Check(w.Fits,"pointer presets fit viewport");
            w.ShowGroup(2);layout();Check(w.Fits,"launcher controls fit viewport");
            w.ToggleForTest(Fx.Snow);w.ToggleForTest(Fx.Petals);
            Check(h.P.Has(Fx.Petals)&&h.P.Has(Fx.Snow),"combine effect switches");
            w.GradeForTest(0);Check(!Motion.Enabled,"disable all via quality control");
            w.GradeForTest(2);Check(h.P.Has(Fx.Snow)&&h.P.Has(Fx.Petals),"restore quality without clearing effect selections");
            w.EndTest();h.Dispose();
        }
        static void DeltaChecks(){
            var root=Path.Combine(target,"delta-"+Guid.NewGuid().ToString("N"));
            string games=Path.Combine(root,"Games"),apps=Path.Combine(root,"Apps"),steam=Path.Combine(root,"Client","steamapps");
            string outside=Path.Combine(root,"removed");
            foreach(var d in new[]{apps,games,steam,outside,Path.Combine(steam,"common","Skyrail")})Directory.CreateDirectory(d);
            Files.Data=Path.Combine(root,"profile");
            var hub=new Hub(true){Data=new Snapshot(),Ready=true};
            hub.Data.Entries.Add(new Entry{Id="unrelated",Name="Keep",Source="Sample",Category=Groups.Work});
            hub.Data.Watches.AddRange(new[]{"+"+games,"+"+apps,"-"+steam});
            hub.Data.GameRoots.Add(games);hub.Data.SoftwareRoots.Add(apps);
            hub.P.ExtraGames.Add(games);hub.P.ExtraTools.Add(apps);
            hub.Sync=new Refresh(hub);hub.Sync.Configure();
            try{
                Check(hub.Sync.Count==3,"activate temporary folder watchers");
                string nested=Path.Combine(games,"Snowfall","Binaries","Win64");
                Directory.CreateDirectory(nested);
                string game=Path.Combine(nested,"Snowfall-Win64-Shipping.exe");
                string app=Path.Combine(apps,"AsterBrowser.exe");
                string acf=Path.Combine(steam,"appmanifest_76543210.acf");
                // Non-executable test bytes. This suite only indexes them.
                foreach(var f in new[]{game,app,Path.Combine(games,"Snowfall","UnityCrashHandler64.exe"),Path.Combine(games,"Snowfall","unins000.exe")})
                    File.WriteAllBytes(f,new byte[8192]);
                string manifest="\"AppState\"\r\n{\r\n \"appid\" \"76543210\"\r\n \"name\" \"Skyrail\"\r\n \"StateFlags\" \"4\"\r\n \"installdir\" \"Skyrail\"\r\n}";
                File.WriteAllText(acf,manifest);
                Check(Until(()=>hub.Data.Entries.Count==4&&!hub.Sync.Busy,11000),"watcher discovers app, nested game and Steam manifest");
                Check(hub.Sync.FullCount==0&&hub.Sync.DeltaCount>=1,"incremental refresh without full discovery");
                Check(hub.Data.Entries.Any(x=>x.Exe==game&&x.Category==Groups.Game)&&hub.Data.Entries.Any(x=>x.Exe==app&&x.Category==Groups.Web),"classify watched changes and exclude installers");
                var entry=hub.Data.Entries.Single(x=>x.Exe==app);
                hub.P.Groups[entry.Id]="演示";hub.P.Names[entry.Id]="Pinned";hub.P.Stars.Add(entry.Id);
                File.WriteAllText(acf,manifest.Replace("\"4\"","\"1026\""));
                Check(Until(()=>!hub.Data.Entries.Any(x=>x.Id=="steam:76543210")&&!hub.Sync.Busy,10000),"hide incomplete Steam update");
                Check(hub.Data.Entries.Single(x=>x.Exe==app).Title(hub.P)=="Pinned"&&entry.Group(hub.P)=="演示","preserve manual overrides and unrelated sources");
                foreach(string file in new[]{game,app,acf}){
                    if(!Files.Under(file,root)||!Files.Under(outside,root))throw new InvalidOperationException("Fixture path outside test root");
                    File.Move(file,Path.Combine(outside,Path.GetFileName(file)));
                }
                Check(Until(()=>hub.Data.Entries.Count==1&&!hub.Sync.Busy,11000),"automatic removal of missing files");
                Check(hub.Data.Entries[0].Id=="unrelated"&&hub.Sync.FullCount==0,"retain unrelated records across all incremental events");
                hub.P.AutoSync=false;hub.Sync.Configure();
                Check(hub.Sync.Count==0&&hub.Sync.RegistryCount==0,"dispose file and registry notifications");
            }finally{hub.Dispose();}
        }
        static void AudioChecks(){
            var fft=new SpectrumAnalyzer();
            for(int i=0;i<SpectrumAnalyzer.Size;i++)fft.Add(0);
            Check(fft.Measure(48000).All(v=>v==0),"audio spectrum is hidden on silence");
            Func<int,int> peak=hz=>{
                fft.Clear();for(int i=0;i<SpectrumAnalyzer.Size;i++)fft.Add(.7*Math.Sin(2*Math.PI*hz*i/48000));
                var bands=fft.Measure(48000);return Array.IndexOf(bands,bands.Max());
            };
            int low=peak(160),high=peak(4000);
            Check(high>low+8,"real frequency bands separate low and high test tones");
            Check(Math.Abs(AudioSpectrum.ReadSample(new byte[]{0,128},0,1,16)+1)<.001&&Math.Abs(AudioSpectrum.ReadSample(new byte[]{0,0,128},0,1,24)+1)<.001&&Math.Abs(AudioSpectrum.ReadSample(BitConverter.GetBytes(.5f),0,3,32)-.5)<.001,"audio sample decoder handles PCM and float formats");
            var p=new Prefs{AudioBars=true};
            Check(AudioStrip.Allowed(p,false,false,true)&&!AudioStrip.Allowed(p,true,false,true)&&!AudioStrip.Allowed(p,false,true,true)&&!AudioStrip.Allowed(p,false,false,false),"audio remains on desktop layer with ordinary apps focused, pauses in fullscreen and under power or motion restrictions");
            Check(!new Prefs().AudioBars&&Json.Read<Prefs>(Json.Write(p)).AudioBars,"audio strip is opt-in and persists");
            var stylePrefs=Files.Validate(new Prefs{AudioStyle=9,AudioHeight=90,AudioWidth=20,AudioSensitivity=300});
            Check(SpectrumAnalyzer.Bands==48&&SpectrumAnalyzer.Size==4096&&stylePrefs.AudioStyle==2&&stylePrefs.AudioHeight==80&&stylePrefs.AudioWidth==35&&stylePrefs.AudioSensitivity==200,"48-band analyzer and validated adjustable appearance");
            Check(AudioStrip.TopInset(true,80)>=86&&AudioStrip.TopInset(false,80)==28&&AudioStrip.TopInset(true,18)>=28,"larger audio strip reserves height without changing the glass bar content");
            Check(new Prefs().AudioCycle&&!Json.Read<Prefs>(Json.Write(new Prefs{AudioCycle=false})).AudioCycle,"color cycling preference can be disabled and saved");
            using(var strip=new AudioStrip()){
                var levels=new double[SpectrumAnalyzer.Bands];for(int n=0;n<levels.Length;n++)levels[n]=(n+1)/(double)levels.Length;
                strip.ShowLevels(levels,true);var rendered=Paint(strip,520,22);var pixels=new byte[520*22*4];rendered.CopyPixels(pixels,520*4,0);
                Check(pixels.Where((v,i)=>i%4==3&&v>0).Count()>400,"audio strip draws frequency bars with no clipping");
                var initial=(byte[])pixels.Clone();strip.Configure(1,100);var mirror=Paint(strip,520,22);mirror.CopyPixels(pixels,520*4,0);
                Check(!pixels.SequenceEqual(initial)&&pixels.Any(v=>v>0),"mirror spectrum has distinct actual rendering");
                var mirrorPixels=(byte[])pixels.Clone();strip.Configure(2,100);var rainbow=Paint(strip,520,22);rainbow.CopyPixels(pixels,520*4,0);
                Check(!pixels.SequenceEqual(mirrorPixels)&&!pixels.SequenceEqual(initial),"rainbow spectrum has distinct gradient rendering");
                var strong=Enumerable.Repeat(.8,(int)SpectrumAnalyzer.Bands).ToArray();strip.ShowLevels(strong,true);
                strip.ShowLevels(new double[levels.Length],false);
                Check(strip.PeakAt(0)>strip.CurrentAt(0),"peak holds while spectrum bars smoothly fall");
                strip.Configure(0,50);strip.ShowLevels(strong,true);double lowGain=strip.CurrentAt(0);strip.Configure(0,150);strip.ShowLevels(strong,true);
                Check(strip.CurrentAt(0)>lowGain,"audio sensitivity changes visual response");
                // Check palette families over a complete cycle, then compare real
                // premultiplied pixels at several phases with the same audio signal.
                Check(Enumerable.Range(0,144).All(i=>{var c=AudioStrip.CycleTone(i,0);return c.B>=c.R&&c.B>=c.G;}),
                    "crystal cycle stays in an ice-blue/white color family");
                Check(Enumerable.Range(0,144).Any(i=>{var c=AudioStrip.CycleTone(i,2);return c.R>c.B+45&&c.R>c.G+20;})&&
                    Enumerable.Range(0,144).Any(i=>{var c=AudioStrip.CycleTone(i,2);return c.G>c.R+45&&c.G>c.B+20;}),
                    "rainbow cycle has vivid warm and green colors");
                Func<int,int,bool,byte[]> renderedStyle=delegate(int look,int advances,bool cycle){
                    strip.Configure(look,100,cycle);strip.ShowLevels(strong,true);
                    for(int j=0;j<advances;j++)strip.ShowLevels(strong,false);
                    var bitmap=Paint(strip,520,56);var raw=new byte[520*56*4];bitmap.CopyPixels(raw,520*4,0);return raw;
                };
                Func<byte[],int> warmPixels=raw=>Enumerable.Range(0,raw.Length/4).Count(i=>raw[i*4+3]>=160&&raw[i*4+2]>raw[i*4]+20&&raw[i*4+2]>raw[i*4+1]+8);
                Func<byte[],int> solidPixels=raw=>Enumerable.Range(0,raw.Length/4).Count(i=>raw[i*4+3]>=160);
                foreach(bool cycle in new[]{false,true}){
                    var ice=renderedStyle(0,0,cycle);var vivid=renderedStyle(2,0,cycle);
                    Check(warmPixels(ice)==0&&warmPixels(vivid)>150&&solidPixels(vivid)>solidPixels(ice)*1.3,
                        "same audio renders narrow cool crystal and wide saturated rainbow, cycle="+cycle);
                }
                for(int j=0;j<4;j++){
                    var ice=renderedStyle(0,41,true);var vivid=renderedStyle(2,0,true);
                    Check(warmPixels(ice)==0&&warmPixels(vivid)>150,
                        "palette separation survives cycling phase "+j);
                }
                var iceBefore=renderedStyle(0,0,true);var iceAfter=renderedStyle(0,28,true);
                Check(!iceBefore.SequenceEqual(iceAfter)&&warmPixels(iceAfter)==0,"crystal still flows without becoming rainbow");
                strip.Configure(2,100,true);strip.ShowLevels(strong,true);
                var beforeCycle=Paint(strip,520,22);beforeCycle.CopyPixels(pixels,520*4,0);var cyclePixels=(byte[])pixels.Clone();
                int phase=strip.PalettePhase;for(int n=0;n<20;n++)strip.ShowLevels(strong,false);
                var afterCycle=Paint(strip,520,22);afterCycle.CopyPixels(pixels,520*4,0);
                Check(strip.PalettePhase!=phase&&!pixels.SequenceEqual(cyclePixels),"constant audio still produces continuously changing color wave");
                strip.ShowLevels(new double[levels.Length],true);phase=strip.PalettePhase;for(int n=0;n<10;n++)strip.ShowLevels(new double[levels.Length],false);
                Check(strip.PalettePhase==phase,"silent spectrum does not advance the color wave");
                strip.ShowLevels(new double[levels.Length],true);var silent=Paint(strip,520,22);silent.CopyPixels(pixels,520*4,0);
                Check(pixels.All(v=>v==0),"audio strip produces fully transparent pixels when silent");
            }
        }
        static void More(){
            StorageChecks();Identities();Compatibility();CacheAndScreens();AnimationChecks();EffectChecks();Lists();
            InstanceChecks();LoginChecks();ShelfChecks();DockMotionChecks();GlobalMotionChecks();AudioChecks();StoreChecks();WatcherChecks();DeltaChecks();
        }
    }
}
