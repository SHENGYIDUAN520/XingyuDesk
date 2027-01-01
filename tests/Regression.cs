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
        internal void ToggleForTest(Fx fx){ToggleEffect(fx);}
        internal void ShowGroup(int n){effectsTab=n;Rebuild(false);}
        internal object Heading {get{return content.Children[0];}}
        internal string Caption {get{return searchCount==null?"":searchCount.Text;}}
        internal ScrollViewer NavScrollForTest {get{return navScroll;}}
        internal ScrollViewer MainScrollForTest {get{return scroller;}}
        internal StackPanel NavFooterForTest {get{return sidebarFoot;}}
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
        static void ThemeMaterialChecks(){
            var previous=UI.Look;
            try{
                var legacy=new Prefs{Theme=3,Accent="#B72F65",GlassOpacity=64,Blur=48};
                legacy.ThemeMaterials["0"]=new ThemeMaterial{Glass=false,Accent="#72ADFF"};
                UI.ValidateMaterials(legacy);
                Check(legacy.ThemeDesignRevision==11&&UI.Material(legacy,0).Glass&&UI.Material(legacy,0).Accent==UI.ThemeDefaultAccents[0]&&legacy.Accent=="#B72F65"&&legacy.GlassOpacity==64&&legacy.Blur==48,
                    "redesign migration replaces only old non-crystal materials");
                UI.Material(legacy,0).Accent="#EFBA52";UI.ValidateMaterials(legacy);
                Check(UI.Material(legacy,0).Accent=="#EFBA52","material migration only runs once");
                var upgrade=new Prefs{Theme=2,ThemeDesignRevision=3,Accent="#B72F65",GlassOpacity=64,Blur=48};
                upgrade.ThemeMaterials["0"]=new ThemeMaterial{Glass=false,Accent="#5DD8F5"};
                upgrade.ThemeMaterials["1"]=new ThemeMaterial{Glass=false,Accent="#AABBCC",Opacity=91,Blur=13};
                upgrade.ThemeMaterials["2"]=new ThemeMaterial{Glass=true,Accent="#DCB055",Opacity=95,Blur=11};
                upgrade.ThemeMaterials["4"]=new ThemeMaterial{Glass=false,Accent="#000000"};
                upgrade.ThemeMaterials["5"]=new ThemeMaterial{Glass=false,Accent="#000000"};
                upgrade.ThemeMaterials["7"]=new ThemeMaterial{Glass=false,Accent="#000000"};
                upgrade.ThemeMaterials["6"]=new ThemeMaterial{Glass=false,Accent="#9C7744",Opacity=91,Blur=15};
                UI.ValidateMaterials(upgrade);
                Check(upgrade.ThemeDesignRevision==11&&upgrade.Theme==2&&UI.Material(upgrade,0).Accent==UI.ThemeDefaultAccents[0]&&
                    UI.Material(upgrade,1).Accent=="#AABBCC"&&UI.Material(upgrade,2).Accent=="#DCB055"&&UI.Material(upgrade,6).Accent=="#9C7744"&&new[]{0,4,5,7}.All(n=>UI.Material(upgrade,n).Accent==UI.ThemeDefaultAccents[n]&&UI.Material(upgrade,n).Glass)&&upgrade.Accent=="#B72F65"&&upgrade.ThemeMaterials.Count==UI.MaterialThemes.Length,
                    "replace only four retired themes while preserving the four kept themes");
                var reference=new Prefs{Theme=4,ThemeDesignRevision=4};
                reference.ThemeMaterials["0"]=new ThemeMaterial{Glass=false,Accent="#AA33CC",Opacity=80,Blur=12};
                reference.ThemeMaterials["4"]=new ThemeMaterial{Glass=true,Accent="#1264DC",Opacity=96,Blur=10};
                reference.ThemeMaterials["6"]=new ThemeMaterial{Glass=false,Accent="#9C7744",Opacity=91,Blur=15};
                UI.ValidateMaterials(reference);
                Check(reference.ThemeDesignRevision==11&&UI.Material(reference,0).Accent==UI.ThemeDefaultAccents[0]&&UI.Material(reference,0).Glass&&UI.Material(reference,0).Opacity==UI.DefaultOpacity[0]&&UI.Material(reference,0).Blur==UI.DefaultBlur[0]&&
                   UI.Material(reference,4).Accent==UI.ThemeDefaultAccents[4]&&UI.Material(reference,4).Opacity==UI.DefaultOpacity[4]&&UI.Material(reference,4).Blur==UI.DefaultBlur[4]&&UI.Material(reference,6).Accent=="#9C7744",
                   "retire old hardware theme slots but preserve other customized themes");
                var pastel=new Prefs{Theme=7,ThemeDesignRevision=5};
                foreach(int t in new[]{0,1,2,4,5,6,7})pastel.ThemeMaterials[t.ToString()]=new ThemeMaterial{Glass=false,Accent="#AB12CC",Opacity=91,Blur=7};
                UI.ValidateMaterials(pastel);
                Check(pastel.ThemeDesignRevision==11&&pastel.Theme==7&&new[]{0,4,5,7}.All(t=>UI.Material(pastel,t).Glass&&UI.Material(pastel,t).Accent==UI.ThemeDefaultAccents[t])&&
                    new[]{1,2,6}.All(t=>!UI.Material(pastel,t).Glass&&UI.Material(pastel,t).Accent=="#AB12CC"&&UI.Material(pastel,t).Opacity==91&&UI.Material(pastel,t).Blur==7),
                    "older migration removes retired palettes while preserving unretired themes");
                var candy=new Prefs{Theme=5,ThemeDesignRevision=6};
                candy.ThemeMaterials["5"]=new ThemeMaterial{Accent="#9165C8",Opacity=76,Blur=42};
                candy.ThemeMaterials["1"]=new ThemeMaterial{Accent="#B74478",Opacity=77,Blur=34};
                UI.ValidateMaterials(candy);
                Check(candy.ThemeDesignRevision==11&&UI.Material(candy,5).Accent==UI.ThemeDefaultAccents[5]&&UI.Material(candy,5).Opacity==UI.DefaultOpacity[5]&&UI.Material(candy,1).Opacity==77,
                    "macaron redesign migrates the old default accent and opacity without changing cherry");
                UI.ApplyLook(candy);
                Check(UI.B("#0D152A").Color.G>UI.B("#0D152A").Color.R&&UI.B("#192A44").Color.R>UI.B("#192A44").Color.B&&
                    ((LinearGradientBrush)UI.MacaronCard(0)).GradientStops[1].Color!=((LinearGradientBrush)UI.MacaronCard(3)).GradientStops[1].Color,
                    "macaron uses independent mint sidebar, warm panel and distinct color cards");
                var retired=new Prefs{Theme=4,ThemeDesignRevision=7,Accent="#B72F65",GlassOpacity=67,Blur=44};
                foreach(int t in new[]{0,1,2,4,5,6,7})retired.ThemeMaterials[t.ToString()]=new ThemeMaterial{Glass=false,Accent="#AB12CC",Opacity=91,Blur=7};
                UI.ValidateMaterials(retired);
                Check(retired.ThemeDesignRevision==11&&new[]{0,4}.All(t=>UI.Material(retired,t).Glass&&UI.Material(retired,t).Accent==UI.ThemeDefaultAccents[t])&&
                    new[]{1,2,5,6,7}.All(t=>UI.Material(retired,t).Accent=="#AB12CC"&&!UI.Material(retired,t).Glass)&&retired.Accent=="#B72F65"&&retired.GlassOpacity==67&&retired.Blur==44,
                    "coast and silk update replaces only the two former hardware theme slots");
                var refined=new Prefs{Theme=1,ThemeDesignRevision=8};
                refined.ThemeMaterials["0"]=new ThemeMaterial{Accent="#F4AFC4",Opacity=88,Blur=35};
                refined.ThemeMaterials["1"]=new ThemeMaterial{Accent="#B74478",Opacity=78,Blur=34};
                refined.ThemeMaterials["2"]=new ThemeMaterial{Accent="#AFBCDA",Opacity=92,Blur=15};
                refined.ThemeMaterials["4"]=new ThemeMaterial{Accent="#6FBDDA",Opacity=89,Blur=31};
                UI.ValidateMaterials(refined);
                Check(refined.ThemeDesignRevision==11&&UI.Material(refined,0).Accent==UI.ThemeDefaultAccents[0]&&UI.Material(refined,1).Opacity==UI.DefaultOpacity[1]&&
                    UI.Material(refined,2).Accent=="#AFBCDA"&&UI.Material(refined,2).Opacity==92&&UI.Material(refined,4).Accent=="#6FBDDA"&&UI.ThemeIsLight(0)&&!UI.ThemeIsLight(2),
                    "porcelain, silk and gold renovation updates only their former defaults; retains custom schemes");
                var prior=new Prefs{Theme=7,ThemeDesignRevision=11,RandomThemeOnLogin=true,ThemeLoginKey="same-session",LastLoginTheme=7};
                prior.ThemeShuffle.AddRange(new[]{1,6,0,2});
                foreach(int t in new[]{0,1,2,4,5,6,7})
                    prior.ThemeMaterials[t.ToString()]=new ThemeMaterial{Accent="#7755CC",Opacity=71+t,Blur=t,Glass=t%2==1};
                var original=Json.Write(prior);
                UI.ValidateMaterials(prior);
                var migrated=prior.Clone();
                Check(prior.ThemeMaterials.Count==9&&new[]{8,9}.All(t=>UI.Material(prior,t).Accent==UI.ThemeDefaultAccents[t]&&UI.Material(prior,t).Glass),
                    "1.2.9 receives only two extra default materials");
                migrated.ThemeMaterials.Remove("8");migrated.ThemeMaterials.Remove("9");
                Check(Json.Write(migrated)==original&&!BootTheme.Apply(prior,true,"same-session",new Random(3)),
                    "1.2.9 upgrade preserves all previous settings, current login and unfinished shuffle");
                foreach(int t in new[]{8,9}){
                    prior.Theme=t;UI.Material(prior,t).Accent=t==8?"#226693":"#813884";
                    var saved=Files.Validate(prior.Clone());
                    Check(saved.Theme==t&&UI.Material(saved,t).Accent==UI.Material(prior,t).Accent&&
                        saved.ThemeShuffle.SequenceEqual(prior.ThemeShuffle),"illustrated theme "+t+" survives reload with its own accent");
                }
                var jadeDefault=new Prefs{Theme=2,ThemeDesignRevision=10,IslandScale=125,IslandExpandMode=2,
                    IslandEnabled=true,RandomThemeOnLogin=true,LastLoginTheme=2};
                jadeDefault.ThemeShuffle.AddRange(new[]{5,1,4});
                jadeDefault.ThemeMaterials["2"]=new ThemeMaterial{Glass=true,Accent="#267D71",Opacity=86,Blur=30};
                UI.ValidateMaterials(jadeDefault);
                var gold=UI.Material(jadeDefault,2);
                Check(jadeDefault.ThemeDesignRevision==11&&jadeDefault.Theme==2&&gold.Accent=="#E5BD61"&&gold.Opacity==94&&gold.Blur==18&&
                    gold.Glass&&jadeDefault.ThemeShuffle.SequenceEqual(new[]{5,1,4})&&jadeDefault.LastLoginTheme==2&&jadeDefault.RandomThemeOnLogin&&
                    jadeDefault.IslandScale==125&&jadeDefault.IslandExpandMode==2&&jadeDefault.IslandEnabled,
                    "1.2.8 celadon defaults migrate without changing shuffle, island scale, interactions or the selected slot");
                var jadeCustom=new Prefs{Theme=2,ThemeDesignRevision=10};
                jadeCustom.ThemeMaterials["2"]=new ThemeMaterial{Glass=false,Accent="#815B9A",Opacity=75,Blur=12};
                UI.ValidateMaterials(jadeCustom);
                Check(jadeCustom.Theme==2&&!UI.Material(jadeCustom,2).Glass&&UI.Material(jadeCustom,2).Accent=="#815B9A"&&
                    UI.Material(jadeCustom,2).Opacity==75&&UI.Material(jadeCustom,2).Blur==12,
                    "1.2.8 migration preserves customized glass, accent, opacity and blur");
                foreach(int revision in new[]{9,10,11}){
                    var mixed=new Prefs{Theme=2,ThemeDesignRevision=revision};
                    mixed.ThemeMaterials["2"]=new ThemeMaterial{Glass=false,Accent="#267D71",Opacity=86,Blur=12};
                    UI.ValidateMaterials(mixed);var m=UI.Material(mixed,2);
                    string once=Json.Write(mixed);UI.ValidateMaterials(mixed);
                    Check(m.Accent==(revision==10?"#E5BD61":"#267D71")&&m.Opacity==(revision==10?94:86)&&
                        !m.Glass&&m.Blur==12&&once==Json.Write(mixed),"per-field migration applies only once for revision "+revision);
                }
                refined.Theme=0;UI.ApplyLook(refined);
                Check(UI.B("#FDFBFC").Color.R>240&&UI.B(UI.White).Color.R<110&&UI.B("#0D152A").Color.G<45,"silk uses ivory content text and a dark red sidebar with light brand");
                var p=new Prefs{Theme=3,Accent="#B72F65",GlassOpacity=64,Blur=48};
                UI.ApplyLook(p);
                var frost=new Frost(false,22);
                Func<byte[]> pixels=delegate{
                    var img=Paint(frost,420,240);var raw=new byte[420*240*4];img.CopyPixels(raw,420*4,0);return raw;
                };
                var crystal=pixels();
                Check(UI.IsGlass&&UI.HasGlass&&UI.AccentHex=="#B72F65","crystal uses its original independent fields");
                var variants=new List<byte[]>();var heroFrames=new List<byte[]>();
                foreach(int i in UI.MaterialThemes){
                    p.Theme=i;var m=UI.Material(p,i);m.Opacity=64;m.Blur=0;UI.ApplyLook(p);
                    Check(UI.HasGlass&&!UI.IsGlass&&UI.B("#101B30").Color.A==0&&UI.AccentHex==UI.ThemeDefaultAccents[i],
                        "dark theme "+i+" has transparent base, its own default accent and dark glass");
                    var low=pixels();m.Opacity=98;UI.ApplyLook(p);var high=pixels();
                    Func<byte[],long> alpha=a=>a.Where((v,j)=>j%4==3).Sum(x=>(long)x);
                    Check(alpha(high)>alpha(low)+420L*240*30,"dark theme "+i+" glass opacity changes rendered alpha");
                    m.Opacity=64;m.Blur=48;UI.ApplyLook(p);var glow=pixels();
                    Check(!glow.SequenceEqual(low),"dark theme "+i+" soft-light setting changes rendered pixels");
                    variants.Add(glow);
                    var hero=Paint(new Horizon(),420,76);var hp=new byte[420*76*4];hero.CopyPixels(hp,420*4,0);heroFrames.Add(hp);
                    m.Glass=false;UI.ApplyLook(p);
                    Check(!UI.HasGlass&&frost.Visibility==Visibility.Collapsed&&UI.B("#101B30").Color.A==255,
                        "dark theme "+i+" can restore opaque original material");
                    m.Glass=true;m.Accent=i==0?"#E3A655":UI.ThemeDefaultAccents[i];UI.ApplyLook(p);
                }
                for(int i=0;i<variants.Count;i++)for(int j=i+1;j<variants.Count;j++){
                    Check(!variants[i].SequenceEqual(variants[j]),"theme materials "+i+" and "+j+" render distinct pixels");
                    Check(!heroFrames[i].SequenceEqual(heroFrames[j]),"hero artwork "+i+" and "+j+" render distinct pixels");
                }
                var clone=Files.Validate(p.Clone());Check(UI.Material(clone,0).Accent=="#E3A655"&&UI.Material(clone,1).Accent==UI.ThemeDefaultAccents[1]&&
                    clone.Accent=="#B72F65"&&clone.GlassOpacity==64&&clone.Blur==48,"per-theme accent and material preferences do not modify crystal or other themes");
                p.Theme=3;UI.ApplyLook(p);Check(pixels().SequenceEqual(crystal),"switching or editing dark material leaves crystal rendering pixel-identical");
            }finally{UI.ApplyLook(previous);}
        }
        static void StorageChecks(){
            SoftLightChecks();ThemeMaterialChecks();
            var random=new Random(27);var cycle=new Prefs{Theme=3};
            Check(!BootTheme.Apply(cycle,true,"login1",random)&&cycle.Theme==3,"random theme disabled by default");
            BootTheme.SetEnabled(cycle,true,"login0");
            Check(!BootTheme.Apply(cycle,true,"login0",random)&&!BootTheme.Apply(cycle,false,"login1",random),"enabling or ordinary restart in same session does not shuffle");
            var chosen=new HashSet<int>();
            for(int bootIndex=1;bootIndex<=UI.Themes.Length;bootIndex++){
                int former=cycle.Theme;
                Check(BootTheme.Apply(cycle,true,"login"+bootIndex,random)&&cycle.Theme!=former&&chosen.Add(cycle.Theme),"new login selects different unvisited theme "+bootIndex);
                int selected=cycle.Theme;
                Check(!BootTheme.Apply(cycle,true,"login"+bootIndex,random)&&cycle.Theme==selected,"repeated startup in same login preserves theme "+bootIndex);
            }
            string nextLogin="login"+(UI.Themes.Length+1);
            int last=cycle.Theme;Check(chosen.Count==UI.Themes.Length&&BootTheme.Apply(cycle,true,nextLogin,random)&&cycle.Theme!=last,"all styles visited per shuffled bag without repeat");
            var persisted=Files.Validate(cycle.Clone());
            Check(persisted.RandomThemeOnLogin&&persisted.ThemeLoginKey==nextLogin&&persisted.ThemeShuffle.SequenceEqual(cycle.ThemeShuffle)&&persisted.LastLoginTheme==cycle.LastLoginTheme,"startup shuffle persists in preferences");
            string key=BootTheme.CurrentLoginKey();
            Check(!String.IsNullOrEmpty(key)&&key==BootTheme.CurrentLoginKey(),"Windows logon identity stable across repeated reads");
            BootTheme.SetEnabled(cycle,false,nextLogin);
            Check(!BootTheme.Apply(cycle,true,"anotherLogin",random),"disable startup shuffle keeps selected theme");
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
            foreach(Fx key in new[]{Fx.Snow,Fx.Stars,Fx.Petals,Fx.Fireflies,Fx.Aurora,Fx.Particles,Fx.Silk,Fx.Rain,Fx.Bubbles}){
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
            w.Look(h.P.Theme,2);Check(!Motion.Enabled,"disable all via global animation control");
            w.Look(h.P.Theme,0);Check(h.P.Has(Fx.Snow)&&h.P.Has(Fx.Petals),"restore global animation without clearing effect selections");
            for(int theme=0;theme<UI.Themes.Length;theme++){
                h.P.Theme=theme;
                // deliberately customize every theme, then restore just the selected one.
                h.P.Accent="#B72F65";h.P.GlassOpacity=64;h.P.Blur=48;
                foreach(int n in UI.MaterialThemes){var m=UI.Material(h.P,n);m.Glass=false;m.Accent="#AB42CD";m.Opacity=98;m.Blur=0;}
                h.P.AudioStyle=2;h.P.GlobalMotionSpeed=60;
                UI.ApplyLook(h.P);w.TabForTest(1);layout();
                var expected=h.P.Clone();
                if(theme==3){expected.Accent="#2562D6";expected.GlassOpacity=82;expected.Blur=24;}
                else{
                    var m=UI.Material(expected,theme);m.Glass=true;m.Accent=UI.ThemeDefaultAccents[theme];
                    m.Opacity=UI.DefaultOpacity[theme];m.Blur=UI.DefaultBlur[theme];
                }
                var reset=LogicalTreeHelper.FindLogicalNode(root,"ThemeResetButton") as Button;
                Check(reset!=null&&reset.IsEnabled,"theme "+theme+" reset button present and enabled even with opaque material");
                if(reset!=null)reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                layout();
                Check(Json.Write(h.P)==Json.Write(expected)&&Json.Write(Files.Validate(h.P.Clone()))==Json.Write(Files.Validate(expected.Clone())),
                    "theme "+theme+" reset restores only its defaults, preserving every other preference");
                Check(UI.AccentHex==UI.MaterialAccent(expected,theme)&&UI.HasGlass&&
                    UI.OpacitySetting==UI.DefaultOpacity[theme]&&UI.BlurSetting==UI.DefaultBlur[theme],
                    "theme "+theme+" reset immediately applies default rendering");
            }
            h.P.Theme=5;UI.ApplyLook(h.P);
            h.P.Categories.AddRange(Enumerable.Range(1,9).Select(n=>"分类"+n));
            w.Navigate("设置");layout();
            Check(w.NavScrollForTest.ScrollableHeight<1,"standard ten categories fit in the compact sidebar without a scrollbar");
            var foot=w.NavFooterForTest.Children.OfType<Button>().ToArray();
            Check(foot.Length==3&&foot.All(b=>b.ActualHeight>=30)&&foot.Last().ToolTip.ToString()=="设置","fixed footer holds all three accessible actions");
            h.P.Categories.AddRange(Enumerable.Range(10,25).Select(n=>"分类"+n));
            w.Navigate("设置");layout();
            var navBar=w.NavScrollForTest.Template.FindName("PART_VerticalScrollBar",w.NavScrollForTest) as System.Windows.Controls.Primitives.ScrollBar;
            Console.WriteLine("SIDEBAR scroll="+w.NavScrollForTest.ScrollableHeight+" bar="+(navBar==null?"null":navBar.ActualWidth.ToString())+" style="+(navBar!=null&&navBar.Style==Application.Current.FindResource("NavScrollBar")));
            Check(w.NavScrollForTest.ScrollableHeight>100&&navBar!=null&&navBar.ActualWidth<=8.5,
                "additional categories get a slim, usable scrollbar");
            w.NavScrollForTest.ScrollToBottom();layout();
            Check(w.NavScrollForTest.VerticalOffset>0&&w.NavFooterForTest.Children.OfType<Button>().Last().IsEnabled,"long sidebar can scroll; footer remains enabled");
            foreach(int t in UI.ThemeOrder){
                h.P.Theme=t;UI.ApplyLook(h.P);
                var quiet=((SolidColorBrush)Application.Current.Resources["XYNavThumb"]).Color;
                var hover=((SolidColorBrush)Application.Current.Resources["XYNavHover"]).Color;
                Check(quiet.A<hover.A&&quiet.R==hover.R&&quiet.G==hover.G&&quiet.B==hover.B,"theme "+t+" sidebar scrollbar follows accent with lower idle contrast");
            }
            h.P.Theme=3;UI.ApplyLook(h.P);w.TabForTest(1);layout();
            var opener=LogicalTreeHelper.FindLogicalNode(root,"CustomColorPickerButton") as Button;
            Check(opener!=null&&opener.IsEnabled,"custom accent opens visual picker from settings");
            string before=h.P.Accent;var other=UI.Material(h.P,5).Accent;
            opener.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            var picker=LogicalTreeHelper.FindLogicalNode(root,"ColorPickerPanel") as ColorPicker;
            Check(picker!=null&&picker.Valid&&picker.Selected==before,"picker initializes with current theme accent");
            picker.Hue.ChooseNormalized(.5,0);picker.Plane.ChooseNormalized(.8,.2);
            Check(picker.Selected!=before&&h.P.Accent==before,"dragging hue and plane updates preview only");
            picker.HexInput.Text="#BAD";Check(!picker.Valid&&!picker.SaveButton.IsEnabled,"invalid incomplete HEX cannot be saved");
            picker.HexInput.Text="34aabb";Check(picker.Valid&&picker.Selected=="#34AABB","optional HEX updates picker and normalizes value");
            picker.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.Accent==before&&LogicalTreeHelper.FindLogicalNode(root,"ColorPickerPanel")==null,"cancel leaves original accent untouched");
            opener=LogicalTreeHelper.FindLogicalNode(root,"CustomColorPickerButton") as Button;
            opener.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            picker=LogicalTreeHelper.FindLogicalNode(root,"ColorPickerPanel") as ColorPicker;
            picker.HexInput.Text="#35C1B5";picker.SaveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.Accent=="#35C1B5"&&UI.Material(h.P,5).Accent==other&&UI.AccentHex=="#35C1B5","apply immediately updates only the current theme");
            foreach(var hex in new[]{"#FFFFFF","#000000","#FF0000","#00FF00","#0000FF","#35C1B5","#CDE0F2"}){
                var c=UI.Parse(hex);var hsv=ColorPicker.ToHsv(c);Check(ColorPicker.Hsv(hsv[0],hsv[1],hsv[2])==c,"HSV round-trip "+hex);
            }
            w.TabForTest(0);layout();
            var hideSwitch=LogicalTreeHelper.FindLogicalNode(root,"HideOnLaunchSwitch") as Button;
            bool originalHide=h.P.HideOnLaunch;
            Check(hideSwitch!=null&&hideSwitch.IsEnabled,"auto collapse after app launch switch is easily accessible in settings");
            hideSwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.HideOnLaunch!=originalHide&&h.P.Clone().HideOnLaunch==h.P.HideOnLaunch,"auto collapse switch toggles and preserves preference");
            hideSwitch=LogicalTreeHelper.FindLogicalNode(root,"HideOnLaunchSwitch") as Button;
            hideSwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.HideOnLaunch==originalHide,"auto collapse switch can restore original choice");
            w.Navigate("灵动岛");layout();
            var example=LogicalTreeHelper.FindLogicalNode(root,"IslandExampleToggle") as Button;
            var clock=LogicalTreeHelper.FindLogicalNode(root,"IslandExampleClock") as IslandFace;
            var music=LogicalTreeHelper.FindLogicalNode(root,"IslandExamplePlayer") as IslandFace;
            Check(example!=null&&clock!=null&&music!=null&&clock.Expanded&&music.PlayerVisible,"island shortcut opens the themed preview");
            example.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(!clock.Expanded&&!music.Expanded&&!h.P.IslandEnabled&&h.Island==null,"preview collapses both examples without enabling a desktop window");
            example.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(clock.Expanded&&music.PlayerVisible,"preview restores both expanded panels");
            var sizeSlider=LogicalTreeHelper.FindLogicalNode(root,"IslandScaleSlider") as Slider;
            var autoSize=LogicalTreeHelper.FindLogicalNode(root,"IslandScaleAuto") as Button;
            var sizeHint=LogicalTreeHelper.FindLogicalNode(root,"IslandDimensions") as TextBlock;
            Check(sizeSlider!=null&&sizeHint!=null&&autoSize!=null&&h.P.IslandScale==0&&w.Fits,
                "island size controls and both preview faces fit in settings");
            var originalSize=sizeSlider.Value;
            sizeSlider.Value=115;layout();
            var clockWidth=clock.TransformToAncestor(root).TransformBounds(new Rect(clock.RenderSize)).Width;
            sizeSlider.Value=150;layout();
            var large=clock.TransformToAncestor(root).TransformBounds(new Rect(clock.RenderSize));
            var second=music.TransformToAncestor(root).TransformBounds(new Rect(music.RenderSize));
            Check(h.P.IslandScale==150&&Files.Validate(h.P.Clone()).IslandScale==150&&!h.P.IslandEnabled&&h.Island==null&&
                w.Fits&&large.Width>clockWidth*1.28&&large.Right<second.Left&&Math.Abs(large.Width-second.Width)<1&&sizeHint.Text.Contains("手动"),
                "size slider changes both previews proportionally without overlap or enabling the island");
            autoSize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.IslandScale==0&&sizeSlider.Value==originalSize&&sizeHint.Text.Contains("跟随屏幕")&&w.Fits,
                "restore automatic scale and current display dimensions in the existing page");
            foreach(int mode in new[]{1,2,0}){
                ((Button)LogicalTreeHelper.FindLogicalNode(root,"IslandExpand"+mode)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
                Check(h.P.Clone().IslandExpandMode==mode&&!h.P.IslandEnabled,"island expansion choice is independent of visibility "+mode);
            }
            var islandSwitch=LogicalTreeHelper.FindLogicalNode(root,"IslandSwitch") as Button;
            Check(islandSwitch!=null&&!h.P.IslandEnabled,"island switch is present in settings");
            islandSwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.IslandEnabled&&h.Island==null&&h.P.IslandMedia,"demo can toggle island without opening a real window");
            ((Button)LogicalTreeHelper.FindLogicalNode(root,"IslandSwitch")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(!h.P.IslandEnabled,"island switch can restore original choice");
            ((Button)LogicalTreeHelper.FindLogicalNode(root,"IslandThemeLink")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            var startupSwitch=LogicalTreeHelper.FindLogicalNode(root,"StartupRandomThemeSwitch") as Button;
            int savedTheme=h.P.Theme;
            Check(startupSwitch!=null&&startupSwitch.IsEnabled,"startup random theme switch exists in settings");
            startupSwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(h.P.RandomThemeOnLogin&&h.P.Theme==savedTheme&&!String.IsNullOrEmpty(h.P.ThemeLoginKey),"enable startup shuffle without immediately replacing active look");
            startupSwitch=LogicalTreeHelper.FindLogicalNode(root,"StartupRandomThemeSwitch") as Button;
            startupSwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
            Check(!h.P.RandomThemeOnLogin&&h.P.Theme==savedTheme,"turning off startup shuffle preserves active look");
            w.Navigate("分类管理");layout();
            var mainBar=w.MainScrollForTest.Template.FindName("PART_VerticalScrollBar",w.MainScrollForTest) as System.Windows.Controls.Primitives.ScrollBar;
            Check(w.MainScrollForTest.ScrollableHeight>100&&mainBar!=null&&mainBar.ActualWidth<=8.5&&mainBar.Style==Application.Current.FindResource("MainScrollBar"),
                "long category manager content uses matching slim scrollbar");
            var mainThumb=mainBar.Template.FindName("mainDrag",mainBar) as System.Windows.Controls.Primitives.Thumb;
            var pill=mainThumb==null?null:mainThumb.Template.FindName("pill",mainThumb) as Border;
            Check(pill!=null&&pill.ActualWidth<=3.5,"main scrollbar idle pill is three DIP wide");
            w.MainScrollForTest.ScrollToBottom();layout();
            Check(w.MainScrollForTest.VerticalOffset>100,"main page can scroll to bottom while preserving nav");
            foreach(int t in UI.ThemeOrder){
                h.P.Theme=t;UI.ApplyLook(h.P);
                var quiet=((SolidColorBrush)Application.Current.Resources["XYMainThumb"]).Color;
                var hover=((SolidColorBrush)Application.Current.Resources["XYMainHover"]).Color;
                Check(quiet.A<hover.A&&quiet.R==hover.R&&quiet.G==hover.G&&quiet.B==hover.B,"theme "+t+" main content scrollbar follows accent");
            }
            w.EndTest();h.Dispose();
        }
        static void DeltaChecks(){
            // The catalog intentionally rejects games under AppData\Local\Temp.
            // Keep these non-executable scan fixtures in the build tree even when
            // long profile backups use a shorter temporary root.
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview","delta-"+Path.GetRandomFileName());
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
        static void ReleaseChecks(){
            string basePath="https://github.com/SHENGYIDUAN520/XingyuDesk/releases/tag/";
            Check(ReleaseChecker.StableVersion("v1.10.0")=="1.10.0"&&ReleaseChecker.StableVersion("1.2.3")=="1.2.3"&&
                ReleaseChecker.Newer("1.10.0","1.2.2")&&!ReleaseChecker.Newer("1.2.2","1.2.2")&&!ReleaseChecker.Newer("1.2.1","1.2.2"),
                "numeric release versions compare correctly without lexical mistakes");
            Check(ReleaseChecker.RedirectVersion(basePath+"v1.2.2")=="1.2.2"&&
                ReleaseChecker.RedirectVersion("/SHENGYIDUAN520/XingyuDesk/releases/tag/v1.2.2")=="1.2.2",
                "accept only official stable GitHub release redirect");
            Check(new[]{"https://example.org/SHENGYIDUAN520/XingyuDesk/releases/tag/v9.0.0","http://github.com/SHENGYIDUAN520/XingyuDesk/releases/tag/v9.0.0",
                "https://github.com/another/repo/releases/tag/v9.0.0",basePath+"v1.2.3-beta",basePath+"v9.0.0?anything=1",
                "https://github.com@evil.example/SHENGYIDUAN520/XingyuDesk/releases/tag/v9.0.0"}.All(x=>ReleaseChecker.RedirectVersion(x)==""),
                "reject foreign hosts, repositories, non-HTTPS, prerelease tags and query strings");
            var now=new DateTime(2026,12,28,6,0,0,DateTimeKind.Utc);
            Check(ReleaseChecker.Due(0,now,false)&&ReleaseChecker.Due(now.AddDays(-1).Ticks,now,false)&&
                !ReleaseChecker.Due(now.AddHours(-23).Ticks,now,false),"automatic check is at most once per 24 hours");
            Check(ReleaseChecker.Due(now.AddSeconds(-10).Ticks,now,true)&&!ReleaseChecker.Due(now.AddSeconds(-9).Ticks,now,true)&&
                ReleaseChecker.Due(now.AddDays(2).Ticks,now,false),"manual check bounded by cooldown, clock rollback cannot stall checks");
            var p=Files.Validate(new Prefs{UpdateLatestVersion="http://evil",UpdateNotifiedVersion="v1.2.2",UpdateAttemptUtc=-9,UpdateCheckedUtc=DateTime.MaxValue.Ticks});
            Check(p.UpdateLatestVersion==""&&p.UpdateNotifiedVersion=="1.2.2"&&p.UpdateAttemptUtc==0&&p.UpdateCheckedUtc==0,
                "repair malformed update-cache values safely");
            Check(new Prefs().AutoUpdateCheck&&!new Prefs{AutoUpdateCheck=false}.Clone().AutoUpdateCheck,
                "automatic update preference is preserved and may be disabled");
            p.UpdateLatestVersion=Files.Version;
            Check(ReleaseChecker.Status(p,true).Contains("正在")&&ReleaseChecker.Status(p,false).Contains("已是最新"),
                "check progress and equal current version statuses");
            p.UpdateLatestVersion="99.0.0";
            Check(ReleaseChecker.Status(p,false).Contains("发现更新 v99.0.0"),"new version displayed explicitly");
            p.UpdateCheckFailed=true;
            Check(ReleaseChecker.Status(p,false).Contains("检查失败")&&!ReleaseChecker.Status(p,false).Contains("已是最新"),
                "offline check does not falsely claim latest");
        }
        static void More(){
            StorageChecks();PortableProfileChecks();Identities();Compatibility();CacheAndScreens();AnimationChecks();EffectChecks();Lists();StudioChecks();
            InstanceChecks();LoginChecks();ShelfChecks();GroupedDockChecks();IslandChecks();DockMotionChecks();GlobalMotionChecks();AudioChecks();ReleaseChecks();StoreChecks();WatcherChecks();DeltaChecks();
            WidgetChecks();
        }
    }
}
