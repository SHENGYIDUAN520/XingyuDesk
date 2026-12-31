using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media.Animation;
namespace Xingyu {
    sealed partial class Shelf:Window {
        readonly Hub hub;
        readonly Border surface;
        readonly AudioStrip audioStrip;
        DockMotionLayer playMotion;
        readonly DispatcherTimer check;
        readonly DispatcherTimer observe;
        readonly DispatcherTimer settle;
        readonly WinEventProc onForeground;
        IntPtr foregroundHook,observedForeground;
        bool queued;
        DateTime settleUntil;
        IntPtr hwnd;
        bool wasDesktop,wasPlaced;
        Rect work;
        System.Drawing.Rectangle monitorArea;
        int monitorRate;
        double designedWidth,designedHeight,bottom,topInset=28;
        delegate void WinEventProc(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time);
        [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint process,uint thread,uint flags);
        [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int how);
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(POINT point);
        [StructLayout(LayoutKind.Sequential)]struct POINT {public int X,Y;}
        public Shelf(Hub h) {
            hub=h;Title="星屿启动栏";ShowInTaskbar=false;ShowActivated=false;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
            WindowStartupLocation=WindowStartupLocation.Manual;UseLayoutRounding=true;SnapsToDevicePixels=true;
            FontFamily=UI.Han;Focusable=false;
            surface=UI.Box(null,null,24);
            surface.MouseMove+=Follow;
            surface.MouseLeave+=delegate{Leave();};
            surface.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(playMotion!=null)playMotion.Pulse(e.GetPosition(playMotion),true);};
            if(hub.Demo)Content=surface;
            else{
                audioStrip=new AudioStrip{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
                Content=UI.Layers(surface,audioStrip);
            }
            MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e){
                if(e.Handled)return;
                UI.ShowMenu(DockMenu(),surface,PlacementMode.MousePoint);e.Handled=true;
            };
            SourceInitialized+=delegate{
                hwnd=new WindowInteropHelper(this).Handle;
                int style=GetWindowLong(hwnd,-20);
                SetWindowLong(hwnd,-20,(style|0x80|0x08000000)&~0x40000);
                SetWindowLong(hwnd,-16,GetWindowLong(hwnd,-16)&~0x20000); // no WS_MINIMIZEBOX
                HwndSource.FromHwnd(hwnd).AddHook(Hook);
            };
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(!hub.Ending&&!hub.Demo){e.Cancel=true;hub.ToggleDock();}};
            check=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(850)};
            check.Tick+=delegate{WatchDesktop();EnsureVisible();};
            // Show Desktop can change foreground without delivering a WinEvent.
            // Only compare HWNDs on the fast path. Keep audio and screen checks slow.
            observe=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(32)};
            observe.Tick+=delegate{
                if(Motion.Suspended){observe.Stop();return;}
                if(Displays.EnteredDesktop(ref observedForeground))QueueRepair();
            };
            settle=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(16)};
            settle.Tick+=delegate{
                if(!IsVisible||hub.Ending||!hub.P.Dock||!Displays.DesktopActive()||DateTime.UtcNow>=settleUntil){settle.Stop();return;}
                RestorePlacement(true);
            };
            onForeground=ForegroundChanged;
            IsVisibleChanged+=delegate{
                if(!hub.Demo&&IsVisible){WatchDesktop();check.Start();}
                else StopMonitoring();
            };
            Closed+=delegate{StopMonitoring();hwnd=IntPtr.Zero;};
        }
        void WatchDesktop(){
            if(!Motion.Suspended&&!observe.IsEnabled)observe.Start();
            if(foregroundHook!=IntPtr.Zero)return;
            // The process raising EVENT_SYSTEM_FOREGROUND on Win+D is not always
            // Explorer. Observe only this event and verify the desktop at delivery.
            foregroundHook=SetWinEventHook(3,3,IntPtr.Zero,onForeground,0,0,0);
        }
        public void StopMonitoring(){
            check.Stop();observe.Stop();settle.Stop();
            DockPopup.CloseFor(this);
            observedForeground=IntPtr.Zero;
            if(playMotion!=null)playMotion.Clear();
            if(audioStrip!=null)audioStrip.SetActive(false);
            if(foregroundHook!=IntPtr.Zero)UnhookWinEvent(foregroundHook);
            foregroundHook=IntPtr.Zero;
        }
        void ForegroundChanged(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time){
            if(hook==foregroundHook&&Displays.EnteredDesktop(ref observedForeground))QueueRepair();
        }
        void QueueRepair(){
            if(queued||hub.Ending||Dispatcher.HasShutdownStarted)return;
            queued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
                queued=false;
                if(!IsVisible||!hub.P.Dock||hub.Ending)return;
                EnsureVisible(true);
                // Explorer can complete the z-order change after its foreground event.
                settleUntil=DateTime.UtcNow.AddMilliseconds(460);
                settle.Stop();settle.Start();
            }));
        }
        internal static bool MinimizeRequest(int msg,long command){
            return msg==0x0112&&(command&0xFFF0)==0xF020; // WM_SYSCOMMAND / SC_MINIMIZE
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool done){
            if(!hub.Ending&&hub.P.Dock){
                if(MinimizeRequest(msg,w.ToInt64())){done=true;return IntPtr.Zero;}
                if(msg==0x0005&&w.ToInt64()==1)QueueRepair(); // WM_SIZE / SIZE_MINIMIZED
            }
            if(msg==0x7E||msg==0x1A||msg==0x02E0)Dispatcher.BeginInvoke(new Action(Position));
            if(msg==0x21){done=true;return new IntPtr(3);}
            return IntPtr.Zero;
        }
        public void Display(){
            if(!hub.P.Dock)return;
            if(!IsVisible){Show();wasPlaced=false;PreviewMotion();}
            Position();
            if(!wasPlaced&&hwnd!=IntPtr.Zero){
                if(!Displays.AboveDesktop(hwnd))SetWindowPos(hwnd,new IntPtr(1),0,0,0,0,0x0013);
                wasDesktop=Displays.DesktopActive();
                wasPlaced=true;
            }
        }
        public void RestMotion(){Leave();UpdateAudio();}
        public void Reposition(){wasPlaced=false;Position();Display();}
        void Position(){
            if(hub.Demo||designedWidth<1)return;
            var screen=Displays.ScreenFor(hub.P.Display,false);
            monitorArea=screen.WorkingArea;
            monitorRate=EffectField.Fps(EffectField.HighRefresh,Displays.RefreshRate(screen));
            if(audioStrip!=null)audioStrip.FollowScreen(monitorRate);
            double dpi=Displays.Scale(screen);
            work=new Rect(monitorArea.Left/dpi,monitorArea.Top/dpi,monitorArea.Width/dpi,monitorArea.Height/dpi);
            FitToWidth(work.Width);
            var bounds=Displays.Place(monitorArea,Width,Height,dpi,Math.Max(0,hub.P.Gap-16),false);
            Displays.Position(this,bounds,dpi);
        }
        void FitToWidth(double available){
            double scale=Math.Max(.2,Math.Min(1,(available-10)/designedWidth));
            Width=designedWidth*scale;Height=designedHeight*scale;
            // A LayoutTransform does not include the outer margin. Scale that space
            // too so a full row on a narrow/high-DPI screen keeps its glass height.
            surface.Margin=new Thickness(18*scale,topInset*scale,18*scale,bottom*scale);
            surface.LayoutTransform=scale<1?new ScaleTransform(scale,scale):Transform.Identity;
            if(audioStrip!=null){
                audioStrip.Width=Math.Max(1,(Width-36*scale)*hub.P.AudioWidth/100d);
                audioStrip.Height=hub.P.AudioHeight*scale;audioStrip.Margin=new Thickness(0,2*scale,0,0);
                audioStrip.Configure(hub.P.AudioStyle,hub.P.AudioSensitivity,hub.P.AudioCycle);
                audioStrip.Visibility=hub.P.AudioBars?Visibility.Visible:Visibility.Collapsed;
            }
        }
        bool IsFrontAtCenter(){
            if(!IsVisible||hwnd==IntPtr.Zero||ActualWidth<=0||ActualHeight<=0)return false;
            try {
                var pt=surface.PointToScreen(new Point(surface.ActualWidth/2,surface.ActualHeight/2));
                return WindowFromPoint(new POINT{X=(int)pt.X,Y=(int)pt.Y})==hwnd;
            }catch{return false;}
        }
        void UpdateAudio(){
            if(audioStrip!=null)audioStrip.SetActive(IsVisible&&!hub.Ending&&hub.P.Dock&&AudioStrip.Allowed(hub.P,Displays.Fullscreen(),Displays.PowerSaving||Motion.Suspended,SystemParameters.ClientAreaAnimation),hub.P.AudioTrueSpectrum);
        }
        void RestorePlacement(bool desktop){
            if(IsIconic(hwnd)||!IsWindowVisible(hwnd))ShowWindow(hwnd,4); // SW_SHOWNOACTIVATE
            if(desktop&&!IsFrontAtCenter())Displays.AboveDesktop(hwnd);
        }
        void EnsureVisible(bool foregroundEvent=false){
            if(!IsVisible||hwnd==IntPtr.Zero||!hub.P.Dock||hub.Ending)return;
            bool desktop=Displays.DesktopActive();
            RestorePlacement(desktop);
            UpdateAudio();
            if(desktop&&monitorArea!=Displays.ScreenFor(hub.P.Display,false).WorkingArea)Position();
            bool returned=desktop&&(foregroundEvent||!wasDesktop);
            wasDesktop=desktop;
            if(returned&&hub.Air!=null)hub.Air.DesktopShown();
        }
        public object Measurement(){
            return new {visible=IsVisible,shown=IsWindowVisible(hwnd),minimized=IsIconic(hwnd),desktopActive=Displays.DesktopActive(),hit=IsFrontAtCenter(),watching=foregroundHook!=IntPtr.Zero,
                x=Left,y=Top,w=ActualWidth,h=ActualHeight,screenW=work.Width,screenH=work.Height,buttons=hub.DockSlots.Count,topmost=Topmost,audioEnabled=hub.P.AudioBars,audioTrueSpectrum=hub.P.AudioTrueSpectrum,audioConnected=audioStrip!=null&&audioStrip.Connected,audioMeter=audioStrip!=null&&audioStrip.MeterOnly};
        }
        ContextMenu DockMenu() {
            var menu=new ContextMenu();
            menu.Items.Add(UI.Item("打开应用库",UI.Apps,delegate{hub.Show("首页");}));
            menu.Items.Add(UI.Item("游戏库",UI.Game,delegate{hub.Show("游戏库");}));
            menu.Items.Add(UI.Item("管理启动栏",UI.Pin,delegate{hub.Show("启动栏");}));
            menu.Items.Add(UI.Item("分组与排序",UI.Sort,()=>hub.ManagePins()));
            if(hub.CanRestoreDock(false)||hub.CanRestoreDock(true))menu.Items.Add(hub.DockHistoryMenu());
            menu.Items.Add(UI.Item(hub.P.AudioBars?"关闭音频律动条":"开启音频律动条","\uE189",delegate{hub.P.AudioBars=!hub.P.AudioBars;hub.Changed(null);UpdateAudio();}));
            menu.Items.Add(UI.Item(hub.P.AudioTrueSpectrum?"切回壁纸兼容采样":"真实频谱优先（可能影响壁纸音频）","\uE189",delegate{hub.P.AudioTrueSpectrum=!hub.P.AudioTrueSpectrum;hub.Changed(null);UpdateAudio();}));
            menu.Items.Add(UI.Item("立即同步",UI.Refresh,delegate{hub.Sync.Run(true);}));
            UI.Split(menu);
            menu.Items.Add(UI.Item("桌面文件",UI.Folder,delegate{hub.OpenFolder(Files.Desktop);}));
            menu.Items.Add(UI.Item(hub.DesktopHidden?"显示原桌面图标":"隐藏桌面图标",hub.DesktopHidden?UI.Eye:UI.Hide,hub.ToggleDesktop));
            menu.Items.Add(UI.Item("特效中心","\uE790",delegate{hub.Show("特效中心");}));
            menu.Items.Add(UI.Item("设置",UI.Settings,delegate{hub.Show("设置");}));
            menu.Items.Add(UI.Item("恢复原桌面并停用自启",UI.Back,delegate{hub.Quit(true);},UI.Soft));
            return menu;
        }
        Button Fit(Button b,double w,double h) {
            b.Width=w;b.Height=h;b.Focusable=false;b.IsTabStop=false;
            b.MouseEnter+=delegate{if(playMotion!=null&&b.IsArrangeValid&&ReferenceEquals(PresentationSource.FromVisual(b),PresentationSource.FromVisual(playMotion)))playMotion.Pulse(b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),playMotion),false);};
            ToolTipService.SetPlacement(b,PlacementMode.Top);ToolTipService.SetVerticalOffset(b,-11);
            return b;
        }
        // The row itself never moves. Each glyph has a private transform and a small pool of light.
        sealed class Cell {
            public ScaleTransform Zoom=new ScaleTransform(1,1);
            public TranslateTransform Lift=new TranslateTransform();
            public FrameworkElement Halo,Line,Glyph,Slot;
            public double Amount;
        }
        readonly List<Cell> cells=new List<Cell>();
        double pitch,iconSize;
        FrameworkElement pinRow;
        FrameworkElement lights;
        TranslateTransform lightX;
        bool tracking;
        public static double Weight(double cellsAway){
            double x=Math.Min(1,Math.Abs(cellsAway)/1.89);
            double s=Math.Cos(x*Math.PI/2);
            return s*s;
        }
        // Work in the glass panel's coordinates. Account for layout rounding,
        // fit-to-screen scaling and a physical-pixel allowance for antialiasing.
        void Limits(Cell c,out double growth,out double lift){
            var glyph=c.Glyph;
            double w=glyph.ActualWidth,h=glyph.ActualHeight;
            double halfW=(w>0?w:iconSize)/2,halfH=(h>0?h:iconSize)/2;
            double panelWidth=surface.ActualWidth>0?surface.ActualWidth:designedWidth-36;
            double panelHeight=surface.ActualHeight>0?surface.ActualHeight:iconSize+34;
            Point center=new Point(panelWidth/2,panelHeight/2);
            if(w>0&&h>0&&glyph.IsArrangeValid){
                // Exclude the current animated transform when measuring its resting center.
                var parent=(UIElement)VisualTreeHelper.GetParent(glyph);
                Vector offset=VisualTreeHelper.GetOffset(glyph);
                center=parent.TranslatePoint(new Point(offset.X+halfW,offset.Y+halfH),surface);
            }
            var dpi=VisualTreeHelper.GetDpi(surface);
            double pixelsPerDip=Math.Max(.2,Math.Min(dpi.DpiScaleX,dpi.DpiScaleY)*surface.LayoutTransform.Value.M11);
            double inset=Math.Max(3.5,1.5+2.5/pixelsPerDip);
            double slot=c.Slot.ActualWidth>0?c.Slot.ActualWidth:pitch;
            double side=Math.Min(slot/2-inset*.7,Math.Min(center.X,panelWidth-center.X)-inset);
            double up=Math.Max(0,center.Y-halfH-inset);
            double down=Math.Max(0,panelHeight-center.Y-halfH-inset);
            // Reserve at least a third of the headroom for lift. Every intermediate
            // scale/lift pair fits even when an animation reverses mid-flight.
            growth=Math.Max(0,Math.Min(.405,Math.Min(side/halfW-1,Math.Min(up*.64,down)/halfH)));
            lift=Math.Max(0,Math.Min(halfH*.96,up-halfH*growth));
        }
        internal void PointAt(double x,bool immediate=false){
            double span=pinRow!=null&&pinRow.ActualWidth>0?pinRow.ActualWidth:cells.Count*pitch;
            bool over=x>=0&&x<=span&&((Motion.Full&&hub.P.Has(Fx.Dock))||immediate);
            double k=hub.P.Strength(Fx.Dock)/100d;
            for(int i=0;i<cells.Count;i++){
                var c=cells[i];
                double a=over?Weight(x*cells.Count/span-i-.5):0;
                if(!immediate&&Math.Abs(c.Amount-a)<.024&&a>0)continue;
                if(!immediate&&a==0&&c.Amount==0)continue;
                c.Amount=a;
                double growth=0,lift=0;
                if(a>0)Limits(c,out growth,out lift);
                double scale=1+a*k*growth,y=-a*k*lift;
                if(immediate){
                    c.Zoom.BeginAnimation(ScaleTransform.ScaleXProperty,null);
                    c.Zoom.BeginAnimation(ScaleTransform.ScaleYProperty,null);
                    c.Lift.BeginAnimation(TranslateTransform.YProperty,null);
                    c.Zoom.ScaleX=c.Zoom.ScaleY=scale;c.Lift.Y=y;c.Halo.Opacity=a;c.Line.Opacity=a;
                }else{
                    int ms=a>0?155:256;
                    // Spring only on return. A BackEase on entry would overshoot the limit.
                    Motion.Scale(c.Zoom,scale,ms,a==0,monitorRate);
                    Motion.Move(c.Lift,TranslateTransform.YProperty,y,ms,a==0,monitorRate);
                    Motion.Fade(c.Halo,a,ms,monitorRate);Motion.Fade(c.Line,a,ms,monitorRate);
                }
            }
        }
        public void PreviewMotion(){
            if(hub.Demo||!IsVisible||!Motion.Enabled)return;
            Motion.Entrance(surface,7,0,270,.982);
            if(!Motion.Full||!hub.P.Has(Fx.Dock))return;
            int i=0;
            foreach(var c in cells){
                var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
                Motion.Pace(a,monitorRate);
                int wait=45*i++;
                double growth,lift;Limits(c,out growth,out lift);
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
                a.KeyFrames.Add(new EasingDoubleKeyFrame(-Math.Min(10,lift)*hub.P.Strength(Fx.Dock)/100d,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait+170)),Motion.Ease()));
                a.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait+440)),Motion.Ease(true)));
                c.Lift.BeginAnimation(TranslateTransform.YProperty,a);
            }
        }
        public void AnimateShutdown(Action finish){
            var root=Content as FrameworkElement;
            if(!IsVisible||root==null||!Motion.Enabled){finish();return;}
            Motion.PageOut(root,finish);
        }
        public void PreviewPlay(){
            if(playMotion==null||!IsVisible)return;
            double w=playMotion.ActualWidth,h=playMotion.ActualHeight;
            foreach(double pos in new[]{.29,.5,.71})playMotion.Pulse(new Point(w*pos,h*.53),true);
        }
        void Follow(object sender,MouseEventArgs e){
            if(!Motion.Full||lights==null||!hub.P.Has(Fx.Shine))return;
            double x=e.GetPosition(surface).X;
            if(!tracking){tracking=true;lightX.X=x-74;Motion.Fade(lights,hub.P.Strength(Fx.Shine)*.01,180,monitorRate);}
            else if(Math.Abs((double)lightX.GetAnimationBaseValue(TranslateTransform.XProperty)+74-x)>2)
                Motion.Move(lightX,TranslateTransform.XProperty,x-74,128,false,monitorRate);
        }
        void Leave(){
            tracking=false;if(lights!=null)Motion.Fade(lights,0,250,monitorRate);PointAt(-1);
        }
        static Border Divider(double size){
            var line=UI.Size(UI.Rule(true,"#509EB9EE",11),1,size-2);
            line.Background=UI.Gradient("#1A99CFFF","#8A99CFFF",88);return line;
        }
        public void RefreshShelf(){
            if(playMotion!=null)playMotion.Clear();
            cells.Clear();tracking=false;
            double size=hub.P.Size==0?29:hub.P.Size==2?44:36;
            double unit=size+21,inside=size+17,bar=inside+17;
            pitch=unit;iconSize=size;
            var row=UI.Row();row.HorizontalAlignment=HorizontalAlignment.Center;
            var logo=Icons.Image(Icons.Logo,size+1);
            var logoButton=Fit(UI.Btn(UI.Center(hub.P.DockLabels? (FrameworkElement)UI.Row(logo,UI.Margin(UI.T("应用库",14,UI.White,true),10,0,3)):logo),delegate{hub.Show("首页");},"打开应用库"+(hub.Hotkey==""?"":"  ·  "+hub.Hotkey)),hub.P.DockLabels?size+77:unit,inside);
            UI.Animate(logoButton,logo,1.16);row.Children.Add(logoButton);
            var game=UI.Glyph(UI.Game,23,"#CCC0FF");
            var display=Fit(UI.Btn(UI.Center(hub.P.DockLabels? (FrameworkElement)UI.Row(game,UI.Margin(UI.T("游戏",14,"#F0EBFF",true),7)):game),delegate{hub.Show("游戏库");},"打开游戏库"),hub.P.DockLabels?81:unit,inside);
            UI.Animate(display,game,1.19);row.Children.Add(display);
            row.Children.Add(Divider(size));
            var pins=hub.DockSlots;
            var drag=new DockDrag(hub);
            var rail=UI.Row();pinRow=rail;rail.Background=Brushes.Transparent;
            foreach(var e in pins) {
                var entry=e;var cell=new Cell();
                var img=UI.Center(DockPopup.Icon(e,size));
                var move=new TransformGroup();move.Children.Add(cell.Zoom);move.Children.Add(cell.Lift);
                img.RenderTransformOrigin=new Point(.5,.5);img.RenderTransform=move;
                var halo=UI.Box(null,null,20);halo.Margin=new Thickness(1,7,1,7);
                halo.Background=UI.Glow("#83498BFF");halo.Opacity=0;
                var line=UI.Size(UI.Box(null,"#ACF1FF",2),14,3);
                line.VerticalAlignment=VerticalAlignment.Bottom;line.Margin=new Thickness(0,0,0,9);line.Opacity=0;
                cell.Halo=halo;cell.Line=line;cells.Add(cell);
                // Fractional DPI can give a fixed-height Grid an implicit layout clip.
                // Give the glyph the full safe height instead of cropping its transform.
                var marker=DockDrag.Marker();
                var layers=UI.Layers(halo,img,line,marker);layers.IsHitTestVisible=false;
                Button b=null;
                b=Fit(UI.Btn(layers,delegate{hub.OpenSlot(entry,b,true);},entry.Description(hub.P)+"  ·  拖动排序，中心停留"+(entry.Grouped?"合并文件夹":"建组")+"，右键管理"),unit,bar-4);
                b.Name="ShelfPin"+(cells.Count-1);
                drag.Attach(entry,b,b,marker);
                b.VerticalContentAlignment=VerticalAlignment.Stretch;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                cell.Glyph=img;cell.Slot=b;
                b.PreviewMouseLeftButtonUp+=delegate{
                    if(!DockMotionLayer.Allowed(hub.P,Motion.Full))return;
                    double current=cell.Lift.Y,rest=(double)cell.Lift.GetAnimationBaseValue(TranslateTransform.YProperty);
                    // Compress and spring back along the safe vertical range, without overshooting the layout.
                    var bounce=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
                    bounce.KeyFrames.Add(new DiscreteDoubleKeyFrame(current,KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    bounce.KeyFrames.Add(new EasingDoubleKeyFrame(Math.Min(0,current+7),KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(78)),Motion.Ease()));
                    bounce.KeyFrames.Add(new EasingDoubleKeyFrame(rest,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(285)),Motion.Ease()));
                    Motion.Pace(bounce,monitorRate);cell.Lift.BeginAnimation(TranslateTransform.YProperty,bounce);
                };
                UI.Context(b,()=>hub.SlotMenu(entry));rail.Children.Add(b);
            }
            rail.MouseMove+=delegate(object o,MouseEventArgs e){PointAt(e.GetPosition(rail).X);};
            rail.MouseLeave+=delegate{PointAt(-1);};
            row.Children.Add(rail);
            if(pins.Count==0){
                row.Children.Add(Fit(UI.Btn(UI.Center(UI.Row(UI.G(UI.Plus,15,UI.Blue),UI.Margin(UI.T("固定应用",13,UI.Pale),6))),delegate{hub.Show("启动栏");},"管理启动栏"),114,inside));
            }
            row.Children.Add(Divider(size));
            var files=UI.Glyph(UI.Folder,21,"#C3DFFF");
            var fb=Fit(UI.Btn(files,delegate{hub.OpenFolder(Files.Desktop);},"打开桌面文件夹"),42,inside);
            UI.Animate(fb,files,1.16);row.Children.Add(fb);
            var eye=UI.Glyph(hub.DesktopHidden?UI.Eye:UI.Hide,20,UI.Pale);
            var eb=Fit(UI.Btn(eye,hub.ToggleDesktop,hub.DesktopHidden?"显示原桌面图标":"隐藏桌面图标"),42,inside);
            UI.Animate(eb,eye,1.14);row.Children.Add(eb);
            Button more=null;
            var dots=UI.G(UI.Menu,19,UI.Pale);
            more=Fit(UI.Btn(dots,delegate{UI.Open(DockMenu(),more,true);},"管理启动栏与桌面"),38,inside);
            UI.Animate(more,dots,1.22);row.Children.Add(more);
            row.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double barWidth=row.DesiredSize.Width+30;
            double radius=hub.P.Size==0?22:hub.P.Size==1?26:30;
            var backing=UI.Box(null,null,radius,0,"#7897B5EA");
            backing.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.B("#F2355189").Color,0),new GradientStop(UI.B("#F121345B").Color,.30),
                new GradientStop(UI.B("#F016223E").Color,.72),new GradientStop(UI.B("#EE272850").Color,1)},13);
            backing.BorderBrush=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.B("#C2C0EDFF").Color,0),new GradientStop(UI.B("#657597D4").Color,.38),
                new GradientStop(UI.B("#365779BD").Color,.71),new GradientStop(UI.B("#9D9B93EF").Color,1)},66);
            backing.Effect=UI.Shadow(18,4,.48);
            var wash=UI.Box(null,null,radius-1);
            wash.Margin=new Thickness(1);
            wash.Background=UI.Gradient("#12CBFAFF","#01284870",90);
            var glint=UI.Size(UI.Box(null,null,1),Math.Min(280,barWidth*.43),1);
            glint.VerticalAlignment=VerticalAlignment.Top;
            glint.Background=UI.Glow("#C9D6FCFF");
            lightX=new TranslateTransform();
            var beam=UI.Size(UI.Box(null,null,8),148,bar*1.25);
            beam.Background=UI.Glow("#454EA9FF");beam.RenderTransform=lightX;
            beam.HorizontalAlignment=HorizontalAlignment.Left;beam.VerticalAlignment=VerticalAlignment.Center;beam.Opacity=0;
            lights=beam;
            var glass=UI.Layers(wash,glint,beam);glass.IsHitTestVisible=false;
            glass.Clip=new RectangleGeometry(new Rect(0,0,barWidth,bar),radius,radius);
            if(UI.IsGlass){
                backing.Background=UI.Paint(UI.Parse("#220E2A4E"));
                backing.Effect=UI.Shadow(18,5,.39);
            }
            playMotion=new DockMotionLayer(()=>hub.P);
            playMotion.Clip=new RectangleGeometry(new Rect(0,0,barWidth,bar),radius,radius);
            if(UI.HasGlass&&!UI.IsGlass){backing.Background=Brushes.Transparent;backing.Effect=UI.Shadow(18,5,.36);}
            surface.Child=UI.Layers(backing,new Frost(true,radius),glass,row,playMotion);
            surface.CornerRadius=new CornerRadius(radius);
            bottom=Math.Min(16,Math.Max(3,hub.P.Gap));
            topInset=AudioStrip.TopInset(hub.P.AudioBars,hub.P.AudioHeight);designedWidth=barWidth+36;designedHeight=bar+topInset+bottom;
            if(hub.Demo)FitToWidth(designedWidth+10);else{Position();UpdateAudio();}
        }
    }
}
