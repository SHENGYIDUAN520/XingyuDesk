using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Xingyu {
    // Only the engine in this desktop session matters. Never inspect window
    // titles, wallpaper files, install directories or audio session contents.
    sealed class WallpaperAudio:IDisposable {
        // Query process names once per negative check. Do not enumerate every
        // process and its threads once per possible wallpaper host name.
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ProcessEntry {
            public uint Size,Usage,Pid;
            public UIntPtr Heap;
            public uint Module,Threads,Parent;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags,uint pid);
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern bool Process32First(SafeFileHandle snapshot,ref ProcessEntry entry);
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern bool Process32Next(SafeFileHandle snapshot,ref ProcessEntry entry);
        static readonly string[] Hosts={"wallpaper64.exe","wallpaper32.exe","wallpaper_engine.exe",
            "webwallpaper32.exe","webwallpaper64.exe"};
        internal static bool IsHost(string name){
            foreach(string host in Hosts)if(String.Equals(name,host,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        readonly int session;
        Process engine;
        internal bool Confirmed{get{return engine!=null;}}
        public WallpaperAudio(){using(var self=Process.GetCurrentProcess())session=self.SessionId;}
        public bool Present(){
            try{
                if(engine!=null&&!engine.HasExited)return true;
                Dispose();
                using(var snapshot=CreateToolhelp32Snapshot(2,0)){
                    if(snapshot.IsInvalid)return true;
                    var item=new ProcessEntry{Size=(uint)Marshal.SizeOf(typeof(ProcessEntry))};
                    if(!Process32First(snapshot,ref item))return true;
                    do{
                        if(!IsHost(item.Name))continue;
                        Process candidate=null;
                        try{
                            candidate=Process.GetProcessById((int)item.Pid);
                            if(candidate.SessionId==session&&!candidate.HasExited){
                                engine=candidate;return true;
                            }
                        }catch(ArgumentException){} // Host exited during enumeration.
                        catch(InvalidOperationException){}
                        finally{if(candidate!=null&&engine!=candidate)candidate.Dispose();}
                    }while(Process32Next(snapshot,ref item));
                    return Marshal.GetLastWin32Error()!=18; // ERROR_NO_MORE_FILES
                }
            }catch{Dispose();return true;} // Prefer the non-capturing path when access is unavailable.
        }
        public void Dispose(){if(engine!=null)engine.Dispose();engine=null;}
    }

    // Two mirrored halves show recent real peaks, newest at the centre. They
    // represent time, not FFT bins. No samples or raw audio buffers are read.
    sealed class PeakHistory {
        const int Half=SpectrumAnalyzer.Bands/2;
        readonly double[] ring=new double[Half];
        int newest,remaining;
        public void Reset(){remaining=0;Array.Clear(ring,0,ring.Length);}
        public double[] Push(double level){
            newest=(newest+1)%Half;
            double v=level>=.001&&level<=1?Math.Sqrt(level):0;
            ring[newest]=v;
            if(v>0)remaining=Half;else if(remaining>0)remaining--;
            if(remaining==0)return null;
            var levels=new double[Half*2];
            for(int n=0;n<Half;n++)levels[Half-1-n]=levels[Half+n]=ring[(newest+Half-n)%Half];
            return levels;
        }
    }

    sealed partial class AudioSpectrum {
        [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Meter {
            [PreserveSig]int GetPeakValue(out float value);
        }
        readonly bool forceMeter,preferSpectrum;
        volatile bool metering;
        internal bool MeterOnly{get{return connected&&metering;}}
        // Explicitly requested real spectrum is per-machine opt-in. A forced
        // meter (diagnostics) and the default wallpaper-safe policy stay safe.
        internal static bool UseMeter(bool force,bool prefer,bool wallpaper){return force||!prefer&&wallpaper;}
        readonly object wake=new object();
        bool Wait(int milliseconds){
            lock(wake){if(!stop)Monitor.Wait(wake,milliseconds);return !stop;}
        }
        static bool Muted(Volume volume){
            if(volume==null)return false;
            bool muted;float gain;
            return volume.GetMute(out muted)>=0&&muted||volume.GetMasterScalar(out gain)>=0&&gain<.005;
        }
        static bool EndpointChanged(Devices devices,string id){
            Device current=null;
            try{OK(devices.GetDefaultAudioEndpoint(0,1,out current));return Id(current)!=id;}
            finally{Release(current);}
        }
        internal static int RetryDelay(int failures){
            return Math.Min(15000,600<<Math.Max(0,Math.Min(failures-1,5)));
        }
        internal static int FailureCount(int prior,bool opened,long elapsed){
            // An endpoint may initialize successfully, then fail on every read.
            // Only an established stream earns a fresh short retry.
            return opened&&elapsed>=3000?1:Math.Min(prior+1,6);
        }
        void Work(){
            int failures=0;
            using(var engine=new WallpaperAudio()){
                while(!stop){
                    bool meter=UseMeter(forceMeter,preferSpectrum,!forceMeter&&!preferSpectrum&&engine.Present());
                    bool retry=false;
                    var started=Stopwatch.StartNew();
                    try{
                        metering=meter;
                        Run(engine,meter);
                        failures=0;
                    }catch(Exception error){
                        failures=FailureCount(failures,connected,started.ElapsedMilliseconds);
                        if(!stop&&failures==2)Files.Log("系统音频律动",error);
                        retry=true;
                    }finally{connected=false;latest=Silent;}
                    if(!stop)Wait(retry?RetryDelay(failures):80);
                }
            }
        }
        void ReadPeaks(Devices devices,Device device,string id,Volume volume,WallpaperAudio engine){
            Meter meter=null;
            try{
                object obj;
                var iid=typeof(Meter).GUID;
                OK(device.Activate(ref iid,23,IntPtr.Zero,out obj));meter=(Meter)obj;
                connected=true;
                var clock=Stopwatch.StartNew();
                var history=new PeakHistory();
                long next=1800;
                while(!stop){
                    float peak;
                    OK(meter.GetPeakValue(out peak));
                    if(Muted(volume)){history.Reset();latest=Silent;}
                    else latest=history.Push(peak)??Silent;
                    if(clock.ElapsedMilliseconds>=next){
                        next=clock.ElapsedMilliseconds+1800;
                        if(EndpointChanged(devices,id)||!forceMeter&&!engine.Present())break;
                    }
                    Wait(latest==Silent?75:32);
                }
            }finally{Release(meter);}
        }
    }
}
