using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Xingyu {
    // The icon guard uses no scheduled task or service. It only waits for the lifetime of a
    // session in which this instance actually changed the desktop's visibility flag.
    static class Bootstrap {
        [STAThread] public static int Main(string[] args) {
            if(Array.IndexOf(args,LoginTask.RegisterCommand)>=0)return LoginTask.RegisterApproved(args);
            if(args.Length==2&&args[0]=="--icon-guard")return DesktopLease.Watch(args[1]);
            return Host.Main(args);
        }
    }
    sealed class DesktopLease {
        public sealed class Journal {
            public string Token="";
            public bool Original,Requested;
            public int Owner;
            public long Born;
        }
        static string PathName {get{return Path.Combine(Files.Data,"desktop-state.json");}}
        static string EventName(string id){return @"Local\XingyuDesk.Icons."+id;}
        static Journal Read(){
            try{
                var data=Files.Read(PathName,8192);if(data.Length<2)return null;
                var j=Json.Read<Journal>(data);
                Guid id;
                if(j==null||!Guid.TryParseExact(j.Token,"N",out id)||j.Owner<=0||j.Born<=0||j.Requested==j.Original)return null;
                return j;
            }catch{return null;}
        }
        static bool IsCurrent(Journal j){var saved=Read();return saved!=null&&saved.Token==j.Token;}
        static void Clear(Journal j){
            try{if(IsCurrent(j))File.Delete(PathName);}catch(Exception e){Files.Log("清理图标状态",e);}
        }
        public static bool NeedsRestore(bool initial,bool requested,bool now){return initial!=requested&&requested==now;}
        static bool RestoreFile(Journal j){
            if(j==null||!IsCurrent(j))return true;
            bool value;
            if(!DesktopView.TryHidden(out value))return false;
            if(NeedsRestore(j.Original,j.Requested,value)&&!DesktopView.Set(j.Original))return false;
            Clear(j);return true;
        }
        static bool SameOwner(Process process,Journal j){
            try{return process!=null&&!process.HasExited&&process.Id==j.Owner&&process.StartTime.ToUniversalTime().Ticks==j.Born
                &&String.Equals(process.MainModule.FileName,Files.Self,StringComparison.OrdinalIgnoreCase);}
            catch{return false;}
        }
        public static bool Recover(){
            var j=Read();if(j==null)return !File.Exists(PathName);
            try{using(var owner=Process.GetProcessById(j.Owner))if(SameOwner(owner,j))return false;}catch(ArgumentException){}
            return RestoreFile(j);
        }
        sealed class ProcessEnded:WaitHandle {
            public ProcessEnded(Process parent){SafeWaitHandle=new SafeWaitHandle(parent.Handle,false);}
        }
        public static int Watch(string token){
            try{
                var j=Read();if(j==null||j.Token!=token)return 2;
                using(var parent=Process.GetProcessById(j.Owner))
                using(var stop=EventWaitHandle.OpenExisting(EventName(token)))
                using(var ready=EventWaitHandle.OpenExisting(EventName(token)+".ready")){
                    if(!SameOwner(parent,j))return 3;
                    using(var ended=new ProcessEnded(parent)){
                        ready.Set();
                        if(WaitHandle.WaitAny(new WaitHandle[]{stop,ended})==0)return 0;
                    }
                }
                // A graceful exit clears the journal before releasing its wait handle.
                for(int n=0;n<12;n++){
                    if(RestoreFile(j))return 0;
                    Thread.Sleep(400);
                }
                return 4;
            }catch(Exception e){Files.Log("图标恢复保护",e);return 1;}
        }
        Journal owned;
        EventWaitHandle stop;
        Process companion;
        public bool Active {get{return owned!=null;}}
        public bool Hiding {get{return Active&&owned.Requested;}}
        public bool Expected {get{return Active&&owned.Requested;}}
        void Finish(){
            if(stop!=null){try{stop.Set();}catch{}stop.Dispose();stop=null;}
            if(companion!=null){
                try{companion.WaitForExit(580);}catch{}
                companion.Dispose();companion=null;
            }
            owned=null;
        }
        bool Begin(bool original,bool target){
            if(!Recover())return false;
            using(var self=Process.GetCurrentProcess())
                owned=new Journal{Original=original,Requested=target,Owner=self.Id,Born=self.StartTime.ToUniversalTime().Ticks,Token=Guid.NewGuid().ToString("N")};
            try{
                Files.Write(PathName,Json.Write(owned),false);
                string key=EventName(owned.Token);
                stop=new EventWaitHandle(false,EventResetMode.ManualReset,key);
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,key+".ready")){
                    companion=Process.Start(new ProcessStartInfo(Files.Self,"--icon-guard "+owned.Token){
                        UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                        WorkingDirectory=Path.GetDirectoryName(Files.Self)});
                    if(companion==null||!ready.WaitOne(2500)||companion.HasExited)throw new InvalidOperationException("桌面恢复保护未就绪。");
                }
                return true;
            }catch(Exception e){
                Files.Log("准备桌面保护",e);Clear(owned);Finish();return false;
            }
        }
        public bool Apply(bool hide){
            bool before;
            if(!DesktopView.TryHidden(out before))return false;
            if(Active&&hide==owned.Original)return Restore();
            if(before==hide)return true;
            if(!Active&&!Begin(before,hide))return false;
            if(DesktopView.Set(hide))return true;
            Restore();return false;
        }
        public void CheckGuard(){
            if(!Active||companion==null||!companion.HasExited)return;
            Files.Log("图标恢复保护",new InvalidOperationException("恢复进程提前退出，尝试还原。"));
            Restore();
        }
        public bool Restore(){
            if(!Active)return Recover();
            if(!RestoreFile(owned))return false;
            Finish();return true;
        }
        public void Relinquish(){
            // Explorer's own icon toggle wins if the user changed the state externally.
            if(Active){Clear(owned);Finish();}
        }
    }
}
