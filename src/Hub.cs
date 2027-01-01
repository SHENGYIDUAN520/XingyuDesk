using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Xingyu {
    sealed class InstanceGate:IDisposable {
        readonly Mutex singleton;
        readonly Dictionary<string,EventWaitHandle> signals=new Dictionary<string,EventWaitHandle>();
        readonly List<RegisteredWaitHandle> registrations=new List<RegisteredWaitHandle>();
        public readonly bool Primary;
        public InstanceGate(string id) {
            // Publish every endpoint before contending for the mutex. AutoReset holds an
            // early activation even if the sender exits before WPF starts its dispatcher.
            try{
                foreach(var verb in new[]{"show","games","reset","exit"})
                    signals.Add(verb,new EventWaitHandle(false,EventResetMode.AutoReset,id+"."+verb));
                singleton=new Mutex(false,id);
                try{Primary=singleton.WaitOne(0);}catch(AbandonedMutexException){Primary=true;}
            }catch{Dispose();throw;}
        }
        public void Forward(string[] args){
            if(args.Contains("--tray")&&!args.Contains("--setup")&&!args.Contains("--restore")&&!args.Contains("--exit")&&!args.Contains("--games"))return;
            string verb=args.Contains("--restore")?"reset":args.Contains("--exit")?"exit":args.Contains("--games")?"games":"show";
            if(!signals[verb].Set())throw new IOException("未能通知已启动的星屿桌面。");
        }
        public void Bind(string verb,Dispatcher dispatcher,Action action){
            registrations.Add(ThreadPool.RegisterWaitForSingleObject(signals[verb],delegate(object o,bool timeout){
                if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(action);
            },null,Timeout.Infinite,false));
        }
        public void Dispose(){
            foreach(var r in registrations)r.Unregister(null);
            foreach(var w in signals.Values)w.Dispose();
            if(Primary)singleton.ReleaseMutex();
            if(singleton!=null)singleton.Dispose();
        }
    }
    sealed class Host:Application {
        const string Id=@"Local\XingyuDesk.App.3020D252";
        public Hub CurrentHub;
        [STAThread]public static int Main(string[] args) {
            try {
                Environment.CurrentDirectory=Path.GetDirectoryName(Files.Self);
                using(var gate=new InstanceGate(Id)){
                    if(!gate.Primary){gate.Forward(args);return 0;}
                    if(args.Contains("--restore")||args.Contains("--exit")){
                        if(args.Contains("--restore")){
                            var old=Files.Settings();
                            if(!DesktopLease.Recover())return 2;
                            if(old.Schema<3&&old.StartedClean&&!DesktopView.Set(false))return 2;
                            old.CleanDesktop=false;old.StartedClean=false;
                            bool saved=Files.Save(old);
                            try{Xingyu.Startup.Enable(false);}
                            catch(Exception error){Files.Log("关闭自启",error);return 3;}
                            if(!saved)return 2;
                        }
                        return 0;
                    }
                    bool setup=args.Contains("--setup");
                    return RunPrimary(gate,args.Contains("--tray")||setup,setup,args.Contains("--games"),args.Contains("--priority-start"));
                }
            }catch(Exception ex){
                Files.Log("启动",ex);
                try{
                    DesktopLease.Recover();
                    MessageBox.Show("未能打开应用库。桌面图标可在桌面右键菜单的「查看」中恢复。\n"+ex.Message,Files.Brand);
                }catch{}
                return 1;
            }
        }
        static int RunPrimary(InstanceGate gate,bool tray,bool setup,bool games,bool priority){
            if(priority)LoginTask.SetProcessPriority(true);
            var app=new Host{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=delegate{
                UI.Start();var hub=new Hub(false);app.CurrentHub=hub;
                hub.Start(tray,setup,games,priority);
                if(hub.Ending)return;
                gate.Bind("show",app.Dispatcher,delegate{if(!hub.Ending)hub.Show("首页");});
                gate.Bind("games",app.Dispatcher,delegate{if(!hub.Ending)hub.Show("游戏库");});
                gate.Bind("reset",app.Dispatcher,delegate{if(!hub.Ending)hub.Quit(true);});
                gate.Bind("exit",app.Dispatcher,delegate{if(!hub.Ending)hub.Quit(false);});
                // Startup failures must escape to Main and release the singleton.
                // Only recover from UI errors once activation is fully bound.
                app.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e){
                    Files.Log("操作",e.Exception);e.Handled=true;
                    hub.Notice("这次操作未完成，详情已记入本机日志");
                };
            };
            app.SessionEnding+=delegate{if(app.CurrentHub!=null)app.CurrentHub.Ending=true;};
            app.Exit+=delegate{if(app.CurrentHub!=null)app.CurrentHub.Dispose();};
            return app.Run();
        }
    }
    sealed partial class Hub:IDisposable {
        public Prefs P;
        public Snapshot Data;
        public Refresh Sync;
        public ReleaseChecker Updates;LaunchCue launchCue;
        public Atmosphere Air;
        public Library Window;
        public Shelf Dock;
        public IslandWindow Island;
        internal readonly WidgetBoard Widgets;
        public bool Demo,Ready,Ending,DesktopHidden,SetupMode;
        public string Hotkey="";
        Forms.NotifyIcon tray;
        Drawing.Icon icon;
        HwndSource messages;
        DispatcherTimer statusCheck;
        bool attemptedClean=false;
        readonly DesktopLease lease=new DesktopLease();
        readonly Stopwatch startup=Stopwatch.StartNew();
        long dockMs;
        int loadedEntries;
        DispatcherTimer firstScan;
        public string LastWarning="";
        const int CODE=0x3872;
        [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint vk);
        [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        public Hub(bool demo){
            Demo=demo;
            P=Files.Settings();Data=demo?Files.Cached():new Snapshot();
            if(Data.Entries.Count>0)P.Update(Data);
            UI.ApplyLook(P);
            Widgets=new WidgetBoard(this);
            if(!demo){Sync=new Refresh(this);Updates=new ReleaseChecker(this);}
        }
        public List<Entry> Visible {get{return Data.Entries.Where(x=>x.Visible(P)).ToList();}}
        public List<Entry> Pins {get{return P.Pins.Select(id=>Data.Entries.FirstOrDefault(x=>x.Id==id&&x.Visible(P))).Where(x=>x!=null).ToList();}}
        public IEnumerable<string> Cats {
            get{return Groups.All.Where(g=>g!=Groups.Game).Concat(P.Categories).Concat(P.Groups.Values.Where(g=>g!=Groups.Game)).Distinct().Where(g=>!String.IsNullOrWhiteSpace(g));}
        }
        public void Start(bool silent,bool setup,bool games,bool priority){
            if(setup&&!String.Equals(Files.Norm(Files.Self),Files.Norm(Files.AppExe),StringComparison.Ordinal))throw new InvalidOperationException("请在安装位置配置启动项。");
            Directory.CreateDirectory(Files.Data);
            if(!DesktopLease.Recover())LastWarning="上次桌面状态待恢复，请在设置中检查清爽模式";
            if(P.Schema<3&&P.StartedClean&&DesktopView.Hidden())DesktopView.Set(false);
            P.StartedClean=false;
            SetupMode=setup||silent;
            if(silent&&!setup&&P.RandomThemeOnLogin){
                var previous=P.Clone();
                if(BootTheme.Apply(P,true,BootTheme.CurrentLoginKey(),new Random())){
                    if(Files.Save(P))UI.ApplyLook(P);
                    else{P=previous;UI.ApplyLook(P);LastWarning="本次随机主题未保存，已保留原主题";}
                }
            }
            if(setup){
                if(!Prompt.Confirm(null,"配置星屿桌面","即将创建开始菜单快捷方式、启用登录时启动，并开启清爽模式。","清爽模式会隐藏桌面图标，文件仍保留在原位。可在启动栏或设置中恢复。","应用设置",false)){
                    Ending=true;Application.Current.Shutdown();return;
                }
                Startup.StartMenu();Startup.Enable(true);
                P.Dock=true;P.AutoSync=true;P.CleanDesktop=true;P.HotKey=true;
                P.StartedClean=false;
                Save();
            }
            messages=new HwndSource(new HwndSourceParameters("XingyuDesk.Receiver"){Width=0,Height=0,WindowStyle=0,ParentWindow=new IntPtr(-3)});
            messages.AddHook(Message);Register();MakeTray();
            Data=Files.Cached();
            DesktopHidden=DesktopView.Hidden();
            loadedEntries=Data.Entries.Count;
            if(loadedEntries>0)P.Update(Data);
            Dock=new Shelf(this);
            Dock.RefreshShelf();
            if(P.Dock)Dock.Display();
            dockMs=startup.ElapsedMilliseconds;
            if(!silent)Show(games?"游戏库":"首页");
            Air=new Atmosphere(this);
            SyncIsland();
            // Paint cached entries first. Only the background STA enumerates the machine.
            Sync.Configure();
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
                if(Ending)return;
                // A manual launch can also win the logon race. Keep the chosen priority
                // after the dock is ready, without blocking first paint on the scheduler.
                if((priority||Startup.High(Startup.Mode))&&!LoginTask.SetProcessPriority(true))
                    LastWarning="Windows 未允许切换到高优先级，请检查任务计划程序";
                ApplyClean();
                if(Files.Warning!="")LastWarning=Files.Warning;
                if(LastWarning!="")Notice(LastWarning);
                if(!P.AutoSync&&loadedEntries>0){Ready=true;if(SetupMode)Report();return;}
                firstScan=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(
                    loadedEntries==0?40:silent?3200:520)};
                firstScan.Tick+=delegate{firstScan.Stop();if(!Ending&&!Sync.Busy&&(!Ready||P.AutoSync))Sync.Run(false);};
                firstScan.Start();
            }));
            statusCheck=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
            statusCheck.Tick+=delegate{
                lease.CheckGuard();
                if(!attemptedClean&&P.CleanDesktop&&P.Dock)ApplyClean();
                if(!Ready)return;
                bool state;if(!DesktopView.TryHidden(out state))return;
                if(DesktopHidden!=state){
                    if(lease.Active&&state!=lease.Expected)lease.Relinquish();
                    DesktopHidden=state;P.CleanDesktop=false;P.StartedClean=false;Save();Reload();
                }
            };
            statusCheck.Start();
            if(Updates!=null)Updates.Start();
            SystemParameters.StaticPropertyChanged+=AnimationPreference;
        }
        void AnimationPreference(object sender,System.ComponentModel.PropertyChangedEventArgs e){
            if(e.PropertyName=="ClientAreaAnimation"&&!Ending){
                Application.Current.Dispatcher.BeginInvoke(new Action(delegate{if(!Ending)Reload();}));
            }
        }
        public void ExplorerReady(){
            if(Ending||Demo)return;
            if(tray!=null){tray.Visible=false;tray.Visible=true;}
            if(P.Dock&&Dock!=null)Dock.Reposition();
            if(P.CleanDesktop&&P.Dock&&lease.Hiding&&!DesktopView.Hidden())SetIcons(true);
            else if(!attemptedClean)ApplyClean();
        }
        public void Register(){
            if(Demo)return;
            if(Hotkey!="")UnregisterHotKey(messages.Handle,CODE);
            Hotkey="";
            if(P.HotKey){
                if(RegisterHotKey(messages.Handle,CODE,0x4003,0x20))Hotkey="Ctrl + Alt + 空格";
                else if(RegisterHotKey(messages.Handle,CODE,0x4003,0x58))Hotkey="Ctrl + Alt + X";
            }
            if(tray!=null)tray.Text=Files.Brand+(Hotkey==""?"":"  ·  "+Hotkey);
        }
        IntPtr Message(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
            if(msg==0x312&&wp.ToInt32()==CODE){
                if(Window!=null&&Window.IsActive&&Window.IsVisible&&!Window.ClosingNow)Window.Collapse();else Show("首页");
                handled=true;
            }
            return IntPtr.Zero;
        }
        public void MakeTray(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Xingyu.ico"))icon=new Drawing.Icon(stream,32,32);
            tray=new Forms.NotifyIcon{Icon=icon,Visible=true,Text=Files.Brand+(Hotkey==""?"":"  ·  "+Hotkey)};
            tray.MouseClick+=delegate(object s,Forms.MouseEventArgs a){
                if(a.Button==Forms.MouseButtons.Left)Show("首页");
                else if(a.Button==Forms.MouseButtons.Right){
                    var m=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
                    m.Items.Add(UI.Item("打开应用库      "+Hotkey,UI.Apps,delegate{Show("首页");}));
                    m.Items.Add(UI.Item("游戏库",UI.Game,delegate{Show("游戏库");}));
                    m.Items.Add(UI.Item("立即同步",UI.Refresh,delegate{Sync.Run(true);}));
                    UI.Split(m);
                    m.Items.Add(UI.Item("打开桌面文件夹",UI.Folder,delegate{OpenFolder(Files.Desktop);}));
                    m.Items.Add(UI.Item(DesktopView.Hidden()?"显示原桌面图标":"隐藏桌面图标",UI.Eye,ToggleDesktop));
                    m.Items.Add(UI.Item(P.Dock?"收起启动栏":"显示启动栏",UI.Pin,ToggleDock));
                    m.Items.Add(UI.Item(P.IslandEnabled?"隐藏灵动岛":"显示灵动岛",UI.Clock,ToggleIsland));
                    m.Items.Add(UI.Item("桌面组件",UI.GridIcon,delegate{Show("桌面组件");}));
                    m.Items.Add(UI.Item("特效中心","\uE790",delegate{Show("特效中心");}));
                    m.Items.Add(UI.Item("设置",UI.Settings,delegate{Show("设置");}));
                    m.Items.Add(UI.Item("检查更新",UI.Refresh,delegate{Show("设置");if(Updates!=null)Updates.Check(true);}));
                    UI.Split(m);
                    m.Items.Add(UI.Item("恢复原桌面并停用自启",UI.Back,delegate{Quit(true);}));
                    m.Items.Add(UI.Item("退出星屿桌面",UI.Close,delegate{Quit(false);}));
                    UI.ShowMenu(m,null,System.Windows.Controls.Primitives.PlacementMode.MousePoint);
                }
            };
        }
        public void Show(string page){
            if(Window==null)Window=new Library(this);
            Window.Open(page);
            if(P.AutoSync&&!Demo&&Ready&&(DateTime.Now-Data.Scanned).TotalMinutes>=10&&!Sync.Busy)Sync.Run(false);
        }
        public void Busy(bool busy){if(Window!=null&&Window.IsVisible)Window.ShowStatus(busy);}
        public void Updated(Snapshot latest,bool manual,bool iconEvents=false){
            bool first=!Ready;
            var oldById=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
            foreach(var old in Data.Entries)oldById[old.Id]=old;
            var added=new List<Entry>();var changedIcons=new List<string>();
            bool changed=Data.Producer!=latest.Producer||Data.StoreRead!=latest.StoreRead||Data.Entries.Count!=latest.Entries.Count||Data.Installed.Count!=latest.Installed.Count||
                !Data.Issues.SequenceEqual(latest.Issues)||!Data.GameRoots.SequenceEqual(latest.GameRoots)||
                !Data.SoftwareRoots.SequenceEqual(latest.SoftwareRoots);
            foreach(var item in latest.Entries){
                Entry old;
                if(!oldById.TryGetValue(item.Id,out old)){added.Add(item);changed=true;continue;}
                oldById.Remove(item.Id);
                // Carry legacy display labels in the local index only. Never rewrite manual names.
                if(String.IsNullOrEmpty(Data.Producer)&&item.Id.StartsWith("exe:")&&old.Name!=item.Name&&old.Category==item.Category)
                    item.LegacyDisplay=old.Name;
                else if(old.Name==item.Name&&!String.IsNullOrEmpty(old.LegacyDisplay))item.LegacyDisplay=old.LegacyDisplay;
                if(old.Name!=item.Name||old.Category!=item.Category||old.Link!=item.Link||old.Icon!=item.Icon||
                    old.Folder!=item.Folder||old.ProductId!=item.ProductId||old.Alias!=item.Alias||old.Platform!=item.Platform||old.Date!=item.Date){
                    changed=true;changedIcons.Add(old.Icon);changedIcons.Add(item.Icon);
                }
            }
            if(!changed)for(int i=0;i<latest.Installed.Count;i++){
                var a=Data.Installed[i];var b=latest.Installed[i];
                if(a.Key!=b.Key||a.Version!=b.Version||a.Name!=b.Name||a.Folder!=b.Folder||a.Publisher!=b.Publisher||a.Icon!=b.Icon||
                    a.Kind!=b.Kind||a.Bit32!=b.Bit32||a.CurrentUser!=b.CurrentUser){changed=true;break;}
            }
            int removed=oldById.Count;
            Icons.Invalidate(changedIcons);
            if(changed||manual||first){
                string before=Json.Write(P);P.Update(latest);
                if(Json.Write(P)!=before||!File.Exists(Files.Config))Save();
            }
            if(changed||manual||first)Data=latest;
            else{Data.Scanned=latest.Scanned;Data.ScanMs=latest.ScanMs;Data.Watches=latest.Watches;}
            if(Window!=null&&first)Window.ClearIndex();
            Icons.Retain(Data.Entries,false);
            try{
                if(changed||manual||!File.Exists(Files.Cache)||DateTime.Now-File.GetLastWriteTime(Files.Cache)>TimeSpan.FromHours(4))
                    Files.Write(Files.Cache,Json.Write(Data),true);
            }catch(Exception ex){Files.Log("保存列表",ex);LastWarning="缓存未写入，下次启动将重新检查";}
            Ready=true;
            if(LastWarning.Contains("同步遇到")||LastWarning.Contains("本次未读到"))LastWarning="";
            if(changed||manual||iconEvents)Reload();
            if(manual)Notice("同步完成   ·   新增 "+added.Count+"   移除 "+removed+"   ·   "+(Visible.Count(x=>!x.Game(P)))+" 个应用   "+Visible.Count(x=>x.Game(P))+" 款游戏"+(Data.Issues.Count>0?"   ·   "+Data.Issues.Count+" 项待检查":""));
            else if(!first&&added.Count>0&&Window!=null&&Window.IsVisible)Notice(added.Count==1?"已收录  "+added[0].Name:"已自动收录 "+added.Count+" 个新项目");
            if(!attemptedClean)ApplyClean();
            if(SetupMode)Report();
        }
        void ApplyClean(){
            if(attemptedClean||!P.CleanDesktop||!P.Dock||Dock==null||!Dock.IsVisible||Dock.ActualWidth<=140||tray==null||!tray.Visible)return;
            bool hidden;
            if(!DesktopView.TryHidden(out hidden)){LastWarning="桌面尚未就绪，已保留原图标";return;}
            attemptedClean=true;
            if(LastWarning=="桌面尚未就绪，已保留原图标")LastWarning="";
            if(!hidden)SetIcons(true);
            else{DesktopHidden=true;Dock.RefreshShelf();}
        }
        public void ScanFailed(string message){
            LastWarning=message;
            Ready=Data.Entries.Count>0;
            Busy(false);Notice(message);
            if(SetupMode)Report();
        }
        void Report(){
            if(Demo)return;
            try{
                Files.Write(Path.Combine(Files.Data,"setup.json"),Json.Write(new{
                    ready=Ready,time=DateTime.Now.ToString("s"),version=Files.Version,hotkey=Hotkey,autostart=Startup.Enabled,
                    quality=P.Quality,highRefresh=P.Quality==EffectField.HighRefresh,fxFps=Air==null?0:Air.EffectiveFps,fxDensity=Air==null?0:Air.EffectiveDensity,
                    performanceMode=P.PerformanceMode,performanceState=Air==null?null:Air.Budget.Label,performanceLimit=Air==null?0:Air.Budget.Frames,fxHardware=Air!=null&&Air.Accelerated,fxSubmitted=Air==null?0:Air.SubmittedFps,fxFallback=Air!=null&&Air.Fallback,
                    island=P.IslandEnabled,islandReady=Island!=null,islandVisible=Island!=null&&Island.IsVisible,
                    islandSuspended=Air!=null&&Air.IslandBlocked,islandFrame=Island==null?null:Island.Measurement(),
                    data=Data.Entries.Count,games=Data.Entries.Count(x=>x.Game(P)),desktop=DesktopView.Status(),dock=Dock.Measurement(),
                    watch=Sync.Count,registry=Sync.RegistryCount,alerts=Data.Issues,warning=LastWarning,cache=loadedEntries,dockMs=dockMs,readyMs=startup.ElapsedMilliseconds,protectedIcons=lease.Active
                }),false);
                SetupMode=false;
            }catch(Exception e){Files.Log("状态",e);}
        }
        public void SetIcons(bool hide){
            if(Demo){DesktopHidden=P.CleanDesktop=hide;Reload();return;}
            if(!lease.Apply(hide)){
                DesktopHidden=DesktopView.Hidden();
                P.CleanDesktop=lease.Hiding;
                Notice("桌面图标未切换，可右键桌面，选择「查看」中的「显示桌面图标」");
                return;
            }
            P.StartedClean=lease.Hiding;
            DesktopHidden=hide;P.CleanDesktop=hide;Save();Reload();
        }
        public void ToggleDesktop(){SetIcons(Demo?!DesktopHidden:!DesktopView.Hidden());}
        public void ToggleDock(){
            P.Dock=!P.Dock;
            if(!P.Dock&&DesktopHidden&&lease.Hiding)SetIcons(false);
            if(!P.Dock)P.CleanDesktop=false;
            Save();Reload();
        }
        public void ToggleIsland(){
            P.IslandEnabled=!P.IslandEnabled;
            if(Air!=null)Air.Update();
            Changed(null);
        }
        void SyncIsland(){
            if(Demo||Ending||Air==null)return;
            if(!P.IslandEnabled){
                if(Island!=null){Island.Shutdown();Island=null;}
                return;
            }
            try{
                if(Island==null)Island=new IslandWindow(this);
                Island.Configure(Air.IslandBlocked);
            }catch(Exception e){
                if(Island!=null){Island.Shutdown();Island=null;}
                Files.Log("灵动岛窗口",e);LastWarning="灵动岛暂未显示，请在设置中重新开启";
            }
        }
        public void Reload(){
            if(DockGesture!=null)DockGesture.Cancel();
            if(Window!=null)Window.ClearIndex();
            SyncIsland();
            Widgets.Configure();
            if(Dock!=null){Dock.RefreshShelf();if(!Demo){if(P.Dock)Dock.Display();else Dock.Hide();}}
            if(Window!=null&&(Demo||Window.IsVisible))Window.Rebuild(true);
        }
        public void UpdateReleaseStatus(){if(Window!=null)Window.RefreshReleaseStatus();}
        public void OpenReleasePage(){Shell(ReleaseChecker.Home);}
        internal void WeatherSource(string url){
            if(url==OpenMeteo.Site||url==OpenMeteo.GeoNames||url==OpenMeteo.License)Shell(url);
        }
        public void Notice(string text){
            if(Window!=null&&Window.IsVisible){Window.Toast(text);return;}
            if(tray!=null)try{tray.ShowBalloonTip(2200,Files.Brand,text,Forms.ToolTipIcon.Info);}catch{}
        }
        public void Save(){if(!Demo&&!Files.Save(P))Notice("偏好未能写入本机，请检查可用磁盘空间");}
        public void Changed(string message){Save();Reload();if(!String.IsNullOrEmpty(message))Notice(message);}

        public static ProcessStartInfo Command(Entry e) {
            if(e.Id.StartsWith("store:")&&Catalog.AppId(e.Link)&&e.Id=="store:"+e.Link.ToLowerInvariant())
                return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),@"shell:AppsFolder\"+e.Link){UseShellExecute=true};
            if(e.Id.StartsWith("steam:")&&Regex.IsMatch(e.Link,@"^steam://rungameid/[0-9]{1,12}$")&&e.Id=="steam:"+e.Link.Substring(e.Link.LastIndexOf('/')+1))
                return new ProcessStartInfo(e.Link){UseShellExecute=true};
            if(e.Id.StartsWith("epic:")&&Regex.IsMatch(e.Link,@"^com\.epicgames\.launcher://apps/[A-Za-z0-9_\-.]{1,120}\?action=launch&silent=true$"))
                return new ProcessStartInfo(e.Link){UseShellExecute=true};
            if(!Files.LocalPath(e.Exe)||!File.Exists(e.Exe)||!String.Equals(Path.GetExtension(e.Exe),".exe",StringComparison.OrdinalIgnoreCase)||e.Id!="exe:"+Files.Norm(e.Exe))throw new FileNotFoundException("此应用已经移动或卸载，请重新同步。");
            string launch=e.Exe;
            if(Files.LocalPath(e.Link)&&e.Link.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&File.Exists(e.Link)){
                try{if(Files.Norm(Startup.Target(e.Link))==Files.Norm(e.Exe))launch=e.Link;}catch{}
            }
            return new ProcessStartInfo(launch){WorkingDirectory=Path.GetDirectoryName(e.Exe),UseShellExecute=true};
        }
        public void Launch(Entry e) {
            if(Demo)return;
            try{
                using(var proc=Process.Start(Command(e))){}
                ShowLaunchCue(e);
                P.Recent[e.Id]=DateTime.Now.Ticks;Save();
                FinishLaunchWindow();
            }catch(System.ComponentModel.Win32Exception ex){
                if(ex.NativeErrorCode!=1223)Notice("无法启动 "+e.Title(P)+"，请检查程序或平台是否可用");
            }catch(Exception){Notice("未找到 "+e.Title(P)+"，正在重新同步");Sync.Run(false);}
        }
        internal void FinishLaunchWindow(){if(P.HideOnLaunch&&Window!=null&&Window.IsVisible)Window.Collapse();}
        void ShowLaunchCue(Entry entry){
            try{
                if(launchCue==null)launchCue=new LaunchCue();
                launchCue.Show(P,entry);
            }catch(Exception error){Files.Log("启动动效",error);}
        }
        public void PreviewLaunchCue(){ShowLaunchCue(null);}
        public void StopLaunchCue(){if(launchCue!=null)launchCue.Close();}
        void Shell(string file,string args="") {
            if(Demo)return;
            try{using(var proc=Process.Start(new ProcessStartInfo(file,args){UseShellExecute=true})){}}
            catch{Notice("Windows 未能打开此入口");}
        }
        public void OpenFolder(string f){if(Directory.Exists(f))Shell(f);else Notice("没有找到这个文件夹");}
        public void Quick(string key) {
            if(key=="桌面文件")OpenFolder(Files.Desktop);
            else if(key=="文档")OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            else if(key=="图片")OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            else if(key=="已安装的应用")Shell("ms-settings:appsfeatures");
            else if(key=="启动应用")Shell("ms-settings:startupapps");
            else if(key=="设置")Shell("ms-settings:");
            else if(key=="管理软件")Shell("appwiz.cpl");
            else {
                string arg=key=="此电脑"?"shell:MyComputerFolder":key=="回收站"?"shell:RecycleBinFolder":key=="下载"?"shell:Downloads":key=="应用文件夹"?"shell:AppsFolder":key=="网络"?"shell:NetworkPlacesFolder":"";
                if(arg!="")Shell(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),arg);
            }
        }
        public void Pin(Entry e){EditDock(layout=>layout.Toggle(e));}
        public void MovePin(Entry e,int delta){
            EditDock(layout=>{
                var f=layout.Owner(e.Id);
                return layout.Move(f==null?null:f.Id,"a:"+e.Id,delta);
            });
        }
        public ContextMenu AppMenu(Entry e){
            var m=new ContextMenu();
            m.Items.Add(UI.Item("打开",UI.Launch,delegate{Launch(e);}));
            bool pinned=e.Pinned(P),fav=P.Stars.Contains(e.Id);
            bool full=!pinned&&DockSlots.Count>=DockLayout.Limit;
            var pin=UI.Item(pinned?"从启动栏移除":full?"固定到启动栏（已满）":"固定到启动栏",pinned?UI.Unpin:UI.Pin,delegate{
                if(pinned==e.Pinned(P)&&(pinned||Data.Entries.Any(a=>a.Id==e.Id&&a.Visible(P))))Pin(e);
            });
            pin.IsEnabled=!full&&(pinned||e.Visible(P));m.Items.Add(pin);
            if(e.Visible(P))AddDockActions(m,e,pinned);
            m.Items.Add(UI.Item(fav?"取消收藏":"加入收藏",fav?UI.StarFull:UI.Star,delegate{
                if(fav)P.Stars.Remove(e.Id);else P.Stars.Add(e.Id);Changed(null);
            },UI.Yellow));
            var move=UI.Item("移动到分类","\uE8FD",null);
            foreach(string group in new[]{Groups.Game}.Concat(Cats).Distinct()){
                string name=group;
                move.Items.Add(UI.Item(name,e.Group(P)==name?UI.Check:UI.Symbol(name),delegate{
                    if(name==e.Category)P.Groups.Remove(e.Id);else P.Groups[e.Id]=name;
                    Changed("已归到「"+name+"」");
                },UI.ColorFor(name)));
            }
            if(P.Groups.ContainsKey(e.Id))move.Items.Add(UI.Item("恢复自动分类",UI.Refresh,delegate{P.Groups.Remove(e.Id);Changed(null);}));
            move.Items.Add(UI.Item("新建分类",UI.Plus,delegate{AskGroup(e);}));
            m.Items.Add(move);
            m.Items.Add(UI.Item("编辑名称",UI.Edit,delegate{
                if(Window==null||!Window.IsVisible)Show("全部应用");
                Window.Ask("编辑显示名称","留空可恢复原名，磁盘文件名会保留。",e.Title(P),s=>{
                    if(s==""||s==e.Name)P.Names.Remove(e.Id);else P.Names[e.Id]=s;Changed(null);
                });
            }));
            UI.Split(m);
            if(Directory.Exists(e.Folder))m.Items.Add(UI.Item("打开所在文件夹",UI.Folder,delegate{OpenFolder(e.Folder);}));
            m.Items.Add(UI.Item("应用详情与管理",UI.Info,delegate{if(Window==null||!Window.IsVisible)Show("首页");Window.Details(e,null);}));
            if(e.Visible(P)){
                m.Items.Add(UI.Item("从应用库隐藏",UI.Hide,delegate{P.Hidden.Add(e.Id);Changed("已隐藏，可在设置中恢复");},UI.Soft));
            }else m.Items.Add(UI.Item("恢复显示",UI.Eye,delegate{P.Hidden.Remove(e.Id);Changed(null);},UI.Mint));
            return m;
        }
        public void AskGroup(Entry e) {
            if(Window==null||!Window.IsVisible)Show("首页");
            Window.Ask("新建分类","输入分类名，最多 12 个字符。","",delegate(string s){
                if(s.Length==0||s.Length>12||new[]{"首页","全部应用","游戏库","我的收藏","最近打开","安装清单","设置","特效中心","桌面组件","已隐藏","启动栏","搜索","搜索结果","应用详情","添加应用","扫描目录","分类管理"}.Contains(s)) {Notice("这个分类名不可用");return;}
                if(!Cats.Contains(s)&&s!=Groups.Game)P.Categories.Add(s);
                if(e!=null)P.Groups[e.Id]=s;
                Changed("已保存分类「"+s+"」");
            });
        }
        public void AddPaths(string[] paths,bool gameFolder){
            int count=0;
            foreach(string path in paths)try{
                if(!Files.LocalPath(path))continue;
                if(File.Exists(path)&&(path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))){
                    if(!P.Manual.Contains(path))P.Manual.Add(path);count++;
                }else if(Directory.Exists(path)&&path.Length>3&&Files.SafeDir(path)&&!Files.Under(path,Environment.GetFolderPath(Environment.SpecialFolder.Windows))){
                    var list=gameFolder?P.ExtraGames:P.ExtraTools;
                    if(!list.Contains(path,StringComparer.OrdinalIgnoreCase))list.Add(path);
                    count++;
                }
            }catch{}
            if(count==0){Notice("请选择本机的应用、快捷方式或非系统子目录");return;}
            Save();if(!Demo)Sync.Run(true);
        }
        public void ChooseFile() {
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="应用或快捷方式|*.exe;*.lnk",Multiselect=true,DereferenceLinks=false,CheckFileExists=true,Title="添加本机应用或游戏"};
            if(dialog.ShowDialog(Window)==true)AddPaths(dialog.FileNames,false);
        }
        public void ChooseFolder(bool game){
            using(var dialog=new Forms.FolderBrowserDialog{ShowNewFolderButton=false,Description=game?"选择包含各个游戏文件夹的目录":"选择存放软件的目录"}){
                if(dialog.ShowDialog(new Owner(Window))==Forms.DialogResult.OK)AddPaths(new[]{dialog.SelectedPath},game);
            }
        }
        class Owner:Forms.IWin32Window {public IntPtr Handle{get;private set;}public Owner(System.Windows.Window w){Handle=new WindowInteropHelper(w).Handle;}}
        public void Quit(bool restore){
            if(Demo||Ending)return;
            if(Startup.Changing){Notice("正在切换登录启动方式，请稍后再退出");return;}
            if(!lease.Restore()){
                Notice("无法自动恢复，请右键桌面，选择「查看」中的「显示桌面图标」");return;
            }
            P.StartedClean=false;
            if(restore){
                P.CleanDesktop=false;
                try{Startup.Enable(false);}catch(Exception ex){
                    Files.Log("关闭自启",ex);Save();Notice("桌面已恢复，请检查 Windows 启动应用和任务计划程序中的星屿启动项");return;
                }
            }
            UI.CloseActiveMenu();StopLaunchCue();Save();Ending=true;
            Widgets.Dispose();
            if(Island!=null)Island.Shutdown();
            Action finish=delegate{Application.Current.Shutdown();};
            if(Window!=null&&Window.IsVisible&&Window.WindowState!=System.Windows.WindowState.Minimized)Window.AnimateShutdown(finish);
            else if(Dock!=null&&Dock.IsVisible)Dock.AnimateShutdown(finish);
            else finish();
        }
        public void Dispose(){
            if(lease.Active&&lease.Restore()){P.StartedClean=false;Save();}
            if(firstScan!=null)firstScan.Stop();
            SystemParameters.StaticPropertyChanged-=AnimationPreference;
            if(Dock!=null)Dock.StopMonitoring();if(launchCue!=null)launchCue.Dispose();
            if(Air!=null)Air.Dispose();
            Widgets.Dispose();
            if(Island!=null)Island.Shutdown();
            if(Sync!=null)Sync.Dispose();
            if(Updates!=null)Updates.Dispose();
            if(statusCheck!=null)statusCheck.Stop();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            if(icon!=null)icon.Dispose();
            if(messages!=null){if(Hotkey!="")UnregisterHotKey(messages.Handle,CODE);messages.Dispose();}
        }
    }
}
