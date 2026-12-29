using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xingyu {
    // Inspect the same controls and transforms as the running shelf. No on-screen
    // window, system DPI change, installed program or personal profile is needed.
    sealed partial class Shelf {
        internal FrameworkElement PreviewMenuTarget(){return surface;}
        internal Grid AttachForLayout(double dpi){
            Content=null;
            var root=new Grid{UseLayoutRounding=true,SnapsToDevicePixels=true};
            root.Children.Add(surface);
            VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
            return root;
        }
        static Rect BoundsIn(FrameworkElement item,Visual parent){
            return item.TransformToAncestor(parent).TransformBounds(new Rect(item.RenderSize));
        }
        internal void CheckLayout(Grid root,double dpi,double available){
            RefreshShelf();FitToWidth(available);
            VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
            root.Measure(new Size(Width,Height));root.Arrange(new Rect(0,0,Width,Height));root.UpdateLayout();
            if(Width>available||Math.Abs(VisualTreeHelper.GetDpi(surface).DpiScaleX-dpi)>.001||
               cells.Any(c=>Math.Abs(VisualTreeHelper.GetDpi(c.Glyph).DpiScaleX-dpi)>.001))
                throw new InvalidOperationException("Unexpected dock width "+Width+" / "+available+" or DPI "+VisualTreeHelper.GetDpi(surface).DpiScaleX+" / "+dpi);
            var resting=cells.Select(c=>BoundsIn(c.Glyph,root)).ToArray();
            var slots=cells.Select(c=>BoundsIn(c.Slot,root)).ToArray();
            double step=pinRow.ActualWidth/cells.Count;
            foreach(int strength in new[]{0,70,100}){
                hub.P.Strengths["Dock"]=strength;
                // Sweep cell centers, transitions, and both ends of the row.
                for(int n=0;n<=cells.Count*4;n++){
                    PointAt(n*step/4,true);
                    var glass=BoundsIn(surface,root);
                    double right=glass.Left;
                    for(int j=0;j<cells.Count;j++){
                        var c=cells[j];var icon=BoundsIn(c.Glyph,root);
                        if((icon.Top-glass.Top)*dpi<1.95||(glass.Bottom-icon.Bottom)*dpi<1.95||
                           (icon.Left-right)*dpi<.95||icon.Right>glass.Right||BoundsIn(c.Slot,root)!=slots[j])
                            throw new InvalidOperationException("Dock icon out of bounds "+dpi+" size="+hub.P.Size+" pin="+j+" icon="+icon+" glass="+glass);
                        if(strength==0&&icon!=resting[j])throw new InvalidOperationException("Zero strength moved an icon");
                        if(n==4*j+2&&strength>0&&(icon.Width<resting[j].Width*1.1||icon.Top>=resting[j].Top))
                            throw new InvalidOperationException("Missing magnification "+dpi+" size="+hub.P.Size);
                        right=icon.Right;
                    }
                }
            }
            int center=cells.Count/2;
            PointAt((center+.5)*step,true);
            CheckPixels(root,dpi);
            PointAt(-1,true);
            for(int j=0;j<cells.Count;j++)
                if(BoundsIn(cells[j].Glyph,root)!=resting[j])throw new InvalidOperationException("Dock did not reset");
        }
        static int LabelCount(DependencyObject root){
            int count=0;var t=root as TextBlock;
            if(t!=null&&(t.Text=="应用库"||t.Text=="游戏"))count++;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)count+=LabelCount(VisualTreeHelper.GetChild(root,i));
            return count;
        }
        internal bool CheckDockLabels(Grid root,double dpi){
            hub.P.DockLabels=true;CheckLayout(root,dpi,2560/dpi);
            double wide=designedWidth;int count=LabelCount(root);
            hub.P.DockLabels=false;CheckLayout(root,dpi,2560/dpi);
            bool compact=designedWidth<wide&&LabelCount(root)==0;
            hub.P.DockLabels=true;CheckLayout(root,dpi,2560/dpi);
            return count==2&&compact&&LabelCount(root)==2;
        }
        internal bool CheckAnimation(Grid root){
            if(!Motion.Full)return true;
            var c=cells[cells.Count/2];
            Point center=c.Slot.TranslatePoint(new Point(c.Slot.ActualWidth/2,c.Slot.ActualHeight/2),pinRow);
            var glass=BoundsIn(surface,root);
            var rest=BoundsIn(c.Glyph,root);
            double peak=rest.Width;
            var sw=System.Diagnostics.Stopwatch.StartNew();
            int phase=0;
            PointAt(center.X);
            bool escaped=false;
            bool finished=Preview.Until(delegate{
                double t=sw.Elapsed.TotalMilliseconds;
                Rect b=BoundsIn(c.Glyph,root);
                if(!glass.Contains(b))escaped=true;
                peak=Math.Max(peak,b.Width);
                if(phase==0&&t>85){PointAt(-1);phase++;}
                else if(phase==1&&t>145){PointAt(center.X);phase++;}
                else if(phase==2&&t>395){PointAt(-1);phase++;}
                return phase==3&&t>685&&b==rest;
            },1600);
            return finished&&!escaped&&peak>rest.Width*1.1;
        }
        void CheckPixels(Grid root,double dpi){
            var image=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*dpi),(int)Math.Ceiling(root.ActualHeight*dpi),
                96*dpi,96*dpi,PixelFormats.Pbgra32);
            image.Render(root);
            int stride=image.PixelWidth*4;
            var pixels=new byte[stride*image.PixelHeight];image.CopyPixels(pixels,stride,0);
            foreach(var cell in cells){
                Rect b=BoundsIn(cell.Glyph,root);
                foreach(int x in new[]{(int)Math.Ceiling(b.Left*dpi)+1,(int)Math.Floor(b.Right*dpi)-2})
                foreach(int y in new[]{(int)Math.Ceiling(b.Top*dpi)+1,(int)Math.Floor(b.Bottom*dpi)-2}){
                    int k=y*stride+x*4;
                    if(pixels[k]<210||pixels[k+1]>45||pixels[k+2]<210){
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
                        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dock-failure.png")))png.Save(file);
                        for(FrameworkElement p=cell.Glyph;p!=null&&p!=root;p=VisualTreeHelper.GetParent(p) as FrameworkElement){
                            var clip=VisualTreeHelper.GetClip(p);
                            Console.WriteLine(p.GetType().Name+" size="+p.RenderSize+" rect="+BoundsIn(p,root)+" clip="+(clip==null?"none":clip.Bounds.ToString()));
                        }
                        throw new InvalidOperationException("Clipped dock corner: dpi="+dpi+" size="+hub.P.Size+" cell="+cells.IndexOf(cell)+" at "+x+","+y+" rect="+b);
                    }
                }
            }
        }
    }
    partial class Preview {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
        static void Pump(int milliseconds){
            var frame=new System.Windows.Threading.DispatcherFrame();
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
            timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
        static IntPtr Native(Visual v){return ((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(v)).Handle;}
        static void ProbeClick(FrameworkElement target,bool right=false){
            var pt=target.PointToScreen(new Point(target.ActualWidth/2,target.ActualHeight/2));
            int x=(int)pt.X,y=(int)pt.Y;
            if(WindowFromPoint(new System.Drawing.Point(x,y))!=Native(target))
                throw new InvalidOperationException("Test point is covered; refusing to click an unrelated window.");
            SetCursorPos(x,y);mouse_event(right?8u:2u,0,0,0,UIntPtr.Zero);mouse_event(right?16u:4u,0,0,0,UIntPtr.Zero);Pump(350);
        }
        static void MenuProbe(){
            var oldCursor=System.Windows.Forms.Cursor.Position;
            var blank=UI.Box(null,"#1A2944",0);
            var outside=new Window{Title="Xingyu menu regression: click target",Width=290,Height=170,Left=80,Top=80,Topmost=true,Content=blank,ShowInTaskbar=false};
            var h=new Hub(true);Populate(h);var dock=new Shelf(h);h.Dock=dock;
            dock.RefreshShelf();dock.Left=400;dock.Top=440;dock.Topmost=true;
            try{
                outside.Show();outside.Activate();dock.Show();Pump(350);
                var target=(FrameworkElement)dock.PreviewMenuTarget();
                var menu=new ContextMenu();int clicks=0;
                menu.Items.Add(UI.Item("Safe test action",null,delegate{clicks++;}));
                var parent=UI.Item("Submenu",null,null);
                var child=UI.Item("Test child",null,delegate{clicks++;});parent.Items.Add(child);menu.Items.Add(parent);
                UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(350);
                Check(menu.IsOpen&&!menu.StaysOpen&&UI.MenuWatchActive,"no-activate dock menu opens with temporary outside listener");
                ProbeClick(blank);
                Check(!menu.IsOpen&&!UI.MenuWatchActive,"actual outside left click dismisses dock menu and removes listener");
                UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(250);
                ProbeClick(blank,true);
                Check(!menu.IsOpen,"actual outside right click dismisses dock menu");
                UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(250);
                parent.IsSubmenuOpen=true;Pump(400);
                Check(parent.IsSubmenuOpen&&menu.IsOpen&&child.IsVisible,"submenu remains available");
                ProbeClick(child);
                Check(clicks==1&&!menu.IsOpen,"submenu selection acts once and dismisses root");
                UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(250);
                var fg=GetForegroundWindow();
                if(fg!=Native(blank)&&fg!=Native(menu)&&fg!=Native(target))throw new InvalidOperationException("Unexpected foreground; refusing to send Escape.");
                keybd_event(27,0,0,UIntPtr.Zero);keybd_event(27,0,2,UIntPtr.Zero);Pump(350);
                Check(!menu.IsOpen,"actual Escape dismisses dock menu");
                var next=new ContextMenu();next.Items.Add(UI.Item("Other",null,null));
                UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(200);
                UI.ShowMenu(next,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(200);
                Check(!menu.IsOpen&&next.IsOpen,"opening a new menu closes previous");
                next.IsOpen=false;
            }finally{
                dock.Close();outside.Close();h.Dispose();System.Windows.Forms.Cursor.Position=oldCursor;
            }
        }
        static void MenuTarget(){
            var blank=UI.Box(null,"#283D59",0);
            var targetWindow=new Window{Title="Xingyu isolated other process",Width=250,Height=170,Left=80,Top=80,Topmost=true,Content=blank,ShowInTaskbar=false};
            targetWindow.Closed+=delegate{Application.Current.Shutdown();};
            targetWindow.Show();targetWindow.Activate();targetWindow.UpdateLayout();
            var p=blank.PointToScreen(new Point(blank.ActualWidth/2,blank.ActualHeight/2));
            Console.WriteLine(Native(blank).ToInt64()+" "+(int)p.X+" "+(int)p.Y);Console.Out.Flush();
            Application.Current.Run();
        }
        static void MenuCrossProbe(){
            var oldCursor=System.Windows.Forms.Cursor.Position;
            var path=System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            var info=new System.Diagnostics.ProcessStartInfo(path,"menu-target"){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true};
            var foreign=System.Diagnostics.Process.Start(info);
            var h=new Hub(true);Populate(h);var dock=new Shelf(h);h.Dock=dock;
            dock.RefreshShelf();dock.Left=400;dock.Top=440;dock.Topmost=true;
            try{
                var task=foreign.StandardOutput.ReadLineAsync();
                if(!task.Wait(5000)||String.IsNullOrEmpty(task.Result))throw new InvalidOperationException("Other process target did not start");
                var parts=task.Result.Split(' ');
                var hwnd=new IntPtr(Int64.Parse(parts[0]));
                var p=new System.Drawing.Point(Int32.Parse(parts[1]),Int32.Parse(parts[2]));
                dock.Show();Pump(350);
                var target=dock.PreviewMenuTarget();
                var menu=new ContextMenu();int selected=0;
                var parent=UI.Item("Submenu",null,null);var child=UI.Item("Test leaf",null,delegate{selected++;});parent.Items.Add(child);
                menu.Items.Add(parent);menu.Items.Add(UI.Item("Safe action",null,delegate{selected++;}));
                foreach(bool right in new[]{false,true,false}){
                    UI.ShowMenu(menu,target,System.Windows.Controls.Primitives.PlacementMode.Top);Pump(250);
                    Check(menu.IsOpen&&UI.MenuWatchActive,"cross-process listener registered");
                    if(!right){parent.IsSubmenuOpen=true;Pump(250);Check(parent.IsSubmenuOpen&&child.IsVisible,"open child before cross-process click");}
                    if(WindowFromPoint(p)!=hwnd)throw new InvalidOperationException("Other process target covered; refusing unrelated click");
                    var sender=System.Threading.Tasks.Task.Run(delegate{System.Threading.Thread.Sleep(40);SetCursorPos(p.X,p.Y);mouse_event(right?8u:2u,0,0,0,UIntPtr.Zero);mouse_event(right?16u:4u,0,0,0,UIntPtr.Zero);});Pump(600);sender.Wait(1000);Console.WriteLine("Cross result: open="+menu.IsOpen+", watch="+UI.MenuWatchActive+", selected="+selected);
                    Check(!menu.IsOpen&&!UI.MenuWatchActive&&selected==0,"other process "+(right?"right":"left")+" click closes entire tree, no spurious action");
                }
            }finally{
                UI.CloseActiveMenu();dock.Close();h.Dispose();
                if(!foreign.HasExited){foreign.CloseMainWindow();if(!foreign.WaitForExit(1200))foreign.Kill();}
                foreign.Dispose();System.Windows.Forms.Cursor.Position=oldCursor;
            }
        }
        static void DockMotionChecks(){
            var p=new Prefs{Theme=3,DockPlayStyle=4,DockPlayStrength=100,Quality=4};
            p.Strengths["Dock"]=100;
            UI.ApplyLook(p);
            Check(Json.Read<Prefs>("{\"Schema\":3,\"Pins\":[]}").DockPlayStyle==4&&
                Files.Validate(new Prefs{DockPlayStyle=99,DockPlayStrength=-10}).DockPlayStyle==4&&
                Files.Validate(new Prefs{DockPlayStrength=150}).DockPlayStrength==100&&
                p.Clone().DockPlayStyle==4,"dock play styles persist and validate old preferences");
            Check(DockMotionLayer.SelectStyle(4,0)==1&&DockMotionLayer.SelectStyle(4,1)==2&&
                DockMotionLayer.SelectStyle(4,2)==3&&DockMotionLayer.SelectStyle(4,3)==1,
                "surprise mode cycles all three effects");
            double clock=0;var layer=new DockMotionLayer(()=>p,()=>clock);
            layer.Measure(new Size(400,72));layer.Arrange(new Rect(0,0,400,72));layer.UpdateLayout();
            try{
                var rendered=new System.Collections.Generic.List<byte[]>();
                for(int style=1;style<=3;style++){
                    layer.Clear();p.DockPlayStyle=style;clock=0;
                    layer.Pulse(new Point(200,36),true);clock=.24;layer.Advance(clock);
                    var image=Paint(layer,400,72);byte[] raw=new byte[400*72*4];image.CopyPixels(raw,400*4,0);
                    Check(raw.Where((b,i)=>i%4==3).Any(b=>b>0)&&!layer.IsHitTestVisible&&layer.Running,
                        "dock play style "+style+" renders real non-interactive pixels");
                    rendered.Add(raw);
                    clock=1.0;layer.Advance(clock);
                    Check(layer.Count==0&&!layer.Running,"dock play style "+style+" expires and stops its timer");
                }
                Check(!rendered[0].SequenceEqual(rendered[1])&&!rendered[1].SequenceEqual(rendered[2])&&
                    !rendered[0].SequenceEqual(rendered[2]),"aurora, stars and sakura have distinct rendered frames");
                clock=2;p.DockPlayStyle=4;for(int i=0;i<50;i++)layer.Pulse(new Point(200,36),true);
                Check(layer.Count==DockMotionLayer.MaxBursts,"frequent clicks cannot accumulate unbounded particles");
                p.DockPlayStyle=0;layer.Advance(clock);
                Check(!layer.Running&&layer.Count==0,"turning dock play off immediately stops local bursts");
                p.DockPlayStyle=4;p.DockPlayStrength=0;layer.Pulse(new Point(200,36),true);
                Check(!layer.Running&&layer.Count==0,"zero intensity produces no animation");
                p.DockPlayStrength=100;Check(!DockMotionLayer.Allowed(p,false),"reduced or paused global motion blocks local effect");
                p.FxMask&=~(int)Fx.Dock;layer.Pulse(new Point(200,36),true);
                Check(!layer.Running&&layer.Count==0,"dock effect switch also respects global settings");
            }finally{layer.Clear();}
        }
        static void LaunchCueProbe(){
            var previous=UI.Look;var p=new Prefs{Theme=3,AppLaunchAnimation=true,AppLaunchStyle=0,Quality=4};UI.ApplyLook(p);
            using(var cue=new LaunchCue()){
                try{
                    var foreground=GetForegroundWindow();
                    Check(cue.Show(p,null)&&cue.Active!=null&&cue.Active.IsProtected,"launch cue opens protected and noninteractive");
                    Check(GetForegroundWindow()==foreground,"launch cue does not activate or steal focus");
                    var own=cue.Active;Pump(70);
                    Check(own.FrameRate==Motion.RateFor(own),"launch cue targets the selected monitor refresh");
                    p.AppLaunchStyle=1;Check(cue.Show(p,null)&&own.Finished&&cue.Active!=own,"new launch cue replaces old window");
                    p.AppLaunchStyle=2;Check(cue.Show(p,null),"energy cue shows");
                    Check(Until(()=>cue.Active==null,1700),"launch cue auto closes with no remaining window");
                    foreach(int style in new[]{4,5,6}){
                        p.AppLaunchStyle=style;p.AppLaunchScale=style==4?80:style==5?100:150;
                        Check(cue.Show(p,null)&&cue.Active.IsProtected&&Until(()=>cue.Active==null,1700),"high refresh launch style completes "+style);
                    }
                    Check(GetForegroundWindow()==foreground,"launch style changes preserve foreground window");
                }finally{UI.ApplyLook(previous);}
            }
        }
        static void LaunchCueChecks(){
            var p=Files.Validate(new Prefs{AppLaunchStyle=99});
            Check(p.AppLaunchAnimation&&p.AppLaunchStyle==3&&p.Clone().AppLaunchStyle==3,"launch cue style defaults and clamps");
            Check(LaunchCue.Allowed(p,true,false,false)&&!LaunchCue.Allowed(p,false,false,false)&&!LaunchCue.Allowed(p,true,true,false)&&!LaunchCue.Allowed(p,true,false,true),"launch cue honors global motion, power saver, fullscreen");
            p.AppLaunchAnimation=false;Check(!LaunchCue.Allowed(p,true,false,false)&&!p.Clone().AppLaunchAnimation,"launch cue off persists");
            var area=new System.Drawing.Rectangle(-1920,0,1920,1040);
            foreach(var point in new[]{new System.Drawing.Point(-1900,3),new System.Drawing.Point(-5,1030)}){
                var placed=LaunchCueWindow.Place(area,point,1.5);Check(area.Contains(placed)&&placed.Width==216&&placed.Height==216,"launch cue stays in monitor work area");
            }
            var cuePanel=new LaunchCuePanel(new System.Windows.Controls.Image(),0,UI.Parse("#46CFE3"),false);
            var cueCanvas=cuePanel.Children[1] as System.Windows.Controls.Canvas;
            Check(cuePanel.Width==144&&cuePanel.Height==144&&cueCanvas!=null&&cueCanvas.Children.Count==1&&cueCanvas.Children[0] is System.Windows.Controls.Image,"launch cue is compact and contains only icon and art, no text");
            var frames=new System.Collections.Generic.List<byte[]>();
            foreach(int n in LaunchCue.Choices){
                var art=new LaunchCueArt(n,UI.Parse("#46CFE3"),false);art.Frame(.20);
                var bmp=Paint(art,144,144);var a=new byte[144*144*4];bmp.CopyPixels(a,144*4,0);
                art.Frame(.48);bmp=Paint(art,144,144);var b=new byte[144*144*4];bmp.CopyPixels(b,144*4,0);
                Check(!a.SequenceEqual(b),"launch cue style "+n+" animates distinct actual pixels");frames.Add(b); Check(b[3]==0&&b[(144*144-1)*4+3]==0,"launch cue transparent corners "+n);
            }
            Check(frames.Count==6&&frames.SelectMany((f,i)=>frames.Skip(i+1).Select(other=>!f.SequenceEqual(other))).All(value=>value),"all six launch cue effects render differently");
        }
        static void GlobalMotionProbe(){
            var h=new Hub(true);Populate(h);
            h.P.GlobalMotionStyle=1;h.P.GlobalMotionSpeed=100;h.P.Quality=4;h.P.MotionLevel=0;UI.ApplyLook(h.P);
            var w=new Library(h);h.Window=w;
            try{
                w.Open("首页");Pump(550);
                Check(w.IsVisible&&!w.ClosingNow&&w.WindowState==WindowState.Normal,"real library opening finishes normally");
                h.P.HideOnLaunch=false;h.FinishLaunchWindow();Pump(650);
                Check(w.IsVisible&&!w.ClosingNow,"launch completion keeps library visible when auto collapse is off");
                h.P.HideOnLaunch=true;h.FinishLaunchWindow();Pump(650);
                Check(!w.IsVisible&&!w.ClosingNow,"launch completion hides library when auto collapse is on");
                w.Open("首页");Pump(550);
                w.Collapse();Pump(65);
                Check(w.ClosingNow,"real library collapse animates before hiding");
                w.Open("游戏库");Pump(650);
                Check(w.IsVisible&&!w.ClosingNow&&w.WindowState==WindowState.Normal,"rapid reopen cancels pending collapse");
                w.Collapse();Pump(650);
                Check(!w.IsVisible&&!w.ClosingNow,"real library collapse hides and clears state");
                w.Open("首页");Pump(520);w.MinimizeAnimated();Pump(600);
                Check(w.WindowState==WindowState.Minimized&&!w.ClosingNow,"animated minimize preserves native minimized state");
                w.Open("全部应用");Pump(550);
                Check(w.WindowState==WindowState.Normal&&w.IsVisible&&!w.ClosingNow,"reopen after animated minimize restores visibility");
                int count=0;w.AnimateShutdown(delegate{count++;});Pump(650);
                Check(count==1,"exit animation completes exactly once");
                w.Open("首页");Pump(550);h.P.GlobalMotionStyle=4;UI.ApplyLook(h.P);w.Collapse();Pump(650);w.Open("游戏库");Pump(650);
                Check(w.IsVisible&&!w.ClosingNow,"random transition can collapse and reopen a real window");
                foreach(int style in new[]{5,6,7,8}){
                    h.P.GlobalMotionStyle=style;UI.ApplyLook(h.P);
                    w.Collapse();Pump(650);w.Open("首页");Pump(650);
                    Check(w.IsVisible&&!w.ClosingNow,"new style "+style+" real window reopens after collapse");
                }
                h.P.MotionLevel=2;UI.ApplyLook(h.P);w.Collapse();
                Check(!w.IsVisible&&!w.ClosingNow,"disable animations collapses immediately");
            }finally{w.Close();h.Dispose();}
        }
        static void GlobalMotionChecks(){
            var p=Files.Validate(new Prefs{Theme=3,GlobalMotionStyle=99,GlobalMotionSpeed=200,Quality=4});
            Check(p.GlobalMotionStyle==4&&p.GlobalMotionSpeed==160&&new Prefs().GlobalMotionStyle==1&&p.Clone().GlobalMotionSpeed==160,
                "new global motion preferences default, clamp and persist");
            p.GlobalMotionStyle=4;UI.ApplyLook(p);
            Check(p.Clone().GlobalMotionStyle==4&&Motion.Profiles.Length==9,"random global transition option persists and is selectable");
            int[] chosen=Enumerable.Range(0,80).Select(i=>Motion.ChooseProfile()).ToArray();
            Check(Enumerable.Range(0,10).All(n=>chosen.Skip(n*8).Take(8).Distinct().Count()==8&&chosen.Skip(n*8).Take(8).All(x=>x!=4)),"random transition covers all eight styles in each shuffled bag");
            Check(Enumerable.Range(1,chosen.Length-1).All(i=>chosen[i]!=chosen[i-1]),"random transition never repeats adjacent styles across bag boundaries");
            var fade=Motion.Pose(0,true,false,1,true);var bounce=Motion.Pose(1,true,false,1,true);
            var left=Motion.Pose(2,false,false,-1,true);var right=Motion.Pose(2,false,false,1,true);var zoom=Motion.Pose(3,true,false,1,true);
            Check(fade.X==0&&fade.Y==0&&fade.Scale==1&&bounce.Y>0&&bounce.Scale<1&&left.X<0&&right.X>0&&zoom.Scale<bounce.Scale,
                "four transition styles use distinct bounded transforms");
            Check(Motion.Pose(2,true,false,1,false).X==0&&Motion.Pose(3,true,true,1,false).Scale==1,
                "reduced motion removes movement and scale");
            int[] newStyles={5,6,7,8};
            foreach(int style in newStyles){
                p.GlobalMotionStyle=style;UI.ApplyLook(p);
                Check(Files.Validate(p.Clone()).GlobalMotionStyle==style&&Motion.ChooseProfile()==style,"new motion style "+style+" persists and selects");
                var incoming=Motion.Pose(style,true,false,1,true);var outgoing=Motion.Pose(style,true,true,1,true);var reduced=Motion.Pose(style,true,true,1,false);
                Check(incoming.Scale>=.75&&incoming.ScaleY>=.9&&Math.Abs(incoming.Angle)<=5&&Math.Abs(outgoing.Angle)<=5&&Math.Abs(incoming.X)<=50&&Math.Abs(incoming.Y)<=50&&reduced.Scale==1&&reduced.ScaleY==1&&reduced.X==0&&reduced.Y==0&&reduced.Angle==0,
                    "new style "+style+" bounded and honors reduced motion");
            }
            var vertical=Motion.Pose(5,true,false,1,true);var rotate=Motion.Pose(6,true,false,1,true);var expand=Motion.Pose(7,true,false,1,true);var diagonal=Motion.Pose(8,true,false,1,true);
            Check(vertical.Y>35&&vertical.X==0&&rotate.Angle!=0&&expand.ScaleY>expand.Scale&&diagonal.X!=0&&diagonal.Y!=0,
                "four new poses distinguish vertical, rotation, width expansion and diagonal");
            var reverseView=new Border{Width=100,Height=100};
            foreach(int style in newStyles){
                p.GlobalMotionStyle=style;UI.ApplyLook(p);int finished=0;
                Motion.WindowIn(reverseView);Pump(50);Motion.WindowOut(reverseView,delegate{finished++;});Motion.WindowIn(reverseView);
                Check(!Until(()=>finished!=0,750)&&reverseView.RenderTransform.Value.IsIdentity&&reverseView.Opacity==1,"new transition "+style+" rapid reversal cancels exit and settles");
            }
            p.GlobalMotionSpeed=60;UI.ApplyLook(p);int slow=Motion.TransitionDuration(true,false);
            p.GlobalMotionSpeed=160;UI.ApplyLook(p);Check(Motion.TransitionDuration(true,false)<slow,"higher motion speed shortens window animation");
            var view=new Border{Width=100,Height=100};int completed=0;
            p.GlobalMotionStyle=1;p.GlobalMotionSpeed=160;UI.ApplyLook(p);
            Motion.WindowOut(view,delegate{completed++;});
            Motion.WindowIn(view);
            Check(!Until(()=>completed!=0,650)&&view.Opacity==1&&view.RenderTransform.Value.IsIdentity,
                "reopen cancels obsolete exit callbacks and restores visual base state");
            Motion.WindowOut(view,delegate{completed++;});
            Check(Until(()=>completed==1,800),"window-out completes through animation or bounded fallback");
            Check(!Until(()=>completed!=1,300),"window-out completion is not duplicated");
            Motion.ResetTransition(view);
            p.MotionLevel=2;UI.ApplyLook(p);Motion.WindowOut(view,delegate{completed++;});
            Check(completed==2&&view.Opacity==1&&view.RenderTransform.Value.IsIdentity,
                "motion-off exit callback completes synchronously without transform");
            p.MotionLevel=0;p.GlobalMotionSpeed=100;p.GlobalMotionStyle=1;UI.ApplyLook(p);
        }
        static void ShelfChecks(){LaunchCueChecks();
            Check(Shelf.MinimizeRequest(0x112,0xf020)&&Shelf.MinimizeRequest(0x112,0xf023)&&
                !Shelf.MinimizeRequest(0x112,0xf060)&&!Shelf.MinimizeRequest(0x18,0xf020),
                "only the dock minimize command is consumed, including low system bits");
            Check(Json.Read<Prefs>("{\"Schema\":3}").DockLabels&&!Json.Read<Prefs>(Json.Write(new Prefs{DockLabels=false})).DockLabels,"dock labels default visible and persist when hidden");
            Files.Data=Path.Combine(target,"shelf-"+Guid.NewGuid().ToString("N"));
            using(var h=new Hub(true){Data=new Snapshot(),P=new Prefs{Theme=3,PinsSet=true,Quality=EffectField.HighRefresh}}){
                UI.ApplyLook(h.P);
                var pixels=new byte[64*64*4];
                for(int i=0;i<pixels.Length;i+=4)pixels[i]=pixels[i+2]=pixels[i+3]=255;
                var tile=BitmapSource.Create(64,64,96,96,PixelFormats.Pbgra32,null,pixels,64*4);
                tile.Freeze();Icons.Images["check-dock-square"]=tile;
                for(int i=0;i<12;i++)h.Data.Entries.Add(new Entry{Id="test-"+i,Name="Pin "+i,Icon="check-dock-square"});
                foreach(int percent in new[]{100,125,150,175,200,225,250,300,350,400}){
                    double dpi=percent/100d;
                    var dock=new Shelf(h);
                    var root=dock.AttachForLayout(dpi);
                    foreach(int size in new[]{0,1,2}){
                        h.P.Size=size;
                        foreach(int pins in new[]{1,8,12}){
                            h.P.Pins=h.Data.Entries.Take(pins).Select(e=>e.Id).ToList();
                            h.P.Gap=pins==1?8:pins==8?60:18;
                            dock.CheckLayout(root,dpi,(pins==12?1024:2560)/dpi);
                            if(percent==125&&pins==8&&Motion.Full)
                                Check(dock.CheckAnimation(root),"in-flight reversal and return at 125%, size "+size);
                        }
                        Check(true,"dock bounds, fixed slots and rendered corners at "+percent+"%, size "+size+" with 1/8/12 pins");
                    }
                    if(percent==125||percent==200){h.P.Size=1;h.P.Pins=h.Data.Entries.Take(8).Select(e=>e.Id).ToList();Check(dock.CheckDockLabels(root,dpi),"dock text toggles without removing icons or clipping at "+percent+"%");}
                    dock.Close();
                }
            }
        }
    }
}
