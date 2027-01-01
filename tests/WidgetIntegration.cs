using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Screen=System.Windows.Forms.Screen;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    sealed partial class WidgetWindow {
        internal bool RefreshDuringMove(){
            grip=(FrameworkElement)LogicalTreeHelper.FindLogicalNode(this,"WidgetHandle");
            before=bounds;start=new Point();
            int draws=Draws;
            DragTo(new Point(-80,30));
            var moved=bounds;
            module.Refresh();module.Refresh();
            bool held=grip!=null&&dragging&&moved!=before&&bounds==moved&&Draws==draws;
            EndDrag(false);
            return held&&Draws==draws+1&&bounds==before;
        }
    }

    partial class Preview {
        [DllImport("user32.dll",EntryPoint="GetWindow")]static extern IntPtr WidgetNeighbour(IntPtr h,int command);
        static bool WidgetAbove(IntPtr own,IntPtr background){
            for(int i=0;i<512&&background!=IntPtr.Zero;i++){
                background=WidgetNeighbour(background,3);
                if(background==own)return true;
            }
            return false;
        }
        // A fully transparent, non-interactive test window exercises the same
        // IsZoomed and DWM coverage path as a maximized app. No other app is moved.
        static void CheckMonitorCover(Hub h,Screen screen,bool visible){
            var board=h.Widgets;var work=screen.WorkingArea;
            // Window.Show disallows ShowActivated=false together with Maximized.
            // Create our own initially hidden, maximized transparent HWND instead.
            var options=new HwndSourceParameters("星屿 · 遮挡验证",work.Width,work.Height){
                PositionX=work.Left,PositionY=work.Top,UsesPerPixelOpacity=true,
                WindowStyle=unchecked((int)0x81000000), // WS_POPUP | WS_MAXIMIZE
                ExtendedWindowStyle=DesktopLayer.StyleMask
            };
            using(var cover=new HwndSource(options)){
                var handle=cover.Handle;
                Displays.SetWindowPos(handle,new IntPtr(1),work.Left,work.Top,work.Width,work.Height,0x0050);
                Displays.AboveDesktop(handle);Pump(220);
                h.Air.Update();Pump(60);
                Check((Displays.GetWindowLong(handle,-16)&0x01000000)!=0&&
                    Displays.CoversWorkArea(work,Displays.MaximizedCoverage(Displays.DesktopRoot()))&&
                    board.Modules.All(m=>!m.Visible)&&!board.Weather.Feed.Active&&GetForegroundWindow()!=handle,
                    "an actual maximized non-activating surface pauses the covered screen and its forecast");
            }
            Pump(150);h.Air.Update();Pump(60);
            Check(board.Modules.All(m=>m.Visible==visible)&&board.Weather.Feed.Active==visible,
                "closing the cover restores the pre-existing monitor state");
        }
        static void CombinedWidgetChecks(){
            // Use the released field set along with application pins/folders, smart settings,
            // real spectrum preference, and an opaque extension from a newer build.
            var settings=new Prefs{Theme=9,Quality=4,PerformanceMode=1,Dock=true,AudioBars=true,
                AudioTrueSpectrum=true,EffectsEnabled=true,IslandEnabled=true,IslandScale=125};
            var apps=Enumerable.Range(0,12).Select(i=>new Entry{Id="test-"+i,Name="入口 "+i}).ToArray();
            settings.Pins=apps.Take(8).Select(a=>a.Id).ToList();
            var dock=new DockLayout(settings,apps);
            dock.Create("工作",apps[1]);dock.MoveInto(apps[4],dock.Folders[0].Id);
            if(!dock.Apply(settings,null))throw new Exception("dock fixture");
            var before=new DockState(settings);
            var fields=Json.Read<System.Collections.Generic.Dictionary<string,object>>(Json.Write(settings));
            fields.Remove("Widgets");fields["Extension2"]=new[]{19,20,21};
            File.WriteAllText(Files.Config,Json.Write(fields));
            using(var h=new Hub(false)){
                var w=h.Widgets;
                Check(!w.Enabled&&!w.HasWindows&&!w.Todo.Store.Loaded&&!w.Weather.Feed.Active,
                    "a real upgraded profile is inert before explicit opt-in");
                foreach(var m in w.Modules)if(!m.Edit(x=>{x.Enabled=true;x.Scale=85;x.Locked=true;}))
                    throw new Exception("save widget state");
                if(!w.Weather.Choose(WeatherCity.Popular()[5]))throw new Exception("save weather city");
                Check(w.Todo.Store.Save(null,"隔离样本",SampleUtc.Date,false)==""&&!File.ReadAllText(Files.Config).Contains("隔离样本"),
                    "the real hub writes a separate todo file without changing preferences");
            }
            using(var h=new Hub(false)){
                var w=h.Widgets;var p=h.P;
                Check(w.Modules.All(m=>m.Enabled&&m.Placement.Scale==85&&m.Placement.Locked)&&
                    w.Weather.City.Name=="成都"&&w.Todo.Store.Items.Single().Text=="隔离样本"&&!w.Weather.Feed.Active,
                    "three widget choices, a city and the local list survive a new hub without initiating a fetch");
                Check(before.Matches(p)&&p.Theme==9&&p.EffectsEnabled&&p.AudioBars&&p.AudioTrueSpectrum&&p.IslandEnabled&&
                    p.IslandScale==125&&p.PerformanceMode==1&&p.Quality==4&&File.ReadAllText(Files.Config).Contains("\"Extension2\":[19,20,21]"),
                    "real profile saves retain app order, folder membership, effects, audio, island, performance and extensions");
                var old=Json.Write(p);
                File.WriteAllText(Files.Config,File.ReadAllText(Files.Config).Replace("Extension2","UpdatedExternally"));
                Check(!w.Weather.Choose(WeatherCity.Popular()[0])&&SameProfile(old,p)&&w.Weather.City.Name=="成都",
                    "conflicting city change retains the last saved city and the complete running profile");
            }
            using(var s=new WidgetScene()){
                var w=s.H.Widgets;var sample=SampleUtc.Date;
                TodoSample(w.Todo,sample);w.Calendar.Cursor.Rollover(sample);
                s.Go("桌面组件");s.Click("DateTodos");s.Click("AddTodo");
                var field=(TextBox)s.Find("TodoInput");field.Text="保留输入法中的草稿";
                Check(System.Windows.Automation.AutomationProperties.GetName(s.Find("SaveTodo"))=="添加"&&
                    System.Windows.Automation.AutomationProperties.GetName(s.Find("CancelTodo"))=="取消",
                    "task editor actions have readable accessibility names");
                s.W.Rebuild(true);s.Layout();
                Check(s.Find("TodoInput")==field&&field.Text=="保留输入法中的草稿",
                    "background page rebuild does not discard an open editor");
                s.Click("CancelTodo");s.Click("WidgetTab_calendar");s.Click("WidgetScale85");
                s.Click("WidgetTab_todo");s.Click("WidgetScale115");s.Click("WidgetTab_weather");s.Click("WeatherF");
                Check(w.Calendar.Placement.Scale==85&&w.Todo.Placement.Scale==115&&w.Weather.Placement.Scale==100&&
                    !w.Enabled&&!w.HasWindows,"module-specific edits do not start or resize any neighbour");
                Check(System.Windows.Automation.AutomationProperties.GetName(s.Find("WeatherLocation"))=="选择城市"&&
                    System.Windows.Automation.AutomationProperties.GetName(s.Find("WidgetDisplay"))=="跟随启动栏",
                    "weather location and monitor selection expose their purpose to accessibility tools");
            }
        }
        static void WidgetCoexistence(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())throw new InvalidOperationException("Unlocked desktop required");
            var screens=Screen.AllScreens;var screen=Screen.PrimaryScreen;
            var work=screen.WorkingArea;var open=new Area[0];var now=DateTime.Today;
            var p=new Prefs{Theme=8,Dock=true,IslandEnabled=true,IslandMedia=false,IslandExpandMode=2,EffectsEnabled=false,
                AudioBars=false,MotionLevel=2,PerformanceMode=1,Quality=4};
            using(var h=new Hub(true){P=p,Data=new Snapshot(),Ready=true}){
                Populate(h);UI.ApplyLook(p);
                var w=h.Widgets;var pins=new DockState(p);
                var shelf=h.Dock=new Shelf(h);
                var layer=new DesktopLayer(p,screen,0){Opacity=.02};
                var island=h.Island=new IslandWindow(h,()=>new SamplePlayer());
                try{
                    shelf.RefreshShelf();
                    double dpi=Displays.Scale(screen);
                    var bounds=Displays.Place(work,shelf.Width,shelf.Height,dpi,10,false);
                    shelf.Left=bounds.X/dpi;shelf.Top=bounds.Y/dpi;shelf.Display();Displays.Position(shelf,bounds,dpi);
                    island.Configure(false);
                    TodoSample(w.Todo,now);w.Weather.Choose(WeatherCity.Popular()[2]);
                    int requests=0;w.Weather.Feed.Now=()=>SampleUtc;
                    w.Weather.Feed.Fetch=(city,token)=>{System.Threading.Interlocked.Increment(ref requests);return WeatherSample(SampleUtc);};
                    w.Change(s=>{foreach(var module in w.Modules)s.Edit(module.Id).Enabled=true;});
                    w.Update(false,false,screens,open,now);
                    AwaitWidget(()=>!w.Weather.Feed.Busy);
                    layer.Reveal();Pump(200);
                    var foreground=GetForegroundWindow();
                    Check(w.Modules.All(m=>m.Visible&&Displays.OnScreen(Native(m.Window))&&
                        !m.Window.Bounds.IntersectsWith(bounds))&&shelf.IsVisible&&island.IsVisible,
                        "three actual cards, shelf and island coexist on the primary screen without covering the shelf");
                    Check(layer.IsProtected&&w.Modules.All(m=>WidgetAbove(Native(m.Window),Native(layer))),
                        "the click-through effects surface is behind every interactive component");
                    Check(w.Weather.Window.RefreshDuringMove(),
                        "an arriving refresh is deferred and coalesced while a header drag is active");
                    var handles=w.Modules.Select(m=>Native(m.Window)).ToArray();
                    var counts=w.Modules.Select(m=>m.Window.Draws).ToArray();
                    using(var process=Process.GetCurrentProcess()){
                        var startCpu=process.TotalProcessorTime;
                        var timer=Stopwatch.StartNew();
                        for(int n=0;n<16;n++){
                            w.Update(false,false,screens,open,now);
                            Pump(690);
                        }
                        var elapsed=timer.Elapsed.TotalSeconds;
                        double cpu=(process.TotalProcessorTime-startCpu).TotalSeconds*100/elapsed/Environment.ProcessorCount;
                        Console.WriteLine("Coexistence duration={0:F1}s cpu={1:F3}% requests={2} redraws={3} foregroundUnchanged={4}",
                            elapsed,cpu,requests,w.Modules.Sum(m=>m.Window.Draws)-counts.Sum(),foreground==GetForegroundWindow());
                    }
                    Check(requests==1&&counts.SequenceEqual(w.Modules.Select(m=>m.Window.Draws))&&pins.Matches(p),
                        "timed coexistence has no polling redraws, duplicate requests or pin changes");
                    for(int i=0;i<6;i++){
                        w.Update(i%2==0,false,screens,new[]{work},now);Pump(30);
                        if(w.Modules.Any(m=>m.Visible)||w.Weather.Feed.Active)throw new Exception("pause failed");
                        w.Update(false,true,screens,open,now);layer.PlaceOnDesktop();Pump(60);
                    }
                    Check(handles.SequenceEqual(w.Modules.Select(m=>Native(m.Window)))&&requests==1&&
                        w.Modules.All(m=>WidgetAbove(Native(m.Window),Native(layer))),
                        "six cover and resume cycles preserve handles, weather data and z-order");
                    layer.Hide();
                    // Exercise the production environment check without changing any real
                    // window state. A maximized app may already cover the test monitor.
                    h.Air=new Atmosphere(h);h.Air.Update();Pump(120);
                    bool covered=Displays.CoversWorkArea(work,Displays.MaximizedCoverage(Displays.DesktopRoot()));
                    bool allowed=!covered&&!Displays.PowerSaving&&!h.Air.IslandBlocked&&Displays.DesktopRoot()!=IntPtr.Zero;
                    Console.WriteLine("Actual desktop covered="+covered+" expectedVisible="+allowed+" cards="+w.Modules.Count(m=>m.Visible));
                    Check(w.Modules.All(m=>m.Visible==allowed)&&w.Weather.Feed.Active==allowed&&h.Air.EffectiveFps==0,
                        "the live environment policy manages widgets with the effects switch off");
                    CheckMonitorCover(h,screen,allowed);
                    w.Change(s=>{foreach(var m in w.Modules)s.Edit(m.Id).Enabled=false;});
                    Check(!w.HasWindows&&!w.Weather.Feed.Active&&!w.Weather.Feed.Busy&&shelf.IsVisible&&pins.Matches(p),
                        "disabling widgets releases all hosts while leaving the shelf and original preferences alone");
                }finally{
                    if(h.Air!=null){h.Air.Dispose();h.Air=null;}
                    layer.Close();shelf.Close();island.Shutdown();h.Island=null;
                }
            }
        }
        static void Gallery(Hub hub,int theme){
            var bar=UI.Columns(54,-1,0);
            UI.Place(bar,Icons.Image(Icons.Logo,44));
            UI.Place(bar,UI.Margin(UI.Row(UI.T("星屿桌面",24,UI.White,true),UI.Margin(UI.Num("2.0",23,UI.Blue,true),9)),5),1);
            UI.Place(bar,UI.T("桌面组件    /    "+UI.Themes[theme],15,UI.Pale,true),2);
            var cards=UI.Row();
            foreach(var widget in hub.Widgets.Modules){
                var card=widget.Card(null);
                card.Effect=UI.Shadow(24,7,.25);
                cards.Children.Add(UI.Margin(card,12,0,12));
            }
            var content=UI.Rows(84,-1,51);
            UI.Place(content,UI.Margin(bar,47,8,47));
            UI.Place(content,UI.Center(cards),0,1);
            var note=UI.Columns(-1,0);
            UI.Place(note,UI.T("设置  →  桌面布局  →  桌面组件",13,UI.Pale,true));
            UI.Place(note,UI.T("开发版交互预览  ·  日期、待办和天气为示例数据",12,UI.Soft),1);
            UI.Place(content,UI.Margin(note,49,0,49,7),0,2);
            var root=UI.Layers(new Frost(false,0),content);
            root.Background=UI.B("#16233C");root.ClipToBounds=true;
            var target=new Size(1132,537);
            root.Measure(target);root.Arrange(new Rect(target));root.UpdateLayout();
            var result=new RenderTargetBitmap(2264,1074,192,192,PixelFormats.Pbgra32);
            result.Render(root);Save(result,"widgets-overview-"+theme);
        }
        static void WidgetDemo(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())throw new InvalidOperationException("Unlocked desktop required");
            using(var s=new WidgetScene()){
                var board=s.H.Widgets;
                TodoSample(board.Todo,DateTime.Today);
                board.Weather.Search=(query,token)=>WeatherCity.Popular();
                board.Weather.Choose(WeatherCity.Popular()[2]);
                board.Weather.Feed.Now=()=>SampleUtc;
                board.Weather.Feed.Fetch=(city,token)=>WeatherSample(SampleUtc);
                board.Weather.Feed.Select(board.Weather.City);
                board.Change(settings=>{foreach(var module in board.Modules)settings.Edit(module.Id).Enabled=true;});
                board.Weather.Feed.SetActive(true);board.Weather.Feed.Update();
                AwaitWidget(()=>!board.Weather.Feed.Busy);
                s.Go("桌面组件");
                var test=new Window{Title="星屿桌面 · 组件交互验证",ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                    Width=1180,Height=842,Content=new Viewbox{Child=UI.Size(s.Root,s.W.Width,s.W.Height)},Background=UI.B("#192A44")};
                try{test.Show();Until(()=>!test.IsVisible,240000);}
                finally{test.Close();}
                Console.WriteLine("Sample todos="+board.Todo.Store.Items.Count+" completed="+board.Todo.Store.Items.Count(t=>t.Done)+
                    " fahrenheit="+s.H.P.Widgets.Fahrenheit+" weatherCity="+(board.Weather.City==null?"none":board.Weather.City.Name));
            }
        }
    }
}
