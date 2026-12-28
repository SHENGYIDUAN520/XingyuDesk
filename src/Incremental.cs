using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Xingyu {
    [Flags] internal enum Feeds {
        None=0,Files=1,Links=2,Registry=4,Store=8,Steam=16,Epic=32,Gog=64,Full=128
    }
    sealed class ChangeSet {
        public Feeds Work;
        public readonly HashSet<string> Paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Needs(Feeds mask){return (Work&mask)!=0;}
        public void Include(string path){
            if(Paths.Count>=160){Work|=Feeds.Full;return;}
            if(!Files.LocalPath(path))return;
            Paths.Add(path);
            string ext=Path.GetExtension(path).ToLowerInvariant();
            switch(ext){
                case ".acf":Work|=Feeds.Steam;break;
                case ".item":Work|=Feeds.Epic;break;
                case ".vdf":Work|=Feeds.Full;break;
                case ".lnk":case ".url":Work|=Feeds.Links;break;
                default:Work|=Feeds.Files;break;
            }
        }
        public void Merge(ChangeSet next){Work|=next.Work;foreach(string p in next.Paths)Include(p);}
    }
    // Watch the same per-user and machine installation records we already read. No registry writes.
    sealed class RegistrySignal:IDisposable {
        internal interface IKey:IDisposable {bool Arm(AutoResetEvent signal);}
        sealed class NativeKey:IKey {
            [DllImport("advapi32.dll")]
            static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key,bool tree,uint mask,SafeWaitHandle signal,bool async);
            readonly RegistryKey key;
            NativeKey(RegistryKey value){key=value;}
            public static IKey Open(RegistryHive hive,RegistryView view,string path){
                using(var root=RegistryKey.OpenBaseKey(hive,view)){
                    var k=root.OpenSubKey(path,false);
                    return k==null?null:new NativeKey(k);
                }
            }
            public bool Arm(AutoResetEvent signal){return RegNotifyChangeKeyValue(key.Handle,true,0x10000005,signal.SafeWaitHandle,true)==0;}
            public void Dispose(){key.Dispose();}
        }
        readonly object gate=new object();
        readonly Func<IKey> openKey;
        readonly Action<Feeds> changed;
        readonly Feeds feed;
        readonly Timer retry;
        readonly int retryMs;
        IKey key;
        AutoResetEvent signal;
        RegisteredWaitHandle listener;
        bool closed;
        public RegistrySignal(RegistryHive hive,RegistryView view,string path,Feeds changes,Action<Feeds> action)
            :this(changes,action,()=>NativeKey.Open(hive,view,path),30000){}
        internal RegistrySignal(Feeds changes,Action<Feeds> action,Func<IKey> open,int intervalMs){
            changed=action;feed=changes;openKey=open;retryMs=intervalMs;
            retry=new Timer(delegate{Connect(true);},null,Timeout.Infinite,Timeout.Infinite);
            Connect(false);
        }
        public bool Open{get{lock(gate)return listener!=null;}}
        void Connect(bool recovered){
            lock(gate){
                if(closed||listener!=null)return;
                try{
                    key=openKey();
                    if(key==null){Retry();return;}
                    signal=new AutoResetEvent(false);
                    if(!key.Arm(signal)){Retry();return;}
                    listener=ThreadPool.RegisterWaitForSingleObject(signal,Triggered,signal,Timeout.Infinite,false);
                }catch{Retry();return;}
                // Catch changes missed while this one key was absent or inaccessible.
                if(recovered)Notify();
            }
        }
        void Notify(){
            try{changed(feed);}
            catch(Exception ex){Files.Log("安装变更通知",ex);Retry();}
        }
        void Triggered(object source,bool timeout){
            lock(gate){
                // An unregistered wait may still have a callback queued for the old key.
                if(closed||source!=signal)return;
                try{if(!key.Arm(signal))Retry();}catch{Retry();}
                Notify();
            }
        }
        void Disconnect(){
            if(listener!=null){listener.Unregister(null);listener=null;}
            if(key!=null){key.Dispose();key=null;}
            if(signal!=null){signal.Dispose();signal=null;}
        }
        void Retry(){
            Disconnect();
            if(!closed)retry.Change(retryMs,Timeout.Infinite);
        }
        public void Dispose(){
            lock(gate){
                if(closed)return;closed=true;
                retry.Dispose();Disconnect();
            }
        }
    }

    sealed partial class Catalog {
        // Reuse unaffected sources and only revisit relevant application/game subtrees.
        // A duplicate set of Entry objects prevents the background STA from mutating the live UI.
        readonly HashSet<string> focus=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool restricted;
        bool Affected(string f){
            return !restricted||focus.Any(d=>Files.Under(f,d)||Files.Under(d,f));
        }
        static bool ManagedPlatform(Entry e){return e.Platform=="Steam"||e.Platform=="Epic"||e.Platform=="GOG"||e.Id.StartsWith("steam:");}
        public Snapshot Patch(Snapshot old,ChangeSet changes){
            if(old==null||old.Entries.Count==0||changes.Needs(Feeds.Full))return Run(old);
            var elapsed=Stopwatch.StartNew();
            bool links=changes.Needs(Feeds.Links);
            bool reg=changes.Needs(Feeds.Registry);
            bool store=changes.Needs(Feeds.Store);
            bool steam=changes.Needs(Feeds.Steam);
            bool epic=changes.Needs(Feeds.Epic);
            bool gog=changes.Needs(Feeds.Gog);
            bool manual=false;
            if(!store)data.StoreRead=old.StoreRead;
            data.GameRoots.AddRange(old.GameRoots);data.SoftwareRoots.AddRange(old.SoftwareRoots);data.Watches.AddRange(old.Watches);
            var linkRoots=new[]{Files.Desktop,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)};
            var gameRoots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toolRoots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string path in changes.Paths){
                if(prefs.Manual.Any(k=>Same(k,path)||Files.Under(k,path)))manual=true;
                if(!isolated&&linkRoots.Any(x=>Files.Under(path,x))&&!changes.Needs(Feeds.Steam))links=true;
                if(Files.Under(path,EpicPath))epic=true;
                if(Is(path,@"\\steamapps\\(?:libraryfolders\.vdf|appmanifest_\d+\.acf)$"))steam=true;
                if(steam&&Same(Path.GetExtension(path),".acf")&&old.Watches.Any(x=>x.Length>2&&Same(x.Substring(1),Path.GetDirectoryName(path))))continue;
                var roots=old.GameRoots.Concat(old.SoftwareRoots).Where(r=>Files.Under(path,r)).OrderByDescending(r=>r.Length).ToArray();
                if(roots.Length==0){
                    if(Files.Under(path,PF)||Files.Under(path,PF86))reg=true;
                    continue;
                }
                string root=roots[0];
                if(Same(path,root))return Run(old);
                string leaf=path.Substring(root.Length).TrimStart('\\').Split('\\')[0];
                if(leaf==""||Is(leaf,@"^(?:steam|steamlibrary|steamapps|wegameapps)$"))return Run(old);
                focus.Add(Path.Combine(root,leaf));
                if(old.GameRoots.Contains(root,StringComparer.OrdinalIgnoreCase))gameRoots.Add(root);else toolRoots.Add(root);
            }
            bool directories=focus.Count!=0;
            if(isolated&&(reg||store&&storeShell==null||epic||gog||links))throw new InvalidOperationException("示例模式仅处理指定的演示目录");
            if(links)manual=true;
            data.Issues.AddRange(old.Issues.Where(i=>!(manual&&i.StartsWith("自选入口"))&&!(reg&&i.Contains("安装记录"))&&!(store&&i.Contains("商店"))&&!(steam&&i.Contains("Steam"))&&!(epic&&i.Contains("Epic"))));
            foreach(var pkg in old.Installed){
                if(pkg.Kind=="商店应用"?store:reg)continue;
                data.Installed.Add(pkg);
                if(pkg.Key.StartsWith("Steam App "))steamInfo[pkg.Key.Substring(10)]=pkg;
            }
            foreach(var spec in old.Watches){
                if(spec.Length<3)continue;
                string dir=spec.Substring(1);
                if(Same(Path.GetFileName(dir),"steamapps"))SteamRoot(Path.GetDirectoryName(dir));
            }
            restricted=directories;
            foreach(var prior in old.Entries){
                var e=prior.Copy();
                if(steam&&e.Id.StartsWith("steam:")||epic&&e.Id.StartsWith("epic:")||gog&&e.Source=="GOG")continue;
                if(store&&e.Id.StartsWith("store:",StringComparison.OrdinalIgnoreCase))continue;
                if(reg&&e.Source=="安装记录")continue;
                if(links&&(e.Source=="开始菜单"||e.Source=="桌面"||e.Source=="Windows"&&e.Link!=""))continue;
                if(manual&&e.Source=="手动添加")continue;
                if(directories&&Files.LocalPath(e.Exe)&&Affected(e.Exe)&&!ManagedPlatform(e)
                    &&(e.Source=="本地游戏"||e.Source=="WeGame"||e.Source=="便携软件"||e.Source=="游戏目录"||e.Source=="软件目录"))continue;
                if(Files.LocalPath(e.Exe)&&(reg||directories&&Affected(e.Exe)||changes.Paths.Contains(e.Exe))&&!File.Exists(e.Exe))continue;
                if(!String.IsNullOrEmpty(e.Link)&&e.Link.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&!File.Exists(e.Link))e.Link="";
                if(ManagedPlatform(e))Unique(managed,e.Folder);
                found[e.Id]=e;
            }
            restricted=false;
            try{
                if(links||manual||directories)ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                if(reg)RegistryApps();
                if(steam)Steam();
                if(epic)Epic();
                if(gog)Gog();
                if(links)Shortcuts();
                if(store)ModernApps(old);
                if(reg||links)Registered();
                if(manual)Manual();
                restricted=directories;
                foreach(string root in gameRoots)GameDirectory(root);
                foreach(string root in toolRoots)SoftwareDirectory(root);
            }finally{Files.Release((object)ws);}
            data.Entries=found.Values.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            data.Installed=data.Installed.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            data.Scanned=DateTime.Now;data.ScanMs=(int)elapsed.ElapsedMilliseconds;
            return data;
        }
    }
}
