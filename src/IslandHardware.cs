using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Xingyu {
    struct IslandStats {
        public int Gpu,Temperature;
        public double Upload,Download;
        public static IslandStats Unknown{get{return new IslandStats{Gpu=-1,Temperature=-1,Upload=-1,Download=-1};}}
    }

    // Use only interface counters. No packets, IP addresses, network names or
    // individual connections are inspected. The desktop build targets x64 only.
    sealed class IslandNetwork {
        [DllImport("iphlpapi.dll")]static extern uint GetIfTable2(out IntPtr table);
        [DllImport("iphlpapi.dll")]static extern void FreeMibTable(IntPtr table);
        // MIB_IF_ROW2 (netioapi.h). Skip the strings and address buffers.
        [StructLayout(LayoutKind.Explicit,Size=1352)]
        internal struct Row {
            [FieldOffset(0)]public ulong Id;
            [FieldOffset(1128)]public uint Type;
            [FieldOffset(1152)]public byte Flags;
            [FieldOffset(1156)]public uint State;
            [FieldOffset(1164)]public uint Media;
            [FieldOffset(1208)]public ulong Received;
            [FieldOffset(1280)]public ulong Sent;
            public bool Online{get{return State==1&&Type!=24&&Type!=131&&Media!=2&&(Flags&0x72)==0;}}
            public bool Physical{get{return (Flags&1)!=0;}}
        }
        Dictionary<ulong,Row> previous=new Dictionary<ulong,Row>();
        double last;
        internal static List<Row> Rows(){
            IntPtr table;
            if(IntPtr.Size!=8||GetIfTable2(out table)!=0||table==IntPtr.Zero)return null;
            try{
                int count=Marshal.ReadInt32(table);
                if(count<0||count>65536)return null;
                var rows=new List<Row>();
                int size=Marshal.SizeOf(typeof(Row));
                for(int i=0;i<count;i++){
                    var r=(Row)Marshal.PtrToStructure(IntPtr.Add(table,8+size*i),typeof(Row));
                    if(r.Online)rows.Add(r);
                }
                return rows;
            }finally{FreeMibTable(table);}
        }
        internal void Update(List<Row> rows,double now,ref IslandStats result){
            double elapsed=now-last,up=0,down=0;
            last=now;
            var next=new Dictionary<ulong,Row>();
            bool has=false;
            if(rows!=null){
                // Avoid counting VPN/virtual interfaces as well as the physical link.
                bool physical=rows.Exists(r=>r.Online&&r.Physical);
                foreach(var r in rows){
                    if(!r.Online||physical&&!r.Physical||next.ContainsKey(r.Id))continue;
                    next[r.Id]=r;
                    Row old;
                    if(elapsed<.15||elapsed>8||!previous.TryGetValue(r.Id,out old)||
                        r.Received<old.Received||r.Sent<old.Sent)continue;
                    up+=r.Sent-old.Sent;down+=r.Received-old.Received;has=true;
                }
            }
            previous=next;
            result.Upload=has?up/elapsed:-1;result.Download=has?down/elapsed:-1;
        }
    }

    // WDDM GPU Engine counters are per process. Sum by physical engine first,
    // then use the busiest engine and the same adapter's temperature.
    sealed class IslandGpu:IDisposable {
        const uint MoreData=0x800007D2,Format=0x00000200|0x00008000; // DOUBLE | NOCAP100
        [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhOpenQueryW(string file,IntPtr user,out IntPtr query);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
        [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")]static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr buffer);
        [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr query);
        [StructLayout(LayoutKind.Sequential)]struct Counter{public IntPtr Name;public uint State;public double Value;}
        [StructLayout(LayoutKind.Sequential)]struct Adapters{public uint Count;public IntPtr Items;}
        [StructLayout(LayoutKind.Sequential)]struct Adapter{public uint Handle,Low,High,Outputs;public int Precise;}
        [StructLayout(LayoutKind.Sequential)]struct Query{public uint Handle,Type;public IntPtr Buffer;public uint Length;}
        [StructLayout(LayoutKind.Sequential)]struct Perf{
            public uint Node;
            public ulong MemoryFrequency,Maximum,MaximumOC,Bandwidth,BusBandwidth;
            public uint Rpm,Power,Temperature;
            public byte PowerOverride;
        }
        [DllImport("gdi32.dll")]static extern int D3DKMTEnumAdapters2(ref Adapters adapters);
        [DllImport("gdi32.dll")]static extern int D3DKMTCloseAdapter(ref uint handle);
        [DllImport("gdi32.dll")]static extern int D3DKMTQueryAdapterInfo(ref Query request);
        IntPtr query,counter;
        internal struct Target {
            public uint Low,High,Physical;
            public bool Known;
        }
        internal static bool ParseEngine(string name,out string engine){
            engine=null;
            if(String.IsNullOrEmpty(name))return false;
            int start=name.IndexOf("luid_0x",StringComparison.OrdinalIgnoreCase);
            int end=name.IndexOf("_engtype_",StringComparison.OrdinalIgnoreCase);
            if(start<0||end<=start)return false;
            engine=name.Substring(start,end-start);
            // Validate distinct accumulated keys in Busiest, not once per
            // process for each adapter engine on every PDH sample.
            return true;
        }
        internal static Target ParseTarget(string engine){
            var r=new Target();
            if(String.IsNullOrEmpty(engine))return r;
            var parts=engine.Split('_');
            uint index;
            if(parts.Length==7&&parts[0].Equals("luid",StringComparison.OrdinalIgnoreCase)&&
                parts[1].Length==10&&parts[2].Length==10&&parts[1].StartsWith("0x",StringComparison.OrdinalIgnoreCase)&&
                parts[2].StartsWith("0x",StringComparison.OrdinalIgnoreCase)&&
                parts[3].Equals("phys",StringComparison.OrdinalIgnoreCase)&&parts[5].Equals("eng",StringComparison.OrdinalIgnoreCase)&&
                UInt32.TryParse(parts[1].Substring(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out r.High)&&
                UInt32.TryParse(parts[2].Substring(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out r.Low)&&
                UInt32.TryParse(parts[4],out r.Physical)&&UInt32.TryParse(parts[6],out index))r.Known=true;
            return r;
        }
        internal static int Busiest(Dictionary<string,double> engines,out Target target){
            double best=-1;target=new Target();
            foreach(var e in engines){
                if(!Double.IsNaN(e.Value)&&!Double.IsInfinity(e.Value)&&e.Value>best&&e.Value>=0){
                    var t=ParseTarget(e.Key);if(!t.Known)continue;
                    best=e.Value;target=t;
                }
            }
            return best<0?-1:(int)Math.Round(Math.Min(100,best));
        }
        public int Sample(out Target target){
            target=new Target();
            if(IntPtr.Size!=8)return -1;
            if(query==IntPtr.Zero){
                if(PdhOpenQueryW(null,IntPtr.Zero,out query)!=0)return -1;
                if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out counter)!=0||
                    PdhCollectQueryData(query)!=0)Dispose();
                return -1;
            }
            if(PdhCollectQueryData(query)!=0){Dispose();return -1;}
            uint bytes=0,count;
            if(PdhGetFormattedCounterArrayW(counter,Format,ref bytes,out count,IntPtr.Zero)!=MoreData||
                bytes==0||bytes>16777216){Dispose();return -1;}
            var buffer=Marshal.AllocHGlobal((int)bytes);
            try{
                int size=Marshal.SizeOf(typeof(Counter));
                if(PdhGetFormattedCounterArrayW(counter,Format,ref bytes,out count,buffer)!=0||count>bytes/size)return -1;
                var engines=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
                for(int i=0;i<count;i++){
                    var c=(Counter)Marshal.PtrToStructure(IntPtr.Add(buffer,i*size),typeof(Counter));
                    if(c.State>1||c.Value<0||Double.IsNaN(c.Value)||Double.IsInfinity(c.Value))continue;
                    string key;
                    if(!ParseEngine(Marshal.PtrToStringUni(c.Name),out key))continue;
                    double sum;engines.TryGetValue(key,out sum);engines[key]=sum+c.Value;
                }
                return Busiest(engines,out target);
            }finally{Marshal.FreeHGlobal(buffer);}
        }
        internal static int Celsius(uint value){return value>0&&value<=1500?(int)Math.Round(value/10d):-1;}
        public static int Temperature(Target target){
            if(IntPtr.Size!=8)return -1;
            int stride=Marshal.SizeOf(typeof(Adapter)),length=Marshal.SizeOf(typeof(Perf));
            const int capacity=32;
            var items=Marshal.AllocHGlobal(capacity*stride);
            var list=new Adapters{Count=capacity,Items=items};
            int opened=0;
            try{
                if(D3DKMTEnumAdapters2(ref list)!=0||list.Count>capacity)return -1;
                opened=(int)list.Count;
                var buffer=Marshal.AllocHGlobal(length);
                try{
                    for(int i=0;i<opened;i++){
                        var item=(Adapter)Marshal.PtrToStructure(IntPtr.Add(items,i*stride),typeof(Adapter));
                        if(target.Known&&(target.Low!=item.Low||target.High!=item.High))continue;
                        Marshal.StructureToPtr(new Perf{Node=target.Physical},buffer,false);
                        // KMTQAITYPE_ADAPTERPERFDATA, available from WDDM 2.4.
                        var request=new Query{Handle=item.Handle,Type=62,Length=(uint)length,Buffer=buffer};
                        if(D3DKMTQueryAdapterInfo(ref request)!=0)continue;
                        var value=(Perf)Marshal.PtrToStructure(buffer,typeof(Perf));
                        int temp=Celsius(value.Temperature);if(temp>=0)return temp;
                    }
                    return -1;
                }finally{Marshal.FreeHGlobal(buffer);}
            }finally{
                for(int i=0;i<opened;i++){
                    uint handle=unchecked((uint)Marshal.ReadInt32(items,i*stride));
                    if(handle!=0)D3DKMTCloseAdapter(ref handle);
                }
                Marshal.FreeHGlobal(items);
            }
        }
        public void Dispose(){
            if(query!=IntPtr.Zero)PdhCloseQuery(query);
            query=counter=IntPtr.Zero;
        }
    }
    interface IIslandHardware:IDisposable {
        IslandStats Read(bool load,bool temperature,bool network,double now);
    }
    sealed class IslandHardware:IIslandHardware {
        readonly IslandNetwork net=new IslandNetwork();
        readonly IslandGpu gpu=new IslandGpu();
        IslandStats stats=IslandStats.Unknown;
        double nextGpu;
        bool previousLoad,previousTemp;
        public IslandStats Read(bool load,bool temperature,bool network,double now){
            if(network){
                try{net.Update(IslandNetwork.Rows(),now,ref stats);}
                catch{net.Update(null,now,ref stats);}
            }else net.Update(null,now,ref stats);
            if(now>=nextGpu||previousLoad!=load||previousTemp!=temperature){
                bool warmup=load&&!previousLoad;
                previousLoad=load;previousTemp=temperature;
                nextGpu=now+(warmup?1:2);
                stats.Gpu=stats.Temperature=-1;
                var adapter=new IslandGpu.Target();
                try{if(load)stats.Gpu=gpu.Sample(out adapter);else gpu.Dispose();}catch{gpu.Dispose();}
                if(temperature)try{stats.Temperature=IslandGpu.Temperature(adapter);}catch{}
            }
            return stats;
        }
        public void Dispose(){gpu.Dispose();}
    }
}
