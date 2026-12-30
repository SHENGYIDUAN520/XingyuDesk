using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Xingyu {
    [Flags]
    enum IslandParts { None=0,Cpu=1,Ram=2,Gpu=4,Temperature=8,Network=16,Battery=32,Media=64,All=127 }
    enum IslandPage { Summary,Devices,Players }

    // One owner per island. Hardware and Bluetooth have independent, serialized
    // workers. An old result must never paint over a new view after a lock/hide.
    sealed class IslandModules:IDisposable {
        readonly IslandFace face;
        readonly Dispatcher dispatcher;
        readonly Func<IIslandHardware> create;
        readonly IslandPower power;
        readonly Stopwatch watch=Stopwatch.StartNew();
        IIslandHardware hardware;
        Task<IslandStats> sample;
        Task<IslandBattery[]> scan;
        CancellationTokenSource scanning;
        double nextStats,nextDevices;
        IslandParts watching;
        bool devices,disposed;
        int version,powerVersion;

        internal static IslandParts Parts(Prefs p){
            return (p.IslandCpu?IslandParts.Cpu:0)|(p.IslandRam?IslandParts.Ram:0)|
                (p.IslandGpu?IslandParts.Gpu:0)|(p.IslandTemperature?IslandParts.Temperature:0)|
                (p.IslandNetwork?IslandParts.Network:0)|(p.IslandBattery?IslandParts.Battery:0)|
                (p.IslandMedia?IslandParts.Media:0);
        }
        public IslandModules(IslandFace face,Func<IIslandHardware> create,IDevicePower source){
            this.face=face;this.create=create;
            dispatcher=face.Dispatcher;power=new IslandPower(source);
        }
        internal void Update(bool visible){
            if(disposed)return;
            double now=watch.Elapsed.TotalSeconds;
            var wanted=visible&&face.SummaryVisible?
                face.Parts&(IslandParts.Gpu|IslandParts.Temperature|IslandParts.Network):IslandParts.None;
            if(wanted!=watching){
                StopStats();watching=wanted;nextStats=0;
                face.SetStats(IslandStats.Unknown);
            }
            if(wanted!=IslandParts.None&&sample==null&&now>=nextStats)ReadStats(now);
            bool show=visible&&face.Expanded&&face.Page==IslandPage.Devices&&face.Has(IslandParts.Battery);
            if(devices!=show){
                devices=show;powerVersion++;nextDevices=0;
                if(scanning!=null)scanning.Cancel();
                face.SetDevices(null,false);
            }
            if(show&&scan==null&&now>=nextDevices)ReadDevices(now);
        }
        void ReadStats(double now){
            int ticket=version;
            nextStats=now+((watching&IslandParts.Network)!=0||hardware==null?.85:1.85);
            var mode=watching;
            var worker=hardware??(hardware=create());
            sample=Task.Run(()=>worker.Read((mode&IslandParts.Gpu)!=0,(mode&IslandParts.Temperature)!=0,
                (mode&IslandParts.Network)!=0,now));
            sample.ContinueWith(t=>{
                bool ok=t.Exception==null&&!t.IsCanceled;
                if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    sample=null;
                    if(disposed)return;
                    if(ticket!=version){
                        if(watching!=IslandParts.None)ReadStats(watch.Elapsed.TotalSeconds);
                        return;
                    }
                    face.SetStats(ok?t.Result:IslandStats.Unknown);
                    if(!ok)nextStats=watch.Elapsed.TotalSeconds+5;
                }));
            },TaskScheduler.Default);
        }
        void ReadDevices(double now){
            nextDevices=now+IslandPower.Interval;
            int ticket=powerVersion;
            var cancel=scanning=new CancellationTokenSource();
            scan=Task.Run(()=>power.Read(cancel.Token));
            scan.ContinueWith(t=>{
                bool ok=t.Exception==null&&!t.IsCanceled;
                if(dispatcher.HasShutdownStarted){cancel.Dispose();return;}
                dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    scanning=null;scan=null;cancel.Dispose();
                    if(disposed)return;
                    if(ticket==powerVersion)face.SetDevices(ok?t.Result:null,!ok);
                    else if(devices)ReadDevices(watch.Elapsed.TotalSeconds);
                }));
            },TaskScheduler.Default);
        }
        void StopStats(){
            version++;
            var old=hardware;var pending=sample;
            // Keep the pending slot occupied until the worker finishes. Rapid
            // open/close gestures cannot start simultaneous PDH initializations.
            hardware=null;
            if(old==null)return;
            Action release=delegate{try{old.Dispose();}catch{}};
            if(pending==null)Task.Run(release);
            else pending.ContinueWith(t=>release(),TaskScheduler.Default);
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;StopStats();
            if(scanning!=null)scanning.Cancel();
        }
    }
}
