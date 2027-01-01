using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    sealed partial class WidgetWindow {
        internal void MoveForTest(int dx,int dy,bool save){
            grip=(FrameworkElement)LogicalTreeHelper.FindLogicalNode(this,"WidgetHandle");
            before=bounds;start=new Point();
            DragTo(new Point(dx,dy));EndDrag(save);
        }
    }
    partial class Preview {
        sealed class WidgetScene:IDisposable {
            internal readonly Hub H;
            internal readonly Library W;
            internal readonly FrameworkElement Root;
            internal WidgetScene(){
                H=new Hub(true){P=new Prefs{Theme=8,MotionLevel=2},Data=new Snapshot(),Ready=true};
                Populate(H);UI.ApplyLook(H.P);
                W=H.Window=new Library(H);
                Root=(FrameworkElement)W.Content;W.Content=null;
            }
            internal void Layout(){
                Root.Measure(new Size(W.Width,W.Height));Root.Arrange(new Rect(0,0,W.Width,W.Height));Root.UpdateLayout();
            }
            internal void Go(string name){W.Navigate(name);Layout();}
            internal FrameworkElement Find(string name){return LogicalTreeHelper.FindLogicalNode(Root,name) as FrameworkElement;}
            internal void Click(string name){ClickIsland(DockButton(Root,name));Layout();}
            internal void Capture(string name){Save(Paint(Root,W.Width,W.Height),name);}
            public void Dispose(){W.EndTest();H.Dispose();}
        }
        static void WidgetChecks(){
            var previous=UI.Look;string data=Files.Data;
            try{
                Files.Data=Path.Combine(target,"widgets-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Files.Data);
                WidgetSettingsChecks();
                WidgetLayoutChecks();
                CalendarChecks();
                WidgetNavigationChecks();
                WidgetCenterChecks();
                TodoChecks();
                WeatherChecks();
                CombinedWidgetChecks();
            }finally{Files.Data=data;Files.Settings();UI.ApplyLook(previous);}
        }
        static void WidgetSettingsChecks(){
            File.WriteAllText(Files.Config,"{\"Schema\":3,\"PinsSet\":true,\"Pins\":[\"a\",\"b\"],\"Theme\":8,\"Quality\":4,\"PerformanceMode\":1,\"AudioTrueSpectrum\":true,\"IslandEnabled\":true,\"EffectsEnabled\":true,\"ExistingField\":879}");
            var p=Files.Settings();
            Check(p.Widgets.Layout.Count==0&&p.Pins.Count==2&&p.IslandEnabled&&p.AudioTrueSpectrum&&p.EffectsEnabled&&p.PerformanceMode==1,
                "upgrading a 1.3 profile defaults all widgets off without losing existing preferences");
            var item=p.Widgets.Edit("calendar");
            item.Enabled=true;item.Scale=115;item.X=3210;item.Y=8745;item.Locked=true;item.Screen="TEST-MONITOR";
            p.Widgets.SundayFirst=true;
            Check(Files.Save(p)&&File.ReadAllText(Files.Config).Contains("879")&&
                SameWidgets(Files.Settings().Widgets,p.Widgets),"widget settings survive restart alongside unrecognised fields");
            var portable=PortableSettings.Encode(p);
            Check(!portable.Contains("TEST-MONITOR")&&!portable.Contains("Widgets")&&
                SameWidgets(PortableSettings.Merge(p,new Prefs{Theme=6},"").Widgets,p.Widgets),
                "portable themes neither export nor overwrite local widget state");
            var bad=Files.Validate(new Prefs{Widgets=null});
            Check(bad.Widgets!=null&&bad.Widgets.Layout.Count==0,"a null widget configuration is safe and disabled");
            bad.Widgets.Layout.Add("bad",null);
            var value=bad.Widgets.Edit("calendar");value.X=10001;value.Y=13;value.Screen="\n";value.Scale=200000;
            Files.Validate(bad);
            Check(bad.Widgets.Layout.Count==1&&value.X==-1&&value.Y==-1&&value.Screen==""&&value.Scale==100,
                "invalid offsets, display names and sizes cannot strand a card");
            using(var hub=new Hub(false)){
                var current=hub.P.Widgets;string external=File.ReadAllText(Files.Config).Replace("879","881");
                File.WriteAllText(Files.Config,external);
                Check(!hub.Widgets.Calendar.Edit(x=>x.Enabled=false)&&current==hub.P.Widgets&&hub.Widgets.Calendar.Enabled&&
                    File.ReadAllText(Files.Config)==external,"a conflicting save changes neither the live widget nor the external file");
            }
        }
        static bool SameWidgets(WidgetSettings first,WidgetSettings second){
            return SameJson(Json.Read<object>(Json.Write(first)),Json.Read<object>(Json.Write(second)));
        }
        static void WidgetLayoutChecks(){
            var p=new Prefs{Dock=true,IslandEnabled=true,AudioBars=true};
            foreach(var monitor in new[]{new Area(0,0,2560,1392),new Area(-1920,0,1920,1032),new Area(0,-1368,768,1368),
                new Area(25,15,1366,720),new Area(0,0,800,600),new Area(-3840,0,3840,2112)}){
                foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}){
                    var area=WidgetLayout.Available(monitor,dpi,p);
                    var boxes=new[]{356,328,296}.Select(h=>new WidgetLayout.Item(new WidgetPlacement(),h)).ToArray();
                    foreach(int size in new[]{85,115,100}){
                        foreach(var item in boxes)item.Setting.Scale=size;
                        WidgetLayout.Arrange(area,dpi,boxes);
                        if(!boxes.All(b=>area.Contains(b.Bounds))||!monitor.Contains(area))
                            throw new Exception("widget off screen at "+dpi);
                        if(boxes.Any(a=>boxes.Any(b=>b!=a&&a.Bounds.IntersectsWith(b.Bounds))))
                            throw new Exception("automatic widget overlap "+monitor+" at "+dpi+" size "+size);
                    }
                    var first=boxes[0];
                    var end=WidgetLayout.Move(area,first.Bounds,100000,100000);
                    if(end.Right!=area.Right||end.Bottom!=area.Bottom)throw new Exception("drag clamp");
                    first.Setting.X=10000;first.Setting.Y=0;first.Setting.Scale=85;
                    WidgetLayout.Arrange(area,dpi,boxes);
                    if(first.Bounds.Right!=area.Right||first.Bounds.Top!=area.Top)throw new Exception("anchor drift");
                }
                Check(true,"automatic packing, saved positions and drag limits at ten DPI values and three sizes "+monitor);
            }
            Check(WidgetLayout.Fraction(0,0)==0&&WidgetLayout.Fraction(-4,25)==0&&
                WidgetLayout.Fraction(31,20)==10000&&WidgetLayout.Fraction(45,90)==5000,"relative monitor coordinates stay bounded");
            var right=new Area(0,0,1920,1032);var left=new Area(-1920,0,1920,1032);
            Check(WidgetBoard.Allowed(false,right,new[]{left})&&!WidgetBoard.Allowed(false,left,new[]{left})&&
                !WidgetBoard.Allowed(true,right,new Area[0]),"per-screen cover and global pauses are independent of the effects switch");
            var offline=new WidgetPlacement{Screen="missing"};
            Check(WidgetBoard.SelectScreen(offline,Screen.AllScreens,-1).Primary&&offline.Screen=="missing",
                "a disconnected screen falls back without replacing the saved device");
        }
        static void CalendarChecks(){
            var c=new CalendarCursor(new DateTime(2024,1,31,18,4,0));
            Check(c.Step(1)&&c.Date==new DateTime(2024,2,29)&&c.Step(10)&&c.Step(1)&&c.Date==new DateTime(2025,1,29),
                "calendar handles leap February and December to January");
            Check(c.Rollover(new DateTime(2024,2,1))&&c.Date.Year==2025&&c.Today.Month==2,
                "midnight preserves the month being browsed");
            c.Select(c.Today);
            Check(c.Rollover(new DateTime(2024,2,2,0,0,1))&&c.Date==c.Today&&!c.Rollover(c.Today.AddHours(5)),
                "today follows midnight and never repaints for the same day");
            Check(!c.Select(CalendarCursor.First.AddDays(-1))&&!c.Select(CalendarCursor.Last.AddDays(1))&&
                CalendarCursor.Lunar(CalendarCursor.First)==""&&CalendarCursor.Lunar(CalendarCursor.Last)=="",
                "navigation boundaries and unsupported lunar dates stay safe");
            Check(CalendarCursor.Lunar(new DateTime(2024,2,10))=="农历正月初一"&&
                CalendarCursor.Lunar(new DateTime(2023,3,22))=="农历闰二月初一","lunar New Year and leap-month labels");
            int months=0;
            for(DateTime d=CalendarCursor.First;d<=CalendarCursor.Last;d=d.AddMonths(1)){
                foreach(bool sunday in new[]{true,false}){
                    var first=CalendarCursor.GridStart(d,sunday);
                    if(first>d||first.AddDays(41)<d.AddMonths(1).AddDays(-1)||first.DayOfWeek!=(sunday?DayOfWeek.Sunday:DayOfWeek.Monday))
                        throw new Exception("invalid calendar grid");
                    months++;
                }
            }
            Check(months==7200,"both week starts cover every month in 1900–2199");
        }
        static void WidgetNavigationChecks(){
            using(var s=new WidgetScene()){
                var nav=s.W.NavScrollForTest;
                foreach(int theme in UI.ThemeOrder){
                    s.H.P.Theme=theme;UI.ApplyLook(s.H.P);
                    s.W.TabForTest(4);s.Layout();
                    var fixedLinks=(StackPanel)s.Find("PrimaryNavigation");
                    var entry=(Button)s.Find("OpenWidgets");
                    var title=(TextBlock)s.Find("WidgetNavTitle");
                    var tip=(TextBlock)s.Find("WidgetNavSubtitle");
                    var brand=(FrameworkElement)s.Find("BrandHeader");
                    var mark=(Viewbox)s.Find("BrandWordmark");
                    Check(entry==fixedLinks.Children[1]&&entry.ActualWidth>150&&entry.ActualHeight>=48&&
                        title.Text=="桌面组件"&&tip.Text=="日历 · 待办 · 天气"&&tip.ActualWidth>=88&&
                        System.Windows.Automation.AutomationProperties.GetName(entry)=="桌面组件"&&
                        nav.ScrollableHeight<1&&mark.ActualWidth>=98&&((Canvas)mark.Child).Children.Count==4&&
                        System.Windows.Automation.AutomationProperties.GetName(brand)==Files.Brand,
                        "fixed widget destination and accessible wordmark fit above ten categories on theme "+theme);
                }
                s.H.P.Categories.AddRange(Enumerable.Range(1,24).Select(n=>"导航分类"+n));
                s.Go("全部应用");
                var button=s.Find("OpenWidgets");
                var origin=button.TranslatePoint(new Point(),s.Root);
                nav.ScrollToBottom();s.Layout();
                Check(nav.VerticalOffset>100&&button.TranslatePoint(new Point(),s.Root)==origin&&origin.Y<150,
                    "scrolling custom categories keeps widgets in the same reachable position");
                s.Click("OpenWidgets");
                var settings=s.W.NavFooterForTest.Children.OfType<Button>().Last();
                Check(s.Find("WidgetPreview")!=null&&s.Find("BackToWidgetSettings")==null&&
                    System.Windows.Automation.AutomationProperties.GetItemStatus(s.Find("OpenWidgets"))=="已选中"&&
                    ((SolidColorBrush)settings.Background).Color.A==0,
                    "the widget page has its own selection instead of also highlighting settings");
                s.W.TabForTest(0);s.Layout();s.Click("SettingsWidgets");
                s.Click("BackToWidgetSettings");
                Check(s.Find("SettingsWidgets")!=null&&s.Find("LoginModePicker")!=null&&!s.H.Widgets.Enabled,
                    "settings still opens and returns from widgets without enabling cards");
                s.W.ExampleSearch("查询");s.Layout();s.Click("OpenWidgets");
                Check(s.Find("WidgetPreview")!=null&&s.W.Fits,"the fixed widget entry also exits search");
            }
        }
        static void WidgetCenterChecks(){
            using(var scene=new WidgetScene()){
                var h=scene.H;var c=h.Widgets.Calendar;var cursor=c.Cursor;
                scene.Go("首页");scene.Click("OpenWidgets");
                Check(!h.Widgets.Enabled&&!h.Widgets.HasWindows&&scene.W.Fits&&scene.Find("WidgetPreview")!=null,
                    "home opens the interactive preview without launching a desktop window");
                scene.Click("ShowWidget_calendar");scene.Click("LockWidget");scene.Click("WidgetScale115");scene.Click("StartSunday");
                Check(c.Enabled&&c.Placement.Locked&&c.Placement.Scale==115&&h.P.Widgets.SundayFirst&&h.P.Pins.Count==8,
                    "calendar controls preserve dock pins and update the model together");
                cursor.Select(new DateTime(2024,2,1));c.Refresh();scene.Layout();
                scene.Click("Day20240229");scene.Click("NextMonth");
                Check(cursor.Date==new DateTime(2024,3,29)&&((TextBlock)scene.Find("SelectedDate")).Text.Contains("29"),
                    "actual day buttons and next month update the caption");
                scene.Click("PreviousMonth");scene.Click("Day20240301");scene.Click("JumpToday");
                Check(cursor.Date==cursor.Today&&((UniformGrid)scene.Find("CalendarDays")).Children.Count==42,
                    "adjacent month cells and today work without changing the system clock");
                scene.Click("ShowWidget_calendar");
                Check(!h.Widgets.Enabled&&!h.Widgets.HasWindows,"closing the last widget removes all widget monitoring demand");
                int n=0;
                foreach(int theme in UI.ThemeOrder){
                    double scale=new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}[n++];
                    h.P.Theme=theme;UI.ApplyLook(h.P);
                    VisualTreeHelper.SetRootDpi(scene.Root,new DpiScale(scale,scale));
                    scene.Go("设置");scene.Click("SettingsWidgets");
                    var grid=(UniformGrid)scene.Find("CalendarDays");
                    var bounds=grid.TransformToAncestor(scene.Root).TransformBounds(new Rect(grid.RenderSize));
                    var last=(Button)grid.Children[41];
                    Check(scene.W.Fits&&bounds.Top>=0&&bounds.Bottom<=scene.Root.ActualHeight&&last.ActualHeight>=28&&
                        last.ActualWidth>=32&&PaletteContrast.Ratio(((SolidColorBrush)DesktopWidget.OnColor(DesktopWidget.Accent)).Color,DesktopWidget.Accent)>=4.5,
                        "themed month view, today contrast and controls fit at "+scale+" theme "+theme);
                }
            }
        }
        static void WidgetPreview(){
            render=true;Directory.CreateDirectory(target);
            using(var s=new WidgetScene()){
                s.H.Hotkey="Ctrl + Alt + 空格";
                s.Go("首页");s.W.ExampleClock();s.Capture("home-2.0.0");
                s.Go("设置");s.Capture("settings-2.0.0");
                foreach(int theme in new[]{5,2,0,4,7}){
                    s.H.P.Theme=theme;UI.ApplyLook(s.H.P);
                    s.W.TabForTest(4);s.Layout();s.Capture("navigation-apps-"+theme);
                    s.Go("首页");s.W.ExampleClock();s.Capture("navigation-home-"+theme);
                }
                s.H.P.Theme=8;UI.ApplyLook(s.H.P);s.W.TabForTest(0);
                var sample=new DateTime(2027,1,8);
                s.H.Widgets.Calendar.Cursor.Rollover(sample);
                TodoSample(s.H.Widgets.Todo,sample);
                var weather=s.H.Widgets.Weather;
                weather.Search=(query,token)=>WeatherCity.Popular();
                weather.Choose(WeatherCity.Popular()[2]);weather.Edit(x=>x.Enabled=true);
                weather.Feed.Now=()=>SampleUtc;
                weather.Feed.Fetch=(city,token)=>WeatherSample(SampleUtc);
                weather.Feed.Select(weather.City);weather.Feed.SetActive(true);weather.Feed.Update();
                AwaitWidget(()=>!weather.Feed.Busy);
                foreach(int t in new[]{8,2,3,9}){
                    s.H.P.Theme=t;UI.ApplyLook(s.H.P);
                    s.H.P.Widgets.Edit("calendar").Enabled=true;
                    s.H.P.Widgets.Edit("todo").Enabled=true;
                    Gallery(s.H,t);
                    s.Go("桌面组件");s.Click("WidgetTab_calendar");s.Capture("widgets-calendar-"+t);
                    s.Click("WidgetTab_todo");s.Capture("widgets-todo-"+t);
                    s.Click("AddTodo");((TextBox)s.Find("TodoInput")).Text="去公园拍日落";s.Click("DueTomorrow");
                    s.Capture("widgets-editor-"+t);s.Click("CancelTodo");
                    s.Click("WidgetTab_weather");s.Capture("widgets-weather-"+t);
                    s.Click("WeatherLocation");s.Capture("widgets-cities-"+t);s.Click("CancelCity");
                }
            }
        }
        static void WidgetProbe(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())throw new InvalidOperationException("Unlocked desktop required");
            using(var h=new Hub(true){P=new Prefs{Theme=8,MotionLevel=2},Data=new Snapshot()}){
                UI.ApplyLook(h.P);var board=h.Widgets;var c=board.Calendar;
                var screens=Screen.AllScreens;var open=new Area[0];var now=DateTime.Today;
                var foreground=GetForegroundWindow();
                board.Update(false,false,screens,open,now);
                Check(!board.HasWindows,"disabled widgets have no native windows");
                c.Edit(x=>x.Enabled=true);
                board.Update(false,false,screens,open,now);Pump(220);
                var view=c.Window;var handle=Native(view);
                Action<string> trace=phase=>Console.WriteLine(phase+" foreground unchanged="+(GetForegroundWindow()==foreground)+
                    " widget active="+(GetForegroundWindow()==handle)+" open="+board.HasWindows+" visible="+view.IsVisible);
                trace("show");
                int style=Displays.GetWindowLong(handle,-20);
                Check(c.Visible&&Displays.OnScreen(handle)&&(style&0x08000080)==0x08000080&&(style&8)==0&&foreground==GetForegroundWindow(),
                    "calendar is on screen, non-activating, not topmost and outside the taskbar");
                int draws=view.Draws;
                for(int n=0;n<100;n++)board.Update(false,false,screens,open,now.AddSeconds(n));
                Check(draws==view.Draws,"100 idle policy checks produce no card rebuilds");
                var start=view.Bounds;
                view.MoveForTest(-72,47,false);Pump(30);
                Check(view.Bounds==start&&c.Placement.X==-1,"cancelling a native reposition restores the automatic position");
                view.MoveForTest(-72,47,true);Pump(30);
                var moved=view.Bounds;
                board.Update(false,false,screens,open,now);
                Check(moved!=start&&c.Placement.X>=0&&view.Bounds==moved,"saved movement round-trips through the real desktop geometry");
                ClickIsland(DockButton(view,"NextMonth"));Pump(50);
                trace("month");
                Check(c.Cursor.Month.Month==now.AddMonths(1).Month&&Native(view)==handle,
                    "real calendar switches months without replacing the native window");
                board.Update(false,false,screens,new[]{Screen.PrimaryScreen.WorkingArea},now);Pump(60);
                trace("cover");
                Check(!c.Visible,"covered monitor hides the widget even with desktop effects disabled");
                board.Update(false,false,screens,open,now);Pump(100);
                trace("uncover");
                Check(c.Visible&&Native(view)==handle,"uncover restores the same handle");
                board.Update(true,false,screens,open,now);Pump(50);
                trace("pause");
                Check(!c.Visible,"global pause hides the host");
                c.Edit(x=>{x.X=0;x.Y=10000;x.Scale=85;});
                board.Update(false,true,screens,open,now);Pump(100);
                trace("resume");
                Check(c.Visible&&Displays.OnScreen(handle)&&view.Bounds.Left<Screen.PrimaryScreen.WorkingArea.Width/2,
                    "resume uses the new size and saved relative corner");
                var todo=board.Todo;
                todo.Edit(x=>x.Enabled=true);TodoSample(todo,now);
                board.Update(false,false,screens,open,now);Pump(70);
                Check(todo.Visible&&!todo.Window.Bounds.IntersectsWith(view.Bounds),"two real desktop hosts occupy independent positions");
                var task=todo.Filtered().First();
                int before=view.Draws;
                ClickIsland(DockButton(todo.Window,"ToggleTodo_"+task.Id));Pump(65);
                Check(todo.Store.Items.Single(t=>t.Id==task.Id).Done&&view.Draws==before+1&&todo.Visible,
                    "a desktop checkmark updates the real calendar and list without opening a dialog");
                var weather=board.Weather;int requests=0;
                weather.Choose(WeatherCity.Popular()[2]);weather.Edit(x=>x.Enabled=true);
                weather.Feed.Now=()=>SampleUtc;
                weather.Feed.Fetch=(city,token)=>{System.Threading.Interlocked.Increment(ref requests);return WeatherSample(SampleUtc);};
                board.Update(false,false,screens,open,now);
                AwaitWidget(()=>!weather.Feed.Busy);Pump(50);
                Check(weather.Visible&&weather.Feed.Report!=null&&requests==1&&board.Modules.All(m=>m.Visible&&
                    board.Modules.All(o=>o==m||!o.Window.Bounds.IntersectsWith(m.Window.Bounds))),
                    "all three desktop components fit and the weather host updates once from an isolated response");
                int rendered=board.Modules.Sum(m=>m.Window.Draws);
                for(int n=0;n<500;n++)board.Update(false,false,screens,open,now);
                Check(requests==1&&rendered==board.Modules.Sum(m=>m.Window.Draws),"500 idle checks do not rebuild any desktop host or refetch weather");
                board.Update(true,false,screens,open,now);Pump(40);
                Check(!weather.Feed.Active&&board.Modules.All(m=>!m.Visible),"global block suspends all three cards and weather scheduling");
                board.Update(false,true,screens,open,now);Pump(60);
                Check(weather.Feed.Active&&requests==1&&board.Modules.All(m=>m.Visible),"unblocking reuses fresh data without another network operation");
                weather.Edit(x=>x.Enabled=false);board.Update(false,false,screens,open,now);
                Check(!weather.Feed.Active&&weather.Window==null&&c.Visible&&todo.Visible,"individual weather shutdown releases the host and scheduler");
                todo.Edit(x=>x.Enabled=false);board.Update(false,false,screens,open,now);
                Check(c.Visible&&todo.Window==null&&todo.Store.Items.Count==7,"closing just todo preserves tasks and the other window");
                c.Edit(x=>x.Enabled=false);board.Update(false,false,screens,open,now);Pump(60);
                trace("close");
                Check(!board.HasWindows&&!view.IsVisible,"closing the calendar disposes the host");
                Check(GetForegroundWindow()==foreground,"window lifecycle preserves foreground");
            }
        }
    }
}
