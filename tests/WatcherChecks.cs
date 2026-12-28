using System;
using System.Threading;

namespace Xingyu {
    partial class Preview {
        // Exercise the actual thread-pool wait and reconnect timer without touching the registry.
        sealed class TestKey:RegistrySignal.IKey {
            public AutoResetEvent Signal;
            public volatile bool Deleted;
            public int Arms,Disposals;
            public bool Arm(AutoResetEvent signal){
                Signal=signal;Interlocked.Increment(ref Arms);
                return !Deleted;
            }
            public void Dispose(){Interlocked.Increment(ref Disposals);}
        }
        static void WatcherChecks(){
            var stable=new TestKey();
            var first=new TestKey();
            var second=new TestKey();
            var third=new TestKey();
            TestKey available=null;
            int accepted=0,notices=0,failNext=0,attempts=0;
            using(var live=new RegistrySignal(Feeds.Registry,f=>{
                if(f==Feeds.Registry)Interlocked.Increment(ref accepted);
            },()=>stable,75))
            using(var recovering=new RegistrySignal(Feeds.Store,f=>{
                if(Interlocked.Exchange(ref failNext,0)!=0)throw new InvalidOperationException("test notification");
                if(f==Feeds.Store)Interlocked.Increment(ref notices);
            },delegate{
                if(Interlocked.Increment(ref attempts)==2)throw new UnauthorizedAccessException();
                return Interlocked.Exchange(ref available,null);
            },75)){
                Check(live.Open&&!recovering.Open&&accepted==0&&notices==0,"missing registry key leaves healthy source armed");
                stable.Signal.Set();
                Check(Until(()=>Volatile.Read(ref accepted)==1&&Volatile.Read(ref attempts)>=2,3000)&&notices==0,
                    "registry retry tolerates access errors without generating spurious scans");
                Interlocked.Exchange(ref available,first);
                Check(Until(()=>recovering.Open&&notices==1,3000),"reconnect after missing key requests one source refresh");
                first.Deleted=true;first.Signal.Set();
                Check(Until(()=>!recovering.Open&&notices==2&&first.Disposals==1,3000),
                    "failed re-arm delivers the last change and releases that key");
                Interlocked.Exchange(ref available,second);
                Check(Until(()=>recovering.Open&&notices==3,3000)&&stable.Arms==2&&stable.Disposals==0,
                    "recreated key catches up without rebuilding healthy listeners");
                Interlocked.Exchange(ref failNext,1);second.Signal.Set();
                Check(Until(()=>!recovering.Open&&second.Disposals==1,3000),"callback failure schedules recovery");
                Interlocked.Exchange(ref available,third);
                Check(Until(()=>recovering.Open&&notices==4,3000),"retry compensates for failed callback");
                third.Signal.Set();
                Check(Until(()=>recovering.Open&&notices==5&&third.Arms==2,3000),"repaired watcher receives later notifications");
            }
            Check(stable.Disposals==1&&third.Disposals==1,"disposal releases healthy and repaired registry keys");
            using(var waiting=new RegistrySignal(Feeds.Gog,f=>{},delegate{Interlocked.Increment(ref attempts);return null;},75)){
                waiting.Dispose();
                int stopped=Volatile.Read(ref attempts);
                Check(!Until(()=>Volatile.Read(ref attempts)!=stopped,200),"disabling sync cancels outstanding registry retry");
            }
        }
    }
}
