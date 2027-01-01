using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Collections.Generic;
using Path=System.IO.Path;

namespace Xingyu {
    partial class Library {
        internal void ExampleClock(){
            if(clockText!=null)clockText.Text="20:36";
            if(dateText!=null)dateText.Text="8 月 12 日    星期三";
        }
        internal void ExampleSearch(string text){query.Text=text;FlushSearch();}
        internal void ExampleFilter(string name){gameFilter=name;Rebuild(false);}
        internal int ResultCount {get{return current.Count;}}
        internal bool Fits{get{return scroller.ExtentHeight<=scroller.ViewportHeight+1;}}
        internal void Look(int scheme,int level){ChangeAppearance(scheme,level);}
    }
    // Running this entry point uses only invented records, in-memory glyphs and an isolated path.
    // It never calls Hub.Start, machine-wide discovery, startup registration or desktop controls.
    partial class Preview {
        static string target=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview");
        static bool render;
        static int tests;
        static void Check(bool pass,string name) {
            if(!pass)throw new InvalidOperationException("FAILED: "+name);
            Console.WriteLine("PASS "+name);tests++;
        }
        static RenderTargetBitmap Paint(FrameworkElement root,double w,double h){
            root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            root.UpdateLayout();
            var result=new RenderTargetBitmap((int)Math.Ceiling(w),(int)Math.Ceiling(h),96,96,PixelFormats.Pbgra32);
            result.Render(root);return result;
        }
        static void Save(BitmapSource bmp,string name){
            if(!render)return;
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(target,name+".png")))encoder.Save(file);
        }
        static ImageSource SampleIcon(int number,bool game,string symbol){
            string[] a={"#5CE8BA","#47D9FF","#FFA068","#AA94FF","#FF95B3","#6BD7FF","#61A4FF","#CD92FC","#6BE6EC","#FFA86E","#A6A2FF","#84EBB9"};
            string[] b={"#00A780","#415CE1","#EB4858","#5A50CB","#D8338D","#1179EE","#4E44D1","#823BDD","#007FA3","#E95B24","#483ECE","#1A9574"};
            int t=number%a.Length;
            var tile=UI.Size(UI.Box(null,null,game?22:25),96,96);
            tile.Background=UI.Gradient(a[t],b[t],59);
            var glow=UI.Box(null,null,24);glow.Background=UI.Gradient("#40FFFFFF","#00FFFFFF",115);
            var symbolArt=UI.Glyph(symbol,48,"#FFFFFF");
            var layers=UI.Layers(glow);
            if(game){
                var art=new Canvas{Width=96,Height=96,Clip=new RectangleGeometry(new Rect(0,0,96,96),22,22)};
                var sun=new Ellipse{Width=30,Height=30,Fill=UI.B("#FEFFE0")};
                int variant=number%3;
                Canvas.SetLeft(sun,18+variant*15);Canvas.SetTop(sun,13+variant*4);art.Children.Add(sun);
                var ridge=new System.Windows.Shapes.Path{Data=Geometry.Parse(variant==1?"M 0,61 L 25,33 L 61,62 L 78,42 L 96,50 V 96 H 0Z":"M 0,49 L 38,64 L 67,34 L 96,58 V 96 H 0 Z"),Fill=UI.B("#8A201343")};
                art.Children.Add(ridge);
                art.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(variant==0?"M 0,62 L 27,47 L 61,76 L 96,64 V 96 H 0 Z":"M 0,68 L 18,57 L 30,61 L 46,53 L 71,73 L 96,53 V 96 H 0 Z"),Fill=UI.B("#DE151F42")});
                art.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 15,20 l 2,6 6,2 -6,2 -2,6 -2,-6 -6,-2 6,-2 Z M 76,10 l 1,4 4,1 -4,1 -1,4 -1,-4 -4,-1 4,-1 Z"),Fill=Brushes.White});
                layers.Children.Add(art);
            }else layers.Children.Add(symbolArt);
            tile.Child=layers;
            return Paint(tile,96,96);
        }
        static void Populate(Hub hub){
            var p=hub.P;
            string[] names={"涟漪","海岸浏览器","闪映","微光笔记","唱片机","轻舟云盘","星图工坊","方格",
                "萤火聊天","山岚文档","云端相册","潮汐终端","暮色画板","远山日历","风向标","玻璃便签",
                "深空通讯","新页浏览器","漫游电台","岩石编辑器","织云","曲线手柄","立体音场","星图代码","秒表","镜面相机","磁盘空间","航线会议","风车播放器","速记"};
            string[] cats={Groups.Chat,Groups.Web,Groups.Media,Groups.Work,Groups.Media,Groups.Cloud,Groups.Development,Groups.Play,
                Groups.Chat,Groups.Work,Groups.Cloud,Groups.Development,Groups.Work,Groups.Work,Groups.Device,Groups.Work,
                Groups.Chat,Groups.Web,Groups.Media,Groups.Work,Groups.Cloud,Groups.Play,Groups.Device,Groups.Development,Groups.System,Groups.Media,Groups.System,Groups.Chat,Groups.Media,Groups.Work};
            string[] games={"微光航行","砂海快车","北方群岛","低重力计划","星桥夜话","走进深林","晨星小径","风暴回廊","海平面之外","远航日志","夏日冰原","暮色山脉"};
            string[] icons={UI.Symbol(Groups.Chat),UI.Symbol(Groups.Web),UI.Launch,UI.Edit,"\uE8D6","\uE753","\uE943",UI.Apps,
                "\uE8BD","\uE8A5","\uEB9F","\uE756","\uE790","\uE787","\uE81E","\uE70B"};
            string[] sources={"Steam","本地","Epic","Xbox","WeGame","Steam","本地","GOG","Steam","本地","Epic","Steam"};
            hub.Data.Scanned=new DateTime(2026,8,12,20,34,0,DateTimeKind.Local);
            for(int i=0;i<names.Length+games.Length;i++){
                bool game=i>=names.Length;int j=i-names.Length;
                string id="sample-"+i;
                var item=new Entry{Id=id,Icon=id,Name=game?games[j]:names[i],Category=game?Groups.Game:cats[i],
                    Source="示例数据",Platform=game?sources[j]:"",Date=hub.Data.Scanned.Ticks-i*100};
                hub.Data.Entries.Add(item);
                Icons.Images[id]=(BitmapSource)SampleIcon(i,game,icons[i%icons.Length]);
                if(i<8)p.Pins.Add(id);
                if(i==9||i==12||i==19||j==0||j==3)p.Stars.Add(id);
                if(i>=8&&i<16)p.Recent[id]=DateTime.Today.AddDays(-1).AddMinutes(1200-i*9).Ticks;
            }
            p.PinsSet=true;p.Update(hub.Data);
        }
        static void Inspect(){
            var p=Json.Read<Prefs>("{\"Schema\":1,\"Pins\":[\"sample\"],\"PinsSet\":true}");
            Check(p.Theme==0&&p.MotionLevel==0&&p.Pins.Single()=="sample","1.0 preferences load");
            p.Theme=300;p.MotionLevel=-1;UI.ApplyLook(p);
            Check(p.Theme==0&&p.MotionLevel==0,"appearance range checks");
            Check(!new Prefs().CleanDesktop,"first launch keeps desktop icons");
            Check(Groups.Classify("Sun Browser","sun.exe","",false)==Groups.Web,"browser category");
            Check(Groups.Classify("Aster","Aster.exe","",true)==Groups.Game,"game category");
            Check(Groups.Classify("Steam","steam.exe","",true)==Groups.Play,"launchers separated from games");
            Check(TextKey.Initials("星屿桌面")=="xyzm","Chinese initial search");
            Check(Shelf.Weight(0)==1&&Shelf.Weight(1)>.2&&Shelf.Weight(2)<.001&&Shelf.Weight(1)==Shelf.Weight(-1),"symmetric dock falloff");
            Check(Hub.Command(new Entry{Id="steam:123",Link="steam://rungameid/123"}).FileName=="steam://rungameid/123","Steam launch mapping");
            bool rejected=false;
            try{Hub.Command(new Entry{Id="steam:123",Link="steam://rungameid/321"});}catch(FileNotFoundException){rejected=true;}
            Check(rejected,"invalid link mismatch");
            var h=new Hub(true){DesktopHidden=true,Hotkey="Ctrl + Alt + 空格",Ready=true};
            Populate(h);
            var window=new Library(h);h.Window=window;
            var root=(FrameworkElement)window.Content;window.Content=null;
            Action<string,string> page=delegate(string name,string image){
                window.Navigate(name);window.ExampleClock();
                Save(Paint(root,window.Width,window.Height),image);
            };
            page("首页","home");Check(window.Fits&&h.Pins.Count==8,"home layout");
            page("全部应用","apps");Check(window.ResultCount==30,"category list");
            window.ExampleSearch("wgbj");Check(window.ResultCount==1,"initials in search view");
            window.ExampleSearch("noMatchesHere");Check(window.ResultCount==0,"empty search view");
            page("游戏库","games");Check(window.ResultCount==12,"all platforms");
            window.ExampleFilter("Steam");Check(window.ResultCount==4,"platform filter");
            page("我的收藏","favorites");Check(window.ResultCount==5,"favorites");
            page("最近打开","recent");Check(window.ResultCount==8,"recent list");
            page("设置","settings");
            page("特效中心","effects");
            foreach(var name in new[]{"启动栏","安装清单","分类管理","扫描目录","已隐藏"})page(name,"layout-"+name);
            foreach(int index in UI.MaterialThemes){
                h.P.Theme=index;UI.ApplyLook(h.P);
                page("首页","look-"+index);
                Check(UI.Theme==index&&UI.B(UI.Blue).Color==UI.Tint(UI.Blue,index),"live theme "+index);
            }
            window.Navigate("设置");window.Look(2,2);
            Check(!Motion.Enabled&&UI.Theme==2&&h.P.Clone().Theme==2&&h.P.Clone().MotionLevel==2,"motion off persists");
            window.Look(1,1);Check(!Motion.Full&&UI.Theme==1,"reduced motion");
            window.Look(0,0);
            h.P.Theme=3;UI.ApplyLook(h.P);
            var dock=new Shelf(h);h.Dock=dock;
            var view=(FrameworkElement)dock.Content;dock.Content=null;
            foreach(int size in new[]{0,2,1}){
                h.P.Size=size;dock.RefreshShelf();
                Save(Paint(view,dock.Width,dock.Height),"dock-"+size);
                Check(dock.Width<1200&&dock.Height<150&&view.ActualWidth>400,"dock layout "+size);
            }
            if(render){Frames(dock,view);Showcase.Export(target);}
            h.Dispose();
        }
        static void ThemePreview(){
            render=true;Directory.CreateDirectory(target);
            var h=new Hub(true);Populate(h);h.P.MotionLevel=2;
            var window=new Library(h);h.Window=window;var root=(FrameworkElement)window.Content;window.Content=null;
            for(int i=0;i<UI.Themes.Length;i++){
                h.P.Theme=i;UI.ApplyLook(h.P);window.TabForTest(1);window.ExampleClock();
                var backdrop=UI.Layers(root);backdrop.Background=new LinearGradientBrush(Color.FromRgb(249,205,201),Color.FromRgb(126,164,201),48);
                Save(Paint(backdrop,window.Width,window.Height),"material-theme-"+i);
                backdrop.Children.Remove(root);
                window.Navigate("首页");window.ExampleClock();var home=UI.Layers(root);home.Background=new LinearGradientBrush(Color.FromRgb(249,205,201),Color.FromRgb(126,164,201),48);
                Save(Paint(home,window.Width,window.Height),"material-home-"+i);home.Children.Remove(root);
            }
            h.Dispose();Console.WriteLine("Synthetic theme previews written.");
        }
        static void Frames(Shelf dock,FrameworkElement view){
            string frames=Path.Combine(target,"frames");Directory.CreateDirectory(frames);
            double w=dock.Width+52,h=dock.Height+56;
            var field=UI.Layers(view);view.VerticalAlignment=VerticalAlignment.Center;
            view.HorizontalAlignment=HorizontalAlignment.Center;view.Width=dock.Width-36;
            view.Height=dock.Height-44;
            field.Background=UI.Gradient("#101B32","#1B2548",14);
            for(int n=0;n<66;n++){
                double part=Math.Max(0,Math.Min(1,(n-4)/55d));
                double x=8*57*(.5-.5*Math.Cos(Math.PI*part));
                dock.PointAt(part<=0||part>=1?-1:x,true);
                var result=Paint(field,w,h);
                Save(result,"frames/frame-"+n.ToString("000"));
            }
        }
        [STAThread]public static int Main(string[] args){
            try{
                if(args.Length>=2&&args[0]=="signal-test")return SendTestCommand(args);
                if(args.Length==1&&args[0]=="login-inspect"){InspectLogin();return 0;}
                if(args.Contains("release-probe")){Console.WriteLine("Official latest stable tag: "+ReleaseChecker.QueryLatest());return 0;}
                if(args.Contains("audio-probe")){
                    Files.Data=Path.Combine(target,"audio-probe-"+Guid.NewGuid().ToString("N"));
                    using(var feed=new AudioSpectrum()){
                        var sw=System.Diagnostics.Stopwatch.StartNew();
                        while(!feed.Connected&&sw.ElapsedMilliseconds<5000)System.Threading.Thread.Sleep(50);
                        bool connected=feed.Connected;bool signal=false;
                        for(int n=0;n<20&&connected;n++){signal|=feed.Levels.Any(x=>x>.1);System.Threading.Thread.Sleep(50);}
                        Console.WriteLine("Playback endpoint connected="+connected+", level mode="+feed.MeterOnly+", active audio="+signal);return connected?0:3;
                    }
                }
                render=args.Contains("render");
                // Leave room for atomic profile backups on legacy MAX_PATH builds.
                // Only isolated regression data moves. Rendered previews keep their usual path.
                if(args.Length==1&&args[0]=="test"&&target.Length>80){
                    var shorter=Path.Combine(Path.GetTempPath(),"XingyuDesk-"+Path.GetRandomFileName());
                    if(shorter.Length<target.Length)target=shorter;
                }
                if(render)Directory.CreateDirectory(target);
                Files.Data=Path.Combine(target,"isolated-"+Guid.NewGuid().ToString("N"));
                if(args.Length==1&&args[0]=="login-checks"){
                    LoginChecks();Console.WriteLine("Passed "+tests+" login checks.");return 0;
                }
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                if(args.Contains("widget-checks")||args.Contains("widget-probe")||args.Contains("widget-preview")||
                    args.Contains("weather-live")||args.Contains("widget-coexistence")||args.Contains("widget-demo")){
                    UI.Start();
                    if(args.Contains("widget-checks"))WidgetChecks();
                    else if(args.Contains("widget-probe"))WidgetProbe();
                    else if(args.Contains("weather-live"))WeatherLive();
                    else if(args.Contains("widget-coexistence"))WidgetCoexistence();
                    else if(args.Contains("widget-demo"))WidgetDemo();
                    else WidgetPreview();
                    Console.WriteLine("Passed "+tests+" widget checks.");app.Shutdown();return 0;
                }
                if(args.Contains("scene-real-probe")){UI.Start();SceneRealProbe(args.Contains("stress"));app.Shutdown();return 0;} if(args.Contains("studio-preview")){UI.Start();StudioPreview();app.Shutdown();return 0;}
                if(args.Contains("folder-preview")){UI.Start();DockFolderPreview();app.Shutdown();return 0;}
                if(args.Contains("folder-checks")){UI.Start();GroupedDockChecks();app.Shutdown();return 0;}
                if(args.Contains("folder-demo")){UI.Start();DockDemo();app.Shutdown();return 0;}
                if(args.Contains("folder-probe")){UI.Start();DockFolderProbe();app.Shutdown();return 0;}
                if(args.Contains("clock-probe")){UI.Start();ClockProbe();app.Shutdown();return 0;}
                if(args.Contains("studio-checks")){UI.Start();StudioChecks();app.Shutdown();return 0;}
                if(args.Contains("island-probe")){UI.Start();IslandNativeChecks();app.Shutdown();return 0;}
                if(args.Contains("island-themes")){UI.Start();render=true;Directory.CreateDirectory(target);IslandGallery();app.Shutdown();return 0;}
                if(args.Contains("island-preview")){UI.Start();render=true;Directory.CreateDirectory(target);IslandChecks();app.Shutdown();return 0;}
                UI.Start();if(args.Contains("launch-cue-probe")){LaunchCueProbe();app.Shutdown();return 0;}if(args.Contains("theme-preview")){ThemePreview();app.Shutdown();return 0;} if(args.Contains("global-motion-probe")){GlobalMotionProbe();app.Shutdown();return 0;} if(args.Contains("menu-target")){MenuTarget();return 0;} if(args.Contains("menu-cross-probe")){MenuCrossProbe();app.Shutdown();return 0;} if(args.Contains("menu-probe")){MenuProbe();app.Shutdown();return 0;} Check(!((Style)app.TryFindResource(typeof(ContextMenu))).Setters.OfType<Setter>().First(s=>s.Property==ContextMenu.StaysOpenProperty).Value.Equals(true),"context menu outside click style");Inspect();Console.WriteLine("Original suite: "+tests+" passed.");More();
                Console.WriteLine("Passed "+tests+" checks.");app.Shutdown();return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
