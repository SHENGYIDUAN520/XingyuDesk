using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Xingyu {
    partial class Preview {
        sealed class TestPower:IDevicePower {
            public List<PowerEndpoint> Devices=new List<PowerEndpoint>(),After;
            public int Enumerations,Reads,ReturnLevel=42;
            public Task<List<PowerEndpoint>> Connected(CancellationToken stop){
                stop.ThrowIfCancellationRequested();Enumerations++;
                return Task.FromResult(Enumerations>1&&After!=null?After:Devices);
            }
            public Task<int> ReadLevel(PowerEndpoint endpoint,CancellationToken stop){
                stop.ThrowIfCancellationRequested();Reads++;return Task.FromResult(ReturnLevel);
            }
        }
        sealed class TestHardware:IIslandHardware {
            public int Reads,Disposed;
            readonly ManualResetEventSlim gate;
            readonly IslandStats value;
            public TestHardware(int temp,ManualResetEventSlim wait=null){
                value=new IslandStats{Gpu=temp,Temperature=temp,Upload=0,Download=0};gate=wait;
            }
            public IslandStats Read(bool gpu,bool temp,bool network,double now){
                Interlocked.Increment(ref Reads);if(gate!=null)gate.Wait(5000);return value;
            }
            public void Dispose(){Interlocked.Increment(ref Disposed);}
        }
        static PowerEndpoint Power(string id,string key,string name,int value,bool online=true,bool ble=true,bool paired=true){
            return new PowerEndpoint{Id=id,Key=key,Name=name,WindowsLevel=value,Connected=online,LowEnergy=ble,Paired=paired};
        }
        static IslandNetwork.Row Net(ulong id,ulong rx,ulong tx,bool physical=true,uint state=1){
            return new IslandNetwork.Row{Id=id,Received=rx,Sent=tx,Flags=physical?(byte)1:(byte)0,State=state,Type=6,Media=1};
        }
        static IEnumerable<DependencyObject> IslandTree(DependencyObject root){
            yield return root;
            foreach(object child in LogicalTreeHelper.GetChildren(root)){
                var node=child as DependencyObject;
                if(node!=null)foreach(var item in IslandTree(node))yield return item;
            }
        }
        static bool HasIslandText(IslandFace face,string text){
            return IslandTree(face).OfType<TextBlock>().Any(t=>t.Text==text);
        }
        static Button IslandButton(IslandFace face,string name){
            return IslandTree(face).OfType<Button>().FirstOrDefault(t=>t.Name==name);
        }
        static void IslandV2Checks(){
            var old=Json.Read<Prefs>("{\"Schema\":3,\"IslandMedia\":false,\"Pins\":[\"keep\"]}");
            Check(IslandModules.Parts(old)==(IslandParts.All^IslandParts.Media)&&old.Clone().Pins.Single()=="keep","old prefs keep prior media/pins");
            old.IslandGpu=false;old.IslandNetwork=false;old.IslandBattery=false;
            Check(IslandModules.Parts(old.Clone())==(IslandParts.Cpu|IslandParts.Ram|IslandParts.Temperature),"module settings persist independently");
            Check(new IslandBattery("mouse",0).Label=="0%"&&new IslandBattery("x",100).Label=="100%"&&new IslandBattery("x",255).Label=="未知","battery accepts true zero and rejects invalid values");
            Check(WindowsDevicePower.NormalizeAddress("aa:bb:cc:dd:ee:ff")=="AABBCCDDEEFF"&&WindowsDevicePower.NormalizeAddress("not-an-address")=="","device address normalization rejects invalid values");
            var p=new TestPower();
            p.Devices.Add(Power("active","a","Same mouse",0));
            p.Devices.Add(Power("dupe","a","Same mouse",-1));
            p.Devices.Add(Power("paired","b","Same mouse",90,false));
            p.Devices.Add(Power("gatt","c","Keyboard",-1));
            p.Devices.Add(Power("classic","d","Headset",-1,true,false));
            p.Devices.Add(Power("unpaired","e","Accessory",-1,true,true,false));
            var result=new IslandPower(p).Read(CancellationToken.None).GetAwaiter().GetResult();
            Check(result.Length==4&&result.Count(x=>x.Name=="Same mouse")==1&&result.Single(x=>x.Name=="Same mouse").Percent==0,"battery scan deduplicates matching identity and excludes disconnected devices");
            Check(p.Reads==1&&p.Enumerations==2&&result.Single(x=>x.Name=="Keyboard").Percent==42&&result.Single(x=>x.Name=="Headset").Percent==-1&&result.Single(x=>x.Name=="Accessory").Percent==-1,"GATT fallback only for connected paired BLE; others unknown");
            p=new TestPower{ReturnLevel=255};
            p.Devices.Add(Power("gone","a","Mouse",-1));p.Devices.Add(Power("remain","b","Keyboard",-1));
            p.After=new List<PowerEndpoint>{Power("remain","b","Keyboard",-1)};
            result=new IslandPower(p).Read(CancellationToken.None).GetAwaiter().GetResult();
            Check(result.Length==1&&result[0].Name=="Keyboard"&&result[0].Percent==-1,"disconnect during GATT scan drops stale results");
            using(var stop=new CancellationTokenSource()){
                stop.Cancel();bool rejected=false;
                try{new IslandPower(p).Read(stop.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){rejected=true;}
                Check(rejected,"canceled scan returns no stale data");
            }
            var net=new IslandNetwork();var stats=IslandStats.Unknown;
            net.Update(new List<IslandNetwork.Row>{Net(1,1000,100),Net(2,7000,500,false),Net(3,1000,500,true,2)},1,ref stats);
            Check(stats.Upload==-1&&stats.Download==-1,"network initial sample is unknown");
            net.Update(new List<IslandNetwork.Row>{Net(1,3048,1124),Net(2,30000,10000,false),Net(3,100000,55555,true,2)},2,ref stats);
            Check(stats.Upload==1024&&stats.Download==2048,"network avoids counting virtual and offline links");
            net.Update(new List<IslandNetwork.Row>{Net(1,100,100)},3,ref stats);
            Check(stats.Upload==-1&&stats.Download==-1,"network reset does not underflow");
            net.Update(new List<IslandNetwork.Row>{Net(1,100,100)},4,ref stats);
            Check(stats.Upload==0&&stats.Download==0,"online idle counters show zero");
            net.Update(new List<IslandNetwork.Row>{Net(9,500,500,false)},5,ref stats);
            Check(stats.Download==-1,"new interface establishes separate baseline");
            net.Update(new List<IslandNetwork.Row>{Net(9,1500,2500,false)},7,ref stats);
            Check(stats.Upload==1000&&stats.Download==500,"virtual fallback works if physical link absent");
            net.Update(new List<IslandNetwork.Row>{Net(9,99999,99999,false)},20,ref stats);
            Check(stats.Upload==-1&&stats.Download==-1,"long sampling gap does not report spurious burst");
            string engine;
            Check(IslandGpu.ParseEngine("pid_99_luid_0x00000000_0x00001234_phys_0_eng_1_engtype_3D",out engine)&&IslandGpu.ParseTarget(engine).Known&&IslandGpu.ParseTarget(engine).Low==0x1234,"GPU engine parser preserves adapter identity");
            var engines=new Dictionary<string,double>{{engine,108.2},{"invalid",999},{"luid_0x00000000_0x00005678_phys_0_eng_2",33.4}};
            IslandGpu.Target target;
            Check(IslandGpu.Busiest(engines,out target)==100&&target.Low==0x1234&&IslandGpu.Celsius(412)==41&&IslandGpu.Celsius(0)==-1&&IslandGpu.Celsius(9999)==-1,"GPU busiest engine and valid temperature");
            Check(IslandGpu.Busiest(new Dictionary<string,double>(),out target)==-1&&!target.Known,"GPU unavailable remains unknown");
            Check(IslandFace.Speed(0)=="0B"&&IslandFace.Speed(1024)=="1.0K"&&IslandFace.Speed(1048576)=="1.0M"&&IslandFace.Speed(-1)=="—","network units and unknown display");
            var a=new IslandSource(new object(),"QQ 音乐",false,true,true,true);
            var b=new IslandSource(new object(),"酷狗音乐",true,false,false,true);
            var c=new IslandSource(new object(),"Browser",true,false,true);
            var d=new IslandSource(new object(),"酷狗音乐",true,false,false,true);
            var sources=new[]{a,c,b,d};
            Check(IslandSource.Pick(sources,null)==2&&IslandSource.Pick(sources,a.Key)==0&&IslandSource.Pick(sources,d.Key)==3&&IslandSource.Pick(sources,new object())==2,"playing music preferred; manual choice by exact token; removed pin falls back");
            Check(IslandSource.IsWallpaper("C:\\Program Files\\wallpaper_engine\\wallpaper64.exe")&&IslandSource.IsWallpaper("Steam.App.431960")&&!IslandSource.IsWallpaper("QQMusic.exe")&&IslandSource.Display("C:\\Program Files\\KuGou\\KuGou.exe")=="酷狗音乐","wallpaper excluded and supported player labels");
            var previous=UI.Look;int motion=Motion.Level;Motion.Level=0;
            try {
                foreach(int theme in UI.ThemeOrder){
                    UI.ApplyLook(new Prefs{Theme=theme,MotionLevel=0});
                    var face=new IslandFace(null,null);
                    try{
                        face.Expand(true,false);face.UpdateStatus(DateTimeOffset.Now,12,44);
                        face.SetStats(new IslandStats{Gpu=18,Temperature=42,Upload=2048,Download=1048576});
                        Check(face.SummaryVisible&&HasIslandText(face,"42°C")&&HasIslandText(face,"1.0M"),"overview hardware metrics theme "+theme);
                        if(render&&theme==1)Save(Paint(face,360,172),"island-v2-overview");
                        face.DevicesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        face.SetDevices(new[]{new IslandBattery("示例鼠标",42),new IslandBattery("示例键盘",-1),new IslandBattery("示例耳机",99),new IslandBattery("示例手柄",50)},false);
                        Check(face.Page==IslandPage.Devices&&HasIslandText(face,"42%")&&HasIslandText(face,"未知")&&IslandButton(face,"IslandListNext")!=null,"battery list known and unknown theme "+theme);
                        if(render&&theme==1)Save(Paint(face,360,172),"island-v2-devices");
                        IslandButton(face,"IslandListNext").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(HasIslandText(face,"示例手柄")&&!HasIslandText(face,"示例鼠标"),"device pagination theme "+theme);
                        IslandButton(face,"IslandBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        face.UpdateTrack(new IslandTrack{Source=b,Sources=sources,Playing=false});
                        face.SourcesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        object picked=null;face.SourceChosen+=key=>picked=key;
                        Check(face.Page==IslandPage.Players&&IslandButton(face,"IslandSource2")!=null,"multiple sessions render theme "+theme);
                        if(render&&theme==1)Save(Paint(face,360,172),"island-v2-players");
                        IslandButton(face,"IslandSource2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ReferenceEquals(picked,b.Key),"player uses exact token theme "+theme);
                        face.ConfigureParts(IslandParts.Cpu);
                        Check(face.Page==IslandPage.Summary&&face.DevicesButton.Visibility==Visibility.Collapsed&&face.SourcesButton.Visibility==Visibility.Collapsed,"disabling modules exits unavailable panel theme "+theme);
                        foreach(double dpi in new[]{1,1.25,1.5,2,3,4}){
                            VisualTreeHelper.SetRootDpi(face,new DpiScale(dpi,dpi));face.Measure(new Size(360,172));face.Arrange(new Rect(0,0,360,172));face.UpdateLayout();
                            var rect=face.Capsule.TransformToAncestor(face).TransformBounds(new Rect(face.Capsule.RenderSize));
                            Check(rect.Left>=0&&rect.Right<=360.5&&rect.Bottom<=172.5,"overview fits at DPI "+dpi+" theme "+theme);
                        }
                    }finally{face.Stop();}
                }
                UI.ApplyLook(new Prefs{Theme=1,MotionLevel=0});
                var live=new IslandFace(null,null);
                using(var gate=new ManualResetEventSlim(false)){
                    var first=new TestHardware(91,gate);var second=new TestHardware(44);int creations=0;var devices=new TestPower();
                    using(var modules=new IslandModules(live,()=>++creations==1?first:second,devices)){
                        try{
                            modules.Update(true);Check(creations==0&&devices.Enumerations==0,"collapsed island starts no hardware or BT scan");
                            live.Expand(true,false);modules.Update(true);
                            Check(Until(()=>first.Reads==1,1000),"overview samples on background");
                            live.Expand(false,false);modules.Update(true);live.Expand(true,false);modules.Update(true);
                            Check(creations==1&&first.Reads==1,"rapid open/close cannot start concurrent samples");
                            gate.Set();
                            Check(Until(()=>second.Reads==1&&first.Disposed==1&&HasIslandText(live,"44°C"),2500),"late sample discarded, old query released, fresh data rendered");
                            live.ShowPage(IslandPage.Devices);modules.Update(true);
                            Check(Until(()=>devices.Enumerations==1&&HasIslandText(live,"没有已连接的蓝牙设备"),1500),"device page requests connected list");
                            modules.Update(true);Check(devices.Enumerations==1,"device scan interval prevents repeated queries");
                            modules.Update(false);Check(Until(()=>second.Disposed==1,1500),"hidden island releases hardware query");
                        }finally{gate.Set();live.Stop();}
                    }
                }
            }finally{UI.ApplyLook(previous);Motion.Level=motion;}
        }
    }
}