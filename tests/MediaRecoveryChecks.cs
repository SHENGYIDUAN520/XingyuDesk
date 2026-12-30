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
        // All command targets belong to this fake. The real Windows session is
        // observed separately, and never receives a test command.
        sealed class ReconnectPlayers:IIslandMedia,IIslandSources {
            public readonly object First=new object(),Second=new object();
            public volatile bool Missing,Failed,Dirty=true,Detached;
            public volatile int Reads,FirstActions,SecondActions;
            public volatile object Pin;
            public readonly TaskCompletionSource<bool> Command=new TaskCompletionSource<bool>();
            public bool ChangedSinceRead{get{return Dirty;}}
            public void Choose(object token){Pin=token;Dirty=true;}
            public void Clear(){Detached=true;}
            public Task<IslandTrack> Read(){
                Dirty=false;Reads++;
                if(Failed)throw new InvalidOperationException("Test service unavailable");
                var a=new IslandSource(First,"音乐播放器",true,false,true,true);
                var b=new IslandSource(Second,"音乐播放器",true,false,false,true);
                var sources=Missing?new[]{a}:new[]{a,b};
                var target=sources[IslandSource.Pick(sources,Pin)];
                if(target.Key!=Pin)Pin=null;
                var item=new IslandTrack{
                    Title="测试媒体",Playing=true,CanNext=true,CanPause=true,Item=target.Key,Source=target,
                    Sources=sources,Manual=Pin!=null,
                    Send=action=>{
                        if(target.Key==Second)SecondActions++;else FirstActions++;
                        return Command.Task;
                    }
                };
                return Task.FromResult(item);
            }
        }
        static void ClickIsland(Button button){
            if(button==null||!button.IsEnabled)throw new InvalidOperationException("Island control unavailable");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void RecoveryChecks(){
            Check(Enumerable.Range(1,8).Select(IslandWindow.RetrySeconds).SequenceEqual(new double[]{1,2,4,8,16,30,30,30}),
                "media recovery backs off and stays bounded");
            Check(AudioSpectrum.RetryDelay(1)==600&&AudioSpectrum.RetryDelay(2)==1200&&AudioSpectrum.RetryDelay(50)==15000,
                "audio service failure cannot spin up a tight retry loop");
            Check(AudioSpectrum.FailureCount(4,true,10)==5&&AudioSpectrum.FailureCount(5,true,200)==6&&
                AudioSpectrum.FailureCount(6,true,60000)==1&&AudioSpectrum.FailureCount(6,false,60000)==6,
                "a device that opens but fails on first read still observes the retry ceiling");
            Check(WallpaperAudio.IsHost("Wallpaper64.EXE")&&WallpaperAudio.IsHost("webwallpaper32.exe")&&
                !WallpaperAudio.IsHost("wallpaper64-editor.exe")&&!WallpaperAudio.IsHost("QQMusic.exe"),
                "meter fallback matches actual wallpaper hosts and excludes normal players");
            Check(AudioSpectrum.UseMeter(false,false,true)&&!AudioSpectrum.UseMeter(false,false,false)&&
                !AudioSpectrum.UseMeter(false,true,true)&&!AudioSpectrum.UseMeter(false,true,false)&&
                AudioSpectrum.UseMeter(true,true,true),"wallpaper protection remains default; explicit spectrum priority overrides only automatic meter selection");
            var spectrumPrefs=new Prefs{AudioTrueSpectrum=true};
            Check(!new Prefs().AudioTrueSpectrum&&Json.Read<Prefs>(Json.Write(spectrumPrefs)).AudioTrueSpectrum,
                "real spectrum priority is opt-in and persists locally");
            Check(!PortableSettings.Encode(spectrumPrefs).Contains("AudioTrueSpectrum"),
                "machine-specific audio compatibility preference is not exported to other computers");
            var peaks=new PeakHistory();
            Check(peaks.Push(Double.NaN)==null&&peaks.Push(0)==null&&peaks.Push(-1)==null&&peaks.Push(1.1)==null,
                "silent and invalid meter values cannot create a signal");
            var first=peaks.Push(.25);var second=peaks.Push(1);
            Check(first.Length==48&&first[23]==.5&&first[24]==.5&&first.Count(v=>v>0)==2&&
                second[22]==.5&&second[23]==1&&second[24]==1&&second[25]==.5&&first[23]==.5,
                "output history uses only measured peaks and stable snapshots");
            for(int i=1;i<24;i++)peaks.Push(0);
            Check(peaks.Push(0)==null,"silent meter discards its history");
            peaks.Push(1);peaks.Reset();
            Check(peaks.Push(0)==null,"mute clears all past levels immediately");
            // Regression: with the real endpoint's hot .70-.99 peaks and
            // 138% sensitivity, old FFT gain mapped every meter bar to 1.
            var loud=new PeakHistory();double[] meterLevels=null;
            for(int i=0;i<24;i++)meterLevels=loud.Push(.70+.29*i/23d);
            using(var meterStrip=new AudioStrip()){
                meterStrip.Configure(0,138);meterStrip.ShowLevels(meterLevels,true,.033,true);
                Check(meterStrip.CurrentAt(23)<.95&&meterStrip.CurrentAt(23)-meterStrip.CurrentAt(0)>.15&&
                    Math.Abs(meterStrip.CurrentAt(23)-meterStrip.CurrentAt(24))<1e-12,
                    "loud meter history at 138 percent has headroom and follows actual measured variation");
                meterStrip.Configure(0,200);meterStrip.ShowLevels(meterLevels,true,.033,true);
                Check(meterStrip.CurrentAt(23)<.96&&meterStrip.CurrentAt(23)>meterStrip.CurrentAt(0),
                    "maximum meter gain cannot flatten strong input to a full-height plateau");
                meterStrip.ShowLevels(new double[48],true,.033,true);
                Check(meterStrip.CurrentAt(23)==0&&meterStrip.PeakAt(23)==0,"silent meter clears displayed levels");
                meterStrip.Configure(0,138);meterStrip.ShowLevels(meterLevels,true);
                Check(meterStrip.CurrentAt(23)==1,"normal FFT shaping remains unchanged");
                Check(AudioStrip.DisplayLevel(Double.NaN,1.38,true)==0&&AudioStrip.DisplayLevel(Math.Sqrt(.2),1.38,true)>0,
                    "meter soft ceiling rejects invalid input and retains quiet signal");
            }
            Check(new[]{"Wallpaper Engine","wallpaper32.exe","WebWallpaper32.exe","Steam.App.431960","steam://rungameid/431960","Wallpaper_Service64.exe"}.All(IslandSource.IsWallpaper)&&
                !new[]{"kugou.exe","QQMusic.exe","Spotify","chrome.exe"}.Any(IslandSource.IsWallpaper),
                "wallpaper hosts are isolated while supported music players remain available");
            var face=new IslandFace(null,null);
            try{
                face.Expand(true,false);face.ShowPage(IslandPage.Players);face.MediaUnavailable(true);
                Check(HasIslandText(face,"系统媒体服务暂不可用"),"distinguish unavailable service from empty player list");
                face.MediaUnavailable(false);
                Check(HasIslandText(face,"暂无可用播放器"),"player list recovers even with no sessions");
                face.ShowPage(IslandPage.Summary);
                face.UpdateTrack(new IslandTrack{Title="测试",Playing=true,CanPause=true});
                face.UpdateStatus(DateTimeOffset.Now,5,50);
                Check(face.PlayerVisible&&face.Seek.Visibility==Visibility.Collapsed&&face.Pause.IsEnabled&&HasIslandText(face,"播放中 · 无进度信息"),
                    "Kugou-style metadata with no timeline gives an honest status and available controls");
                face.UpdateTrack(ExampleSong());face.UpdateStatus(DateTimeOffset.Now,5,50);
                Check(face.Seek.Visibility==Visibility.Visible&&face.Seek.Interactive,"timeline returning enables drag on the same surface");
                var note=IslandTree(face).OfType<TextBlock>().Single(t=>t.Text=="播放中 · 无进度信息");
                face.Expand(false,false);face.UpdateTrack(new IslandTrack{Playing=true});face.Expand(true,false);
                Check(face.Seek.Visibility==Visibility.Collapsed&&note.Visibility==Visibility.Visible,
                    "expanding a newly selected live item cannot expose the previous seek bar");
                face.Expand(false,false);face.UpdateTrack(ExampleSong());face.Expand(true,false);
                Check(face.Seek.Visibility==Visibility.Visible&&note.Visibility==Visibility.Collapsed,
                    "known duration suppresses live label before the first visible status tick");
                face.ShowPage(IslandPage.Devices);face.SetDevices(null,true);
                Check(HasIslandText(face,"暂时无法读取外设"),"missing Bluetooth service does not claim zero batteries");
                face.SetDevices(new[]{new IslandBattery("测试键盘",-1)},false);
                Check(HasIslandText(face,"未知")&&!HasIslandText(face,"暂时无法读取外设"),"reconnected unreadable keyboard remains unknown");
                face.SetDevices(new IslandBattery[0],false);
                Check(HasIslandText(face,"没有已连接的蓝牙设备")&&!HasIslandText(face,"测试键盘"),"disconnect removes old battery row");
                face.Expand(false,false);face.UpdateTrack(null);
                for(int flags=0;flags<128;flags++){
                    face.ConfigureParts((IslandParts)flags);face.Expand(true,false);
                    face.UpdateStatus(DateTimeOffset.Now,100,100);
                    face.Measure(new Size(360,172));face.Arrange(new Rect(0,0,360,172));face.UpdateLayout();
                    if((face.DevicesButton.Visibility==Visibility.Visible)!=((flags&32)!=0)||
                        (face.SourcesButton.Visibility==Visibility.Visible)!=((flags&64)!=0)||
                        face.Capsule.ActualWidth>360||face.Capsule.ActualHeight>172)
                        throw new InvalidOperationException("Module combination "+flags);
                    face.Expand(false,false);
                    if(face.Capsule.Width>IslandFace.TimeWidth)throw new InvalidOperationException("Compact width "+flags);
                }
                Check(true,"all 128 module combinations retain available actions and compact bounds");
            }finally{face.Stop();}
        }
        static void RecoveryWindow(Hub parent){
            var feed=new ReconnectPlayers{Failed=true};
            var foreground=GetForegroundWindow();
            var w=new IslandWindow(parent,()=>feed,true);
            parent.Island=w;parent.P.IslandMedia=true;
            try{
                w.Configure(false);w.Face.Expand(true,false);
                ClickIsland(w.Face.SourcesButton);
                Check(Until(()=>HasIslandText(w.Face,"系统媒体服务暂不可用"),2000)&&w.IsVisible,"service failure keeps the native control centre usable");
                feed.Failed=false;feed.Dirty=true;
                Check(Until(()=>IslandButton(w.Face,"IslandSource1")!=null,3500)&&HasIslandText(w.Face,"音乐播放器 · 2"),
                    "native player recovers and distinguishes two sessions with the same title");
                ClickIsland(IslandButton(w.Face,"IslandSource1"));
                Check(Until(()=>w.Face.PlayerVisible&&w.Face.Track.Manual&&w.Face.Track.Source.Key==feed.Second,2000)&&
                    feed.FirstActions+feed.SecondActions==0,"choosing the second session emits no playback command");
                Pump(270);
                ClickIsland(w.Face.SwitchSource);ClickIsland(IslandButton(w.Face,"IslandAutoPlayer"));
                Check(Until(()=>w.Face.PlayerVisible&&!w.Face.Track.Manual&&w.Face.Track.Source.Key==feed.First,1500),
                    "automatic mode restores the current player");
                ClickIsland(w.Face.SwitchSource);ClickIsland(IslandButton(w.Face,"IslandSource1"));
                Check(Until(()=>w.Face.PlayerVisible&&w.Face.Track.Manual,1500),"second session can be selected again");
                feed.Missing=true;feed.Dirty=true;
                Check(Until(()=>w.Face.PlayerVisible&&!w.Face.Track.Manual&&w.Face.Track.Source.Key==feed.First,2500),
                    "departing player cannot keep its transport pinned");
                feed.Missing=false;feed.Dirty=true;
                Check(Until(()=>w.Face.Track!=null&&w.Face.Track.Sources.Length==2,2500)&&!w.Face.Track.Manual,
                    "reconnected player is discoverable without stealing control");
                ClickIsland(w.Face.ShowStatus);Pump(300);
                Check(w.Face.SummaryVisible&&IslandHit(w,180,80)&&!IslandHit(w,1,1),
                    "live sensor panel respects native corner passthrough");
                ClickIsland(w.Face.DevicesButton);Pump(450);
                Check(w.Face.Page==IslandPage.Devices&&IslandHit(w,180,80)&&!IslandHit(w,1,1),
                    "live device panel stays non-rectangular");
                ClickIsland(IslandButton(w.Face,"IslandBack"));ClickIsland(w.Face.ShowMusic);
                ClickIsland(w.Face.SwitchSource);ClickIsland(IslandButton(w.Face,"IslandSource1"));
                Check(Until(()=>w.Face.PlayerVisible&&w.Face.Track.Manual,1500),"player returns after devices and overview");
                ClickIsland(w.Face.Next);
                Check(Until(()=>feed.SecondActions==1,1000)&&feed.FirstActions==0,"only selected fake player receives skip");
                w.SetOccluded(true);Pump(150);
                Check(!feed.Detached&&w.Face.Track==null&&!w.IsVisible,"hide clears UI immediately but defers cleanup during command");
                feed.Command.TrySetResult(true);
                Check(Until(()=>feed.Detached,1800)&&!w.IsVisible&&w.Face.Track==null,"cleanup follows last transport and late completion stays hidden");
                Check(foreground==GetForegroundWindow(),"switching pages and reconnecting do not activate the test window");
            }finally{feed.Command.TrySetResult(true);w.Shutdown();}
        }
    }
}
