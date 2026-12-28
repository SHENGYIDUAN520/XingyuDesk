using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Xingyu {
    // Mirrors only the Shell automation members used by the catalog. Never enumerate
    // the user's installed apps, including on a failed incremental refresh.
    sealed class StoreStub {
        readonly string[] names;
        public bool Missing,Changing;
        int reads;
        public StoreStub(params string[] names){this.names=names;}
        public StoreStub NameSpace(string path){return Missing||path!="shell:AppsFolder"?null:this;}
        public StoreStub Items(){return this;}
        public int Count {get{return names.Length+(Changing&&reads++>0?1:0);}}
        public object Item(int i){
            string name=names[i];
            if(name==null)throw new COMException("sample enumeration interruption");
            return new StoreItem{Path=name=="Desktop"?"desktop.exe":"Example."+name+"!App",Name=name};
        }
        internal sealed class StoreItem {
            public string Path,Name;
            public string ExtendedProperty(string key){return "";}
        }
    }
    partial class Preview {
        static Snapshot StoreDelta(Snapshot previous,StoreStub stub,Func<string,bool> removed=null){
            return new Catalog(new Prefs(),true,()=>stub,removed).Patch(previous,new ChangeSet{Work=Feeds.Store});
        }
        static void StoreChecks(){
            Files.Data=Path.Combine(target,"store-"+Guid.NewGuid().ToString("N"));
            var baseline=new Snapshot();
            baseline.Entries.Add(new Entry{Id="local",Name="Desktop"});
            baseline.Installed.Add(new Package{Kind="桌面软件",Key="local",Name="Desktop"});
            baseline.Issues.Add("Steam");
            var first=StoreDelta(baseline,new StoreStub("Alpha","Beta","Desktop","Alpha"));
            Check(first.StoreRead&&first.Entries.Count==3&&first.Installed.Count==3,"Store entries and installation records commit together without duplicates");
            var prior=first.Entries.Single(x=>x.Name=="Alpha");
            var failed=StoreDelta(first,new StoreStub{Missing=true});
            Check(!failed.StoreRead&&failed.Entries.Single(x=>x.Id==prior.Id)!=prior&&failed.Installed.Count==3
                &&failed.Issues.Any(s=>s.Contains("保留")),"missing AppsFolder retains copies and reports a stale Store list");
            using(var h=new Hub(true){Data=first}){
                h.P.PinsSet=true;h.P.Pins.Add(prior.Id);h.P.Names[prior.Id]="Custom";
                h.Updated(failed,false);
                Check(h.Pins.Single().Title(h.P)=="Custom","Store failure preserves pins and manual names");
            }
            var cached=Files.Cached();
            Check(!cached.StoreRead&&cached.Entries.Count==3&&cached.Installed.Count==3,"recover stale Store entries and installation records from cache");
            var partial=StoreDelta(cached,new StoreStub("Gamma",null));
            Check(!partial.StoreRead&&Json.Write(partial.Entries)==Json.Write(cached.Entries)
                &&Json.Write(partial.Installed)==Json.Write(cached.Installed)&&partial.Issues.Count==2,
                "discard partial Store enumeration after repeated errors without duplicating warnings");
            var empty=StoreDelta(partial,new StoreStub());
            Check(!empty.StoreRead&&empty.Entries.Count==3&&empty.Installed.Count==3,"empty AppsFolder cannot erase the last known Store list");
            var changed=StoreDelta(empty,new StoreStub("Gamma"){Changing=true});
            Check(!changed.StoreRead&&changed.Entries.Any(e=>e.Id==prior.Id),"reject AppsFolder changes during enumeration");
            var success=StoreDelta(changed,new StoreStub("Gamma","Beta"));
            Check(success.StoreRead&&success.Issues.Single()=="Steam"&&success.Entries.Count==3&&success.Installed.Count==3
                &&success.Entries.Any(x=>x.Name=="Gamma")&&!success.Entries.Any(x=>x.Name=="Alpha")
                &&!success.Installed.Any(x=>x.Key==prior.Link),"complete Store retry reconciles installs and removals and clears only its own warning");
            var loading=StoreDelta(success,new StoreStub("Desktop"),family=>family!="Example.Gamma");
            Check(!loading.StoreRead&&loading.Entries.Count==3&&loading.Installed.Count==3,
                "desktop-only AppsFolder cannot erase packages still registered at logon");
            var unavailable=StoreDelta(loading,new StoreStub("Desktop"),delegate{throw new COMException("unavailable");});
            Check(!unavailable.StoreRead&&unavailable.Entries.Count==3&&unavailable.Installed.Count==3,
                "unavailable package registration check keeps all cached Store rows");
            var removed=StoreDelta(unavailable,new StoreStub("Desktop"),family=>true);
            Check(removed.StoreRead&&removed.Entries.Single().Id=="local"&&removed.Installed.Single().Key=="local",
                "complete AppsFolder enumeration can remove the last Store app");
        }
    }
}
