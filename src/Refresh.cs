using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using System.Windows.Threading;

namespace Xingyu {
    // All enumeration is performed on a single background STA. Notifications are coalesced.
    sealed class Refresh:IDisposable {
        readonly Hub hub;
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer poll;
        readonly Dictionary<string,FileSystemWatcher> watches=new Dictionary<string,FileSystemWatcher>(StringComparer.OrdinalIgnoreCase);
        readonly System.Threading.Timer delay;
        readonly object gate=new object();
        volatile bool disposed;
        bool pending,forced;
        DateTime first;
        public bool Busy {get;private set;}
        public int Count {get{return watches.Count;}}
        // Notifications are merged on arbitrary watcher threads. Only the dispatcher starts scans.
        ChangeSet waiting=new ChangeSet(),afterScan=new ChangeSet();
        readonly List<RegistrySignal> registry=new List<RegistrySignal>();
        public int FullCount,DeltaCount;
        public int RegistryCount {get{return registry.Count(x=>x.Open);}}
        public const int ReviewMinutes=20;
        public Refresh(Hub h) {
            hub=h;dispatcher=Dispatcher.CurrentDispatcher;
            delay=new System.Threading.Timer(delegate(object state) {
                ChangeSet batch;
                lock(gate){
                    first=DateTime.MinValue;
                    batch=waiting;waiting=new ChangeSet();
                }
                if(batch.Work!=Feeds.None&&!disposed&&!dispatcher.HasShutdownStarted)
                    dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{if(hub.P.AutoSync)Start(batch,false);}));
            },null,Timeout.Infinite,Timeout.Infinite);
            poll=new DispatcherTimer(DispatcherPriority.Background,dispatcher){Interval=TimeSpan.FromMinutes(ReviewMinutes)};
            poll.Tick+=delegate{if(hub.P.AutoSync&&!Busy)Run(false);};
        }
        void Queue(Feeds signal,string changed=null,string old=null) {
            lock(gate){
                if(disposed)return;
                waiting.Work|=signal;
                if(changed!=null)waiting.Include(changed);
                if(old!=null)waiting.Include(old);
                if(first==DateTime.MinValue)first=DateTime.UtcNow;
                delay.Change((DateTime.UtcNow-first).TotalSeconds>8?80:1350,Timeout.Infinite);
            }
        }
        static bool Candidate(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            return ext==".exe"||ext==".ico"||ext==".lnk"||ext==".url"||ext==".acf"||ext==".item"||ext==".vdf"&&Path.GetFileName(path).Equals("libraryfolders.vdf",StringComparison.OrdinalIgnoreCase);
        }
        void Notified(object sender,FileSystemEventArgs e){
            try{
                if(disposed||e.FullPath.StartsWith(Files.InstallDir+"\\",StringComparison.OrdinalIgnoreCase))return;
                var renamed=e as RenamedEventArgs;
                if(Candidate(e.FullPath)||renamed!=null&&Candidate(renamed.OldFullPath)||
                    e.ChangeType!=WatcherChangeTypes.Changed&&e.Name!=null&&!Path.HasExtension(e.Name)&&e.Name.Split('\\').Length<=2&&
                    (e.ChangeType==WatcherChangeTypes.Deleted||renamed!=null||Directory.Exists(e.FullPath)))
                    Queue(Feeds.None,e.FullPath,renamed==null?null:renamed.OldFullPath);
            }catch{}
        }
        void RegisterSources(){
            if(!hub.P.AutoSync){
                foreach(var l in registry)l.Dispose();registry.Clear();
                lock(gate){delay.Change(Timeout.Infinite,Timeout.Infinite);waiting=new ChangeSet();first=DateTime.MinValue;}
                return;
            }
            if(hub.Demo||registry.Any(x=>x.Open))return;
            registry.Clear();
            Action<Feeds> notify=feed=>Queue(feed);
            foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
                registry.Add(new RegistrySignal(hive,view,@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",Feeds.Registry,notify));
                if(hive==RegistryHive.LocalMachine)
                    registry.Add(new RegistrySignal(hive,view,@"SOFTWARE\GOG.com\Games",Feeds.Gog,notify));
            }
            registry.Add(new RegistrySignal(RegistryHive.CurrentUser,RegistryView.Registry64,
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages",Feeds.Store,notify));
            registry.Add(new RegistrySignal(RegistryHive.CurrentUser,RegistryView.Registry64,@"SOFTWARE\Classes\ActivatableClasses\Package",Feeds.Store,notify));
        }
        public void Configure(){
            if(disposed)return;
            RegisterSources();
            if(hub.P.AutoSync){if(!poll.IsEnabled)poll.Start();}else poll.Stop();
            var spec=hub.P.AutoSync?hub.Data.Watches.Where(x=>x!=null&&x.Length>4).Distinct(StringComparer.OrdinalIgnoreCase).ToList():new List<string>();
            spec=spec.Where(s=>s[0]=='-'||!spec.Any(t=>t.StartsWith("+")&&!s.Equals(t,StringComparison.OrdinalIgnoreCase)&&s.Substring(1).StartsWith(t.Substring(1)+"\\",StringComparison.OrdinalIgnoreCase))).ToList();
            foreach(string old in watches.Keys.Except(spec,StringComparer.OrdinalIgnoreCase).ToArray()){
                watches[old].Dispose();watches.Remove(old);
            }
            foreach(string pair in spec) {
                if(watches.ContainsKey(pair)||watches.Count>=64)continue;
                try {
                    string dir=pair.Substring(1);
                    bool manifest=dir.EndsWith(@"\steamapps",StringComparison.OrdinalIgnoreCase)||dir.EndsWith(@"\Manifests",StringComparison.OrdinalIgnoreCase);
                    bool shortcuts=dir.EndsWith(@"\Start Menu\Programs",StringComparison.OrdinalIgnoreCase);
                    // Recursive game trees can write log files many times a second. Only subscribe
                    // to last-write notifications on manifest and Start menu locations.
                    var watcher=new FileSystemWatcher(dir,"*"){
                        IncludeSubdirectories=pair[0]=='+',NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|(manifest||shortcuts?NotifyFilters.LastWrite:0),
                        InternalBufferSize=32768
                    };
                    watcher.Created+=Notified;watcher.Changed+=Notified;watcher.Deleted+=Notified;watcher.Renamed+=Notified;
                    watcher.Error+=delegate{if(!disposed)Queue(Feeds.Full);};
                    try{watcher.EnableRaisingEvents=true;watches.Add(pair,watcher);}catch{watcher.Dispose();throw;}
                }catch(Exception ex){Files.Log("监听本地目录",ex);}
            }
        }
        public void Run(bool manual){Start(new ChangeSet{Work=Feeds.Full},manual);}
        void Start(ChangeSet changes,bool manual){
            if(disposed||hub.Ending)return;
            if(Busy){pending=true;forced|=manual;afterScan.Merge(changes);return;}
            Busy=true;hub.Busy(true);
            var p=hub.P.Clone();var old=hub.Data;
            bool full=changes.Needs(Feeds.Full)||old.Entries.Count==0;
            Thread t=new Thread(delegate(){
                Snapshot next=null;
                try{
                    var catalog=new Catalog(p,hub.Demo);
                    if(full)next=catalog.Run();
                    else{
                        try{next=catalog.Patch(old,changes);full=catalog.FullScan;}
                        catch(Exception error){
                            Files.Log("增量同步，转完整校验",error);full=true;next=new Catalog(p,hub.Demo).Run();
                        }
                    }
                }catch(Exception ex){Files.Log("同步索引",ex);}
                if(disposed||dispatcher.HasShutdownStarted)return;
                dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    Busy=false;if(disposed||hub.Ending)return;
                    try{
                        if(full)FullCount++;else DeltaCount++;
                        if(next==null||next.Entries.Count==0){hub.ScanFailed("本次未读到应用，已保留上次结果");return;}
                        if(!next.StoreRead&&old.StoreRead){
                            next.Entries.AddRange(old.Entries.Where(e=>e.Id.StartsWith("store:")&&!next.Entries.Any(n=>n.Id==e.Id)));
                            next.Installed.AddRange(old.Installed.Where(x=>x.Kind=="商店应用"&&!next.Installed.Any(y=>y.Kind==x.Kind&&y.Key==x.Key)));next.StoreRead=true;
                            next.Issues.Add("商店暂时未响应，已保留上次结果");
                        }
                        if((next.Issues.Contains("系统快捷方式")||next.Issues.Contains("快捷方式")||next.Issues.Contains("本机安装记录"))&&old.Entries.Count>0){
                            next.Entries.AddRange(old.Entries.Where(e=>!String.IsNullOrEmpty(e.Exe)&&File.Exists(e.Exe)&&!next.Entries.Any(n=>n.Id==e.Id)));
                        }
                        if(next.Issues.Contains("本机安装记录")||next.Issues.Contains("部分安装记录无法读取")){
                            var have=new HashSet<string>(next.Installed.Select(x=>Management.Id(x)),StringComparer.OrdinalIgnoreCase);
                            next.Installed.AddRange(old.Installed.Where(x=>x.Kind!="商店应用"&&have.Add(Management.Id(x))));
                        }
                        Icons.Invalidate(manual?old.Entries.Select(e=>e.Icon):changes.Paths.AsEnumerable());
                        hub.Updated(next,manual,changes.Paths.Count>0);
                        Configure();
                    }catch(Exception ex){Files.Log("更新索引",ex);hub.ScanFailed("同步遇到问题，请稍后按 F5 重试");}
                    finally{
                        hub.Busy(false);
                        if(pending&&!disposed){
                            bool m=forced;pending=forced=false;
                            var request=afterScan;afterScan=new ChangeSet();
                            if(m||hub.P.AutoSync)Start(request,m);
                        }
                    }
                }));
            }){Name=full?"本机完整校验":"增量同步",IsBackground=true,Priority=ThreadPriority.BelowNormal};
            t.SetApartmentState(ApartmentState.STA);t.Start();
        }
        public void Dispose(){
            lock(gate){disposed=true;delay.Dispose();}
            foreach(var item in registry)item.Dispose();registry.Clear();
            poll.Stop();foreach(var v in watches.Values)v.Dispose();watches.Clear();
        }
    }
}
