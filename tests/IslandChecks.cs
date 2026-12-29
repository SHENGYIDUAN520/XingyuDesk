using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    partial class Preview {
        sealed class SamplePlayer:IIslandMedia {
            public volatile bool Cleared,Playing=true;
            public volatile int Commands;
            public readonly TaskCompletionSource<IslandTrack> First=new TaskCompletionSource<IslandTrack>();
            public Task<IslandTrack> Read(){
                if(!First.Task.IsCompleted)return First.Task;
                return Task.FromResult(Snapshot());
            }
            public void Clear(){Cleared=true;}
            public IslandTrack Snapshot(){
                return new IslandTrack{Title="试听",Playing=Playing,CanPause=true,CanPlay=true,CanNext=true,CanPrevious=true,
                    Send=command=>{Commands++;Playing=command!=IslandCommand.Pause;return Task.FromResult(true);}};
            }
        }
        static void IslandCommands(Hub owner){
            var player=new SamplePlayer();
            owner.P.IslandMedia=true;
            var w=owner.Island=new IslandWindow(owner,()=>player);
            try{
                w.Configure(false);Pump(100);
                owner.P.IslandMedia=false;w.Configure(false);
                player.First.SetResult(player.Snapshot());Pump(250);
                Check(!w.Face.Playing&&w.Face.Track==null&&player.Cleared,"a delayed result cannot repopulate the face after media is disabled");
                player=new SamplePlayer();player.First.SetResult(player.Snapshot());
                owner.P.IslandMedia=true;w.Configure(false);Pump(1250);w.Face.Expand(true);Pump(300);
                Check(w.Face.Playing&&w.Face.Pause.IsEnabled,"restored player is controllable");
                w.Face.Pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                w.Face.Pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(400);
                Check(!w.Face.Playing&&w.Face.Resume.IsEnabled&&player.Commands==1,"double click sends a single pause and returns to clock");
                w.Face.Resume.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(400);
                Check(w.Face.Playing&&player.Commands==2,"resume switches the same window back to playback");
                w.Face.Previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(300);
                w.Face.Next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(300);
                Check(w.Face.Playing&&player.Commands==4,"skip actions refresh simulated media without sending system keys");
            }finally{w.Shutdown();}
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        static bool IslandHit(IslandWindow window,int x,int y){
            var p=window.Face.PointToScreen(new Point(x,y));
            return WindowFromPoint(new System.Drawing.Point((int)p.X,(int)p.Y))==Native(window.Face);
        }
        // Optional interactive probe, excluded from -Test and -Preview. It never sends
        // media commands and never saves or prints any title, artwork or player identifier.
        static void IslandNativeChecks(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())
                throw new InvalidOperationException("Interactive, unlocked desktop required for the native probe");
            using(var h=new Hub(true){P=new Prefs{IslandEnabled=true,IslandMedia=false}}){
                UI.ApplyLook(h.P);
                IntPtr before=GetForegroundWindow();
                var window=h.Island=new IslandWindow(h);
                try{
                    window.Configure(false);Pump(480);
                    IntPtr hwnd=Native(window.Face);
                    Check((Displays.GetWindowLong(hwnd,-20)&0x08000080)==0x08000080&&window.IsVisible&&Displays.OnScreen(hwnd),
                        "island is a visible non-activating tool window on the selected screen");
                    Check(IslandHit(window,180,19)&&!IslandHit(window,180,125)&&!IslandHit(window,2,2),
                        "native hit testing passes through transparent space under and beside capsule");
                    window.Face.Expand(true);Pump(400);
                    Check(IslandHit(window,180,124)&&!IslandHit(window,1,1),"expanded face owns only its painted region");
                    SendMessage(hwnd,0x112,new IntPtr(0xF020),IntPtr.Zero);Pump(120);
                    Check(window.IsVisible&&window.WindowState==WindowState.Normal&&before==GetForegroundWindow(),"minimize command cannot hide island or take focus");
                    window.SetOccluded(true);Pump(100);
                    Check(!window.IsVisible&&!window.Face.Expanded&&!window.Face.Playing,"fullscreen or lock hides, collapses and clears media");
                    h.P.IslandMedia=true;window.Configure(false);Pump(2200);
                    Console.WriteLine("Resume visible="+window.IsVisible+" foreground unchanged="+(before==GetForegroundWindow())+" expanded="+window.Face.Expanded+" mouse="+window.Face.Capsule.IsMouseOver+" playing="+window.Face.Playing+" geometry="+window.Face.Capsule.ActualWidth+"x"+window.Face.Capsule.ActualHeight+" hit="+IslandHit(window,180,20)+"/"+IslandHit(window,180,120));
                    Check(window.IsVisible&&IslandHit(window,180,20)&&!IslandHit(window,180,120),"resume restores compact window");
                    Console.WriteLine("Windows media playing="+window.Face.Playing+" metadata="+(window.Face.Playing&&window.Face.Track.Title!="")+" cover="+(window.Face.Playing&&window.Face.Track.Cover!=null));
                    h.P.IslandMedia=false;window.Configure(false);Pump(350);
                    Check(!window.Face.Playing&&window.Face.Track==null,"disabling media returns to clock and clears track");
                    window.Uncover();window.SetOccluded(false);
                    Check(!window.IsVisible,"temporary hide wins over a foreground refresh");
                    Pump(10300);
                    Check(window.IsVisible&&IslandHit(window,180,20),"island reappears after the ten-second title-bar grace period");
                }finally{window.Shutdown();}
                IslandCommands(h);
            }
        }
        static void IslandChecks(){
            Check(Displays.Inactive(1,0,0)==true&&Displays.Inactive(1,4,1)==true&&Displays.Inactive(1,0,1)==false&&
                Displays.Inactive(2,0,0)==null&&Displays.Inactive(1,0,-1)==null,
                "locked startup and disconnect block media until an interactive session is available");
            var old=Json.Read<Prefs>("{\"Schema\":3,\"Quality\":4,\"Pins\":[\"keep\"]}");
            Check(!old.IslandEnabled&&old.IslandMedia&&old.IslandSide==0,"existing profiles keep desktop and opt into island explicitly");
            old.IslandEnabled=true;old.IslandMedia=false;old.IslandSide=2;
            var saved=old.Clone();
            Check(saved.IslandEnabled&&!saved.IslandMedia&&saved.IslandSide==2&&saved.Pins[0]=="keep"&&saved.Quality==4,"island options round-trip independently of dock and quality");
            saved.IslandSide=92;
            Check(Files.Validate(saved).IslandSide==0,"repair invalid island placement");
            Check(IslandMedia.Rank(false,true,false)>IslandMedia.Rank(true,false,true)&&
                IslandMedia.Rank(true,true,false)>IslandMedia.Rank(false,true,false)&&
                IslandMedia.Rank(false,false,false)==0,"playing session beats paused current player; current wins ties");
            Check(IslandMedia.Rank(false,true,false,true)>IslandMedia.Rank(true,true,false,false),
                "an active music player wins over simultaneous browser video");
            Check(IslandTrack.Clean("\t 标题\r\n歌手 \n")=="标题  歌手"&&IslandTrack.Clean(new string('a',255)+"🌙").Length==255,
                "media strings are single-line and bounded without splitting surrogate pairs");
            Check(IslandMeters.Load(200,800)==75&&IslandMeters.Load(0,0)<0&&IslandMeters.Load(101,100)<0&&
                IslandMeters.Load(0,1)==100&&IslandMeters.Load(1,1)==0,"CPU busy fraction rejects invalid and stale counters");
            var now=new DateTimeOffset(2026,12,28,17,26,38,TimeSpan.FromHours(8));
            var song=new IslandTrack{Playing=true,Title="晚风经过海岸",Artist="星屿电台",
                CanPrevious=true,CanNext=true,CanPause=true,Position=78,Duration=234,Updated=now.AddSeconds(-5),Rate=2};
            Check(song.Elapsed(now)==88&&song.Elapsed(now.AddHours(1))==234&&song.Elapsed(now.AddHours(-1))==78,
                "progress uses playback rate and clamps elapsed/future timestamps");
            Check(new IslandTrack{Duration=20,Position=5,Updated=now}.Elapsed(now.AddMinutes(1))==5&&
                new IslandTrack{Playing=true,Duration=-1,Position=3}.Elapsed(now)==0,"paused and unknown durations are stable");
            var paused=new IslandTrack{CanPlay=true};
            Check(song.Allows(IslandCommand.Pause)&&!song.Allows(IslandCommand.Play)&&
                paused.Allows(IslandCommand.Play)&&!paused.Allows(IslandCommand.Next),"transport enables only valid actions for this state");
            int level=Motion.Level;Motion.Level=2;
            try{
                int commands=0;IslandCommand last=IslandCommand.Play;
                var face=new IslandFace(null,c=>{commands++;last=c;});
                Check(face.Resume.Visibility==Visibility.Collapsed,"first clock frame hides resume before a player responds");
                face.UpdateStatus(now,14,47);face.UpdateTrack(null);
                Check(!face.Playing&&face.Capsule.Width==IslandFace.TimeWidth&&face.Resume.Visibility==Visibility.Collapsed,"no media shows clock and metrics");
                face.UpdateTrack(song);face.Expand(true);face.UpdateStatus(now,14,47);
                face.Next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(face.Playing&&face.Expanded&&face.Pause.IsEnabled&&commands==1&&last==IslandCommand.Next,"expanded player directs next action to the media handler");
                face.SetBusy(true);Check(!face.Previous.IsEnabled&&!face.Next.IsEnabled&&!face.Pause.IsEnabled,"prevent repeated media commands in flight");
                face.UpdateTrack(paused);face.UpdateStatus(now,14,47);
                face.Resume.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!face.Playing&&face.Resume.Visibility==Visibility.Visible&&commands==2&&last==IslandCommand.Play,"pause returns to clock with resume action");
                var unknown=new IslandTrack{Playing=true,Title="",Artist="",Duration=0};
                face.UpdateTrack(unknown);face.UpdateStatus(now,-1,-1);
                Check(face.Playing&&!face.Previous.IsEnabled&&!face.Next.IsEnabled&&!face.Pause.IsEnabled,"missing metadata, cover, duration and unavailable controls are safe");
                unknown.Title=new string('星',256);unknown.Artist=new string('A',256);
                foreach(int percent in new[]{100,125,150,175,200,225,250,300,350,400}){
                    double scale=percent/100d;
                    foreach(var area in new[]{new Area(-1920,-1030,1920,1030),new Area(40,80,980,640),new Area(0,0,800,480)})
                    foreach(int side in new[]{0,1,2}){
                        var b=IslandWindow.Placement(area,scale,side);
                        if(!area.Contains(b)||side==0&&Math.Abs(2*(b.Left-area.Left)+b.Width-area.Width)>1)
                            throw new InvalidOperationException("Off-screen island at "+percent+"% side "+side);
                    }
                    VisualTreeHelper.SetRootDpi(face,new DpiScale(scale,scale));
                    foreach(var state in new[]{paused,unknown})
                    foreach(bool expand in new[]{false,true}){
                        face.UpdateTrack(state);face.Expand(expand);face.UpdateStatus(now,100,100);
                        face.Measure(new Size(360,172));face.Arrange(new Rect(0,0,360,172));face.UpdateLayout();
                        var c=face.Capsule;
                        var b=c.TransformToAncestor(face).TransformBounds(new Rect(c.RenderSize));
                        if(b.Top!=0||b.Left<0||b.Right>360||b.Bottom>172||Math.Abs(b.Left+b.Right-360)>1||
                            Math.Abs(VisualTreeHelper.GetDpi(c).DpiScaleX-scale)>.001)
                            throw new InvalidOperationException("Island not centered at "+percent+"% "+b);
                        if(expand&&face.Playing){
                            foreach(var button in new[]{face.Previous,face.Pause,face.Next}){
                                var targetRect=button.TransformToAncestor(face).TransformBounds(new Rect(button.RenderSize));
                                if(!b.Contains(targetRect)||targetRect.Width<34||targetRect.Height<30)
                                    throw new InvalidOperationException("Transport clipped at "+percent+"% "+targetRect);
                            }
                        }
                    }
                }
                face.Stop();
                Check(!face.Playing&&face.Track==null,"island clean shutdown and real WPF layout at ten DPIs, four states, three placements");
                if(render)IslandPreview(now,song,paused);
            }finally{Motion.Level=level;}
        }
        static void IslandPreview(DateTimeOffset now,IslandTrack song,IslandTrack paused){
            const int width=824,height=350;
            var background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Parse("#20394B"),0),new GradientStop(UI.Parse("#273047"),.48),
                new GradientStop(UI.Parse("#3C3455"),1)},20);
            var root=new Canvas{Width=width,Height=height,Background=background};
            song.Cover=(BitmapSource)SampleIcon(2,true,UI.Star);
            for(int i=0;i<2;i++){
                double x=34+i*396;
                var head=new TextBlock{Text=i==0?"时间与系统状态":"正在播放",FontFamily=UI.Han,FontSize=15,
                    FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Opacity=.94,Width=360,TextAlignment=TextAlignment.Center};
                Canvas.SetLeft(head,x);Canvas.SetTop(head,26);root.Children.Add(head);
                foreach(bool expanded in new[]{false,true}){
                    var face=new IslandFace(null,null);face.UpdateTrack(i==0?paused:song);face.UpdateStatus(now,14,47);face.Expand(expanded);
                    Canvas.SetLeft(face,x);Canvas.SetTop(face,expanded?134:68);root.Children.Add(face);
                }
            }
            VisualTreeHelper.SetRootDpi(root,new DpiScale(2,2));
            root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
            var result=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
            result.Render(root);Save(result,"island");
        }
    }
}
