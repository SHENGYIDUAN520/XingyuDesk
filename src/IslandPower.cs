using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace Xingyu {
    // UI snapshots never contain Bluetooth addresses, endpoint IDs or device handles.
    sealed class IslandBattery {
        public readonly string Name;
        public readonly int Percent;
        public IslandBattery(string name,int percent){
            Name=IslandTrack.Clean(name);if(Name.Length==0)Name="蓝牙设备";
            Percent=percent>=0&&percent<=100?percent:-1;
        }
        public string Label{get{return Percent<0?"未知":Percent+"%";}}
    }
    sealed class PowerEndpoint {
        public string Id,Key,Name;
        public bool Connected,LowEnergy,Paired;
        public int WindowsLevel=-1;
    }
    interface IDevicePower {
        Task<List<PowerEndpoint>> Connected(CancellationToken stop);
        Task<int> ReadLevel(PowerEndpoint endpoint,CancellationToken stop);
    }
    sealed class IslandPower {
        internal const int Interval=45;
        readonly IDevicePower source;
        public IslandPower(IDevicePower source){this.source=source;}
        public async Task<IslandBattery[]> Read(CancellationToken stop){
            var found=await source.Connected(stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            var endpoints=found.Where(d=>d.Connected&&!String.IsNullOrEmpty(d.Key))
                .GroupBy(d=>d.Key,StringComparer.OrdinalIgnoreCase)
                .Select(g=>g.OrderByDescending(d=>Valid(d.WindowsLevel)).ThenByDescending(d=>d.LowEnergy&&d.Paired).First())
                .OrderBy(d=>d.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(d=>d.Key,StringComparer.OrdinalIgnoreCase).ToArray();
            var levels=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            bool confirm=false;
            foreach(var device in endpoints){
                stop.ThrowIfCancellationRequested();
                int level=device.WindowsLevel;
                if(!Valid(level)&&device.LowEnergy&&device.Paired){
                    confirm=true;
                    try{level=await source.ReadLevel(device,stop).ConfigureAwait(false);}
                    catch{level=-1;}
                }
                levels[device.Key]=Valid(level)?level:-1;
            }
            stop.ThrowIfCancellationRequested();
            // A service discovery can outlive a connection. Recheck membership
            // against live endpoints, never against the list of paired devices.
            if(confirm){
                var current=await source.Connected(stop).ConfigureAwait(false);
                stop.ThrowIfCancellationRequested();
                endpoints=endpoints.Where(d=>current.Any(e=>e.Connected&&e.Id==d.Id&&e.Key==d.Key)).ToArray();
            }
            return endpoints.Select(d=>new IslandBattery(d.Name,levels[d.Key])).ToArray();
        }
        internal static bool Valid(int n){return n>=0&&n<=100;}
    }

    sealed class WindowsDevicePower:IDevicePower {
        const string Linked="System.Devices.Aep.IsConnected",Address="System.Devices.Aep.DeviceAddress";
        const string Container="System.Devices.Aep.ContainerId",Capacity="System.Devices.BatteryLife";
        const string Paired="System.Devices.Aep.IsPaired";
        static readonly Guid BatteryService=new Guid("0000180f-0000-1000-8000-00805f9b34fb");
        static readonly Guid BatteryLevel=new Guid("00002a19-0000-1000-8000-00805f9b34fb");
        [StructLayout(LayoutKind.Sequential)]struct PropertyKey {public Guid Id;public uint Index;}
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern int CM_Get_Device_ID_List_SizeW(out uint length,string filter,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern int CM_Get_Device_ID_ListW(string filter,[Out]char[] buffer,uint length,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern int CM_Locate_DevNodeW(out uint node,string instance,uint flags);
        [DllImport("cfgmgr32.dll")]static extern int CM_Get_DevNode_PropertyW(uint node,ref PropertyKey key,out uint type,out byte value,ref uint length,uint flags);
        readonly Dispatcher dispatcher;
        public WindowsDevicePower(Dispatcher owner){dispatcher=owner;}
        internal static string NormalizeAddress(string value){
            if(String.IsNullOrEmpty(value))return "";
            string hex=value.Replace(":","").Replace("-","").ToUpperInvariant();
            return hex.Length==12&&hex.All(Uri.IsHexDigit)?hex:"";
        }
        internal static int PropertyLevel(string address,bool ble){
            string mac=NormalizeAddress(address);
            if(mac.Length==0)return -1;
            try{
                // Present includes remembered, disconnected mice. Join the active
                // endpoint by its exact address and transport, never by display name.
                const uint flags=0x101; // ENUMERATOR | PRESENT
                string bus=ble?"BTHLE":"BTHENUM";
                string prefix=bus+@"\DEV_"+mac+@"\";
                uint size;
                if(CM_Get_Device_ID_List_SizeW(out size,bus,flags)!=0||size<2||size>1048576)return -1;
                var ids=new char[size];
                if(CM_Get_Device_ID_ListW(bus,ids,size,flags)!=0)return -1;
                var key=new PropertyKey{Id=new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),Index=2};
                foreach(string name in new string(ids).Split('\0')){
                    if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
                    uint node,type,length=1;byte value;
                    if(CM_Locate_DevNodeW(out node,name,0)==0&&CM_Get_DevNode_PropertyW(node,ref key,out type,out value,ref length,0)==0&&
                        type==3&&length==1&&value<=100)return value; // DEVPROP_TYPE_BYTE
                }
            }catch{}
            return -1;
        }
        static object Property(DeviceInformation item,string key){
            object value;return item.Properties.TryGetValue(key,out value)?value:null;
        }
        static int Level(object value){
            int n;
            return (value is byte||value is ushort||value is int||value is uint)&&
                Int32.TryParse(value.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&IslandPower.Valid(n)?n:-1;
        }
        public async Task<List<PowerEndpoint>> Connected(CancellationToken stop){
            var list=new List<PowerEndpoint>();
            bool failed=false;
            foreach(bool le in new[]{true,false}){
                stop.ThrowIfCancellationRequested();
                try{
                    var query=le?BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected):
                        BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
                    var props=new[]{Linked,Address,Container,Capacity,Paired};
                    var items=await WindowsRead.Result(DeviceInformation.FindAllAsync(query,props,DeviceInformationKind.AssociationEndpoint),4000).ConfigureAwait(false);
                    foreach(var item in items){
                        stop.ThrowIfCancellationRequested();
                        if(!Object.Equals(Property(item,Linked),true))continue;
                        string address=NormalizeAddress(Property(item,Address) as string);
                        Guid container;
                        string id=Guid.TryParse(Convert.ToString(Property(item,Container)),out container)&&container!=Guid.Empty?
                            container.ToString("N"):address!=""?address:item.Id;
                        int level=Level(Property(item,Capacity));
                        if(level<0)level=PropertyLevel(address,le);
                        list.Add(new PowerEndpoint{Id=item.Id,Key=id,LowEnergy=le,Name=item.Name,Connected=true,
                            Paired=Object.Equals(Property(item,Paired),true),WindowsLevel=level});
                    }
                }catch(OperationCanceledException){if(stop.IsCancellationRequested)throw;failed=true;}
                catch{failed=true;}
            }
            if(failed&&list.Count==0)throw new InvalidOperationException("Bluetooth endpoints unavailable.");
            return list;
        }
        public async Task<int> ReadLevel(PowerEndpoint endpoint,CancellationToken stop){
            if(!endpoint.Connected||!endpoint.LowEnergy||!endpoint.Paired||stop.IsCancellationRequested||
               dispatcher==null||dispatcher.HasShutdownStarted)return -1;
            // Windows requires creation on the UI thread. Discovery and actual
            // reads continue off-thread. Do not pair, reconnect or write to devices.
            var opening=dispatcher.InvokeAsync(()=>WindowsRead.Result(BluetoothLEDevice.FromIdAsync(endpoint.Id),3500),
                DispatcherPriority.Background,stop);
            using(var device=await opening.Task.Unwrap().ConfigureAwait(false)){
                if(device==null||device.ConnectionStatus!=BluetoothConnectionStatus.Connected)return -1;
                stop.ThrowIfCancellationRequested();
                var result=await WindowsRead.Result(device.GetGattServicesForUuidAsync(BatteryService,BluetoothCacheMode.Cached),3500).ConfigureAwait(false);
                try{
                    if(result.Status!=GattCommunicationStatus.Success)return -1;
                    foreach(var service in result.Services){
                        stop.ThrowIfCancellationRequested();
                        if(device.ConnectionStatus!=BluetoothConnectionStatus.Connected)return -1;
                        var chars=await WindowsRead.Result(service.GetCharacteristicsForUuidAsync(BatteryLevel),3000).ConfigureAwait(false);
                        if(chars.Status!=GattCommunicationStatus.Success)continue;
                        foreach(var c in chars.Characteristics){
                            if((c.CharacteristicProperties&GattCharacteristicProperties.Read)==0)continue;
                            stop.ThrowIfCancellationRequested();
                            if(device.ConnectionStatus!=BluetoothConnectionStatus.Connected)return -1;
                            var data=await WindowsRead.Result(c.ReadValueAsync(BluetoothCacheMode.Uncached),3500).ConfigureAwait(false);
                            if(data.Status!=GattCommunicationStatus.Success||data.Value==null||data.Value.Length!=1||
                               device.ConnectionStatus!=BluetoothConnectionStatus.Connected)continue;
                            using(var reader=DataReader.FromBuffer(data.Value)){
                                byte value=reader.ReadByte();if(value<=100)return value;
                            }
                        }
                    }
                }finally{if(result.Services!=null)foreach(var service in result.Services)try{service.Dispose();}catch{}}
            }
            return -1;
        }
    }
}
