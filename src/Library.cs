using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Diagnostics;
using System.IO;

namespace Xingyu {
    sealed partial class Library:Window {
        readonly Hub hub;
        Prefs P {get{return hub.P;}}
        readonly Grid stage;
        readonly Viewbox shell;
        bool transition;
        readonly DockPanel body;
        readonly StackPanel primaryNav,navigation;
        readonly ScrollViewer scroller,navScroll;
        readonly StackPanel content;
        readonly TextBox query;
        readonly TextBlock prompt,foot,hotkey;
        readonly FrameworkElement dot;
        readonly Border searchBorder;
        readonly Button closeSearch,refresh;
        readonly Border toast;
        readonly TextBlock toastLabel;
        readonly DispatcherTimer toastClock,clock;
        readonly DispatcherTimer trimAfterHide=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(25)};
        TextBlock clockText,dateText;
        string page="首页",gameFilter="全部",packFilter="全部";
        bool silent,ask,widgetFromSettings;
        Grid modal;
        int highlighted=-1;
        List<Entry> current=new List<Entry>();
        List<Button> currentButtons=new List<Button>();
        int columns=4;
        const double DesignW=1120,DesignH=760;
        public Library(Hub h) {
            hub=h;Title=Files.Brand;Icon=Icons.Logo;WindowStartupLocation=WindowStartupLocation.Manual;
            Background=Brushes.Transparent;AllowsTransparency=true;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            ShowInTaskbar=true;UseLayoutRounding=true;SnapsToDevicePixels=true;FontFamily=UI.Han;
            stage=UI.Layers();stage.Width=DesignW;stage.Height=DesignH;
            var frame=UI.Box(stage,"#101B30",22,0,"#536986");
            frame.Background=UI.Gradient("#162642","#0C1428",61);
            frame.BorderBrush=UI.Gradient("#648AB0E2","#453C517B",74);
            var layout=UI.Columns(201,1,-1);
            stage.Children.Add(new Frost(false,21));
            stage.Children.Add(layout);
            var side=UI.Rows(72,0,-1,110);side.Margin=new Thickness(12,0,11,0);
            var sidebar=UI.Box(side,"#0F192E");sidebar.Background=UI.Gradient("#131F39","#0D152A",82);sidebar.CornerRadius=new CornerRadius(21,0,0,21);
            UI.Place(layout,sidebar);
            UI.Place(layout,UI.Rule(true,"#283652"),1);
            var brand=BrandHeader();AllowDrag(brand);
            UI.Place(side,brand);
            // Main destinations stay visible even when custom categories overflow.
            primaryNav=UI.Margin(UI.Col(),0,0,4);primaryNav.Name="PrimaryNavigation";
            UI.Place(side,primaryNav,0,1);
            navigation=UI.Col();navigation.Margin=new Thickness(0,0,4,0);
            navScroll=UI.Scroll(navigation);navScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            navScroll.Style=(Style)Application.Current.FindResource("NavScrollViewer");
            System.Windows.Automation.AutomationProperties.SetName(navScroll,"应用分类");
            UI.Place(side,navScroll,0,2);
            sidebarFoot=UI.Margin(UI.Col(),0,0,4,5);
            UI.Place(side,sidebarFoot,0,3);
            var right=UI.Rows(78,-1,40);
            UI.Place(layout,right,2);
            var top=UI.Columns(-1,22,44,40,21,40,39);top.Margin=new Thickness(27,0,18,0);
            top.Background=Brushes.Transparent;
            top.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(e.OriginalSource==top)Drag();};
            UI.Place(right,top);
            var qbox=UI.Columns(41,-1,76);
            var sg=UI.G(UI.Search,17,"#99B1D7");UI.Place(qbox,sg);
            query=new TextBox{VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,BorderThickness=new Thickness(0),Padding=new Thickness(0),Background=Brushes.Transparent,Foreground=UI.B(UI.White),CaretBrush=UI.B(UI.Blue),FontFamily=UI.Han,FontSize=14.5,SelectionBrush=UI.B("#749FFE"),MaxLength=100};
            System.Windows.Automation.AutomationProperties.SetName(query,"搜索应用和游戏");
            prompt=UI.T("搜索应用、游戏或拼音首字母",14,UI.Mute);prompt.IsHitTestVisible=false;
            UI.Place(qbox,UI.Layers(prompt,query),1);
            var key=UI.Tag("Ctrl  K","#A6BADA","#263755");key.HorizontalAlignment=HorizontalAlignment.Right;key.Margin=new Thickness(0,0,12,0);
            closeSearch=UI.IconBtn(UI.Close,"清空搜索",delegate{query.Clear();query.Focus();},30);closeSearch.Visibility=Visibility.Collapsed;
            UI.End(closeSearch);closeSearch.Margin=new Thickness(0,0,6,0);
            UI.Place(qbox,UI.Layers(key,closeSearch),2);
            searchBorder=UI.Box(qbox,"#111F37",12,0,"#344565");searchBorder.Height=42;
            searchBorder.MouseLeftButtonDown+=delegate{query.Focus();};
            query.GotKeyboardFocus+=delegate{searchBorder.BorderBrush=UI.Gradient("#779DF7","#446A9B",13);searchBorder.Background=UI.B("#132645");sg.Foreground=UI.B(UI.Blue);};
            query.LostKeyboardFocus+=delegate{searchBorder.BorderBrush=UI.B("#344565");searchBorder.Background=UI.B("#111F37");sg.Foreground=UI.B("#99B1D7");};
            debounce.Tick+=delegate{RunSearch();};
            query.TextChanged+=delegate{
                bool empty=query.Text.Length==0;
                prompt.Visibility=key.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
                closeSearch.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
                if(!silent)QueueSearch();
            };
            UI.Place(top,searchBorder);
            Button add=null;
            add=UI.IconBtn(UI.Plus,"添加应用或扫描目录",delegate{UI.Open(AddMenu(),add);},36,"#FFFFFF","#35548E");
            UI.Place(top,add,2);
            refresh=UI.IconBtn(UI.Refresh,"立即同步  ·  F5",delegate{if(!hub.Demo)hub.Sync.Run(true);});
            UI.Place(top,refresh,3);
            UI.Place(top,UI.Size(UI.Center(UI.Rule(true,"#3B4B68")),1,21),4);
            UI.Place(top,UI.IconBtn("\uE921","最小化",MinimizeAnimated,34),5);
            UI.Place(top,UI.IconBtn(UI.Close,"收起到系统托盘  ·  Esc",Collapse,34),6);
            content=UI.Col();content.Margin=new Thickness(0,0,10,6);
            scroller=UI.Scroll(content);scroller.Padding=new Thickness(0);
            scroller.Style=(Style)Application.Current.FindResource("MainScrollViewer");
            System.Windows.Automation.AutomationProperties.SetName(scroller,"页面内容");
            body=new DockPanel{Margin=new Thickness(27,0,16,0),LastChildFill=true};
            body.Children.Add(scroller);UI.Place(right,body,0,1);
            var bar=UI.Columns(16,-1,0);
            bar.Margin=new Thickness(28,0,28,3);
            dot=UI.Size(UI.Box(null,UI.Mint,4),7,7);dot.HorizontalAlignment=HorizontalAlignment.Left;dot.VerticalAlignment=VerticalAlignment.Center;
            UI.Place(bar,dot);foot=UI.T("",11.8,UI.Mute);UI.Place(bar,foot,1);
            hotkey=UI.T("",11.8,UI.Mute);UI.Place(bar,hotkey,2);
            UI.Place(right,bar,0,2);
            toastLabel=UI.T("",13.5,UI.White,true);
            toast=UI.Box(toastLabel,"#F12A4369",12,0,"#7094CC");
            toast.Padding=new Thickness(18,11,18,11);toast.Visibility=Visibility.Collapsed;
            toast.VerticalAlignment=VerticalAlignment.Bottom;toast.HorizontalAlignment=HorizontalAlignment.Center;
            toast.Margin=new Thickness(160,0,0,49);toast.Effect=UI.Shadow(13,2,.3);toast.MaxWidth=750;
            toast.IsHitTestVisible=false;stage.Children.Add(toast);
            toastClock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2800)};toastClock.Tick+=delegate{EndToast();};
            clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(15)};
            clock.Tick+=delegate{Time();};
            var shade=UI.Size(UI.Box(null,"#250D152A",22),DesignW+2,DesignH+2);
            shade.Effect=UI.Shadow(26,5,.42);
            shell=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,Child=UI.Layers(shade,frame),Margin=new Thickness(17)};
            Content=shell;
            Fit(true);
            SourceInitialized+=delegate{
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(ScreenMessage);Fit(true);RefreshPreviewDisplay();
            };
            LocationChanged+=delegate{UpdateRate(false);};
            Activated+=delegate{if(hub.Air!=null)hub.Air.Update();};
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(!hub.Ending&&!hub.Demo){e.Cancel=true;Collapse();}};
            trimAfterHide.Tick+=delegate{
                trimAfterHide.Stop();if(IsVisible||ask)return;
                ReleaseRows();ClearIndex();ClearWidgetPreview();content.Children.Clear();preview=null;skyBanner=null;refreshIslandScale=null;rateText=refreshBadge=effectStatus=null;clockText=dateText=searchCount=null;
                Icons.Retain(hub.Pins,true);
            };
            IsVisibleChanged+=delegate{
                if(IsVisible){trimAfterHide.Stop();clock.Start();Time();ShowStatus(hub.Sync!=null&&hub.Sync.Busy);}
                else{CloseCityPicker();clock.Stop();toastClock.Stop();debounce.Stop();toastVersion++;toast.Visibility=Visibility.Collapsed;if(!hub.Ending)trimAfterHide.Start();Motion.Rotate((FrameworkElement)refresh.Content,false);}
            };
            StateChanged+=delegate{
                if(WindowState==WindowState.Minimized){CloseCityPicker();clock.Stop();Motion.Rotate((FrameworkElement)refresh.Content,false);}
                else if(IsVisible){clock.Start();Time();ShowStatus(hub.Sync!=null&&hub.Sync.Busy);}
            };
            Closed+=delegate{Motion.ResetTransition(shell);Motion.ResetTransition(content);trimAfterHide.Stop();debounce.Stop();appearanceTimer.Stop();fxSave.Stop();ReleaseRows();};
            AllowDrop=true;
            DragOver+=delegate(object s,DragEventArgs a){a.Effects=a.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;a.Handled=true;};
            Drop+=delegate(object s,DragEventArgs a){
                if(a.Data.GetDataPresent(DataFormats.FileDrop)){
                    string[] paths=(string[])a.Data.GetData(DataFormats.FileDrop);
                    if(paths!=null)hub.AddPaths(paths,page=="游戏库");
                }
                a.Handled=true;
            };
            PreviewKeyDown+=KeyPress;
        }
        readonly StackPanel sidebarFoot;
        static FrameworkElement BrandHeader(){
            // Optical spacing and matching stroke weights for 星、屿、桌、面.
            // Inline geometry keeps the mark independent of installed CJK fonts.
            var forms=new[]{
                "M5,2.6 H19 V10 H5 Z M5,6.3 H19 M6.3,12 Q5.1,14.9 2.9,16.5 M5.5,14.1 H20 M5.8,17.8 H18.7 M2.1,21.6 H21.9 M12,11.6 V21.6",
                "M5.4,3.4 V18 M2,8.1 V18.8 L8.8,17.4 M8.8,8.1 V19.5 M13.6,2.2 L12.2,10.3 H21.2 Q21.1,16.7 20.2,20 Q19.7,22.4 15.8,21.5 M13.2,5.1 H21.4 M11.2,15.6 L17.7,15.2",
                "M12,1.7 V6.6 M12,3.3 H20.1 M4.6,6.6 H19.4 V13.3 H4.6 Z M4.6,9.95 H19.4 M2,16.5 H22 M12,13.3 V22.4 M10.1,16.6 Q7.3,19.9 2.5,21.5 M13.9,16.6 Q16.8,20 21.5,21.5",
                "M2,2.8 H22 M12.6,2.8 L10.7,7.1 M3.1,7.1 H20.9 V21.3 H3.1 Z M8.3,7.1 V21.3 M15.7,7.1 V21.3 M8.3,11.8 H15.7 M8.3,16.55 H15.7"
            };
            var word=new Canvas{Width=108,Height=24,UseLayoutRounding=false,SnapsToDevicePixels=false};
            for(int i=0;i<forms.Length;i++){
                var data=Geometry.Parse(forms[i]);data.Freeze();
                var glyph=new System.Windows.Shapes.Path{Data=data,Stroke=UI.B("#FDFBFC"),StrokeThickness=1.78,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
                Canvas.SetLeft(glyph,i*28);word.Children.Add(glyph);
            }
            var title=new Viewbox{Child=word,Width=101,Height=22.5,Name="BrandWordmark"};
            var sub=new UniformGrid{Columns=11,Rows=1,Width=103,Height=14};
            foreach(char letter in "XINGYU DESK"){
                var part=UI.Num(letter.ToString(),9.4,UI.Soft,true);
                part.TextTrimming=TextTrimming.None;part.TextAlignment=TextAlignment.Center;
                sub.Children.Add(part);
            }
            var lockup=UI.Col(title,UI.Margin(sub,0,1));
            var mark=UI.Row(Icons.Image(Icons.Logo,39),UI.Margin(lockup,11));
            mark.HorizontalAlignment=HorizontalAlignment.Center;
            var header=UI.Box(mark,null,0);header.Name="BrandHeader";
            System.Windows.Automation.AutomationProperties.SetName(header,Files.Brand);
            return header;
        }
        void Drag(){
            if(Mouse.LeftButton==MouseButtonState.Pressed)try{DragMove();}catch{}
        }
        void AllowDrag(FrameworkElement item){item.MouseLeftButtonDown+=delegate{Drag();};}
        IntPtr ScreenMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x02E0||msg==0x7E)Dispatcher.BeginInvoke(new Action(FitScreen));
            return IntPtr.Zero;
        }
        public void FitScreen(){Fit(false);}
        void Fit(bool center) {
            IntPtr handle=new WindowInteropHelper(this).Handle;
            bool move=center||!IsVisible||!Displays.OnScreen(handle);
            var screen=move?Displays.ScreenFor(P.Display,true):System.Windows.Forms.Screen.FromHandle(handle);
            double dpi=hub.Demo?1:Displays.Scale(screen);
            var work=screen.WorkingArea;
            double scale=hub.Demo?1:Math.Min(1,Math.Min((work.Width/dpi-36)/(DesignW+2),(work.Height/dpi-40)/(DesignH+2)));
            scale=Math.Max(.25,scale);
            Width=(DesignW+2)*scale+34;Height=(DesignH+2)*scale+34;
            if(!hub.Demo&&move)Displays.Position(this,Displays.Place(work,Width,Height,dpi,0,true),dpi);
        }
        int closings,toastVersion;
        public bool ClosingNow {get;private set;}
        public void Collapse(){AnimateClose(false);}
        public void MinimizeAnimated(){AnimateClose(true);}
        void AnimateClose(bool minimize){
            if(hub.Ending||ClosingNow||!IsVisible)return;
            UI.CloseActiveMenu();DockPopup.CloseFor(this);
            if(!Motion.Enabled||WindowState==WindowState.Minimized){
                if(minimize)WindowState=WindowState.Minimized;else Hide();
                ResetWindow();return;
            }
            int token=++closings;ClosingNow=true;shell.IsHitTestVisible=false;
            Motion.WindowOut(shell,delegate{
                if(token!=closings||!ClosingNow)return;
                ClosingNow=false;
                if(minimize)WindowState=WindowState.Minimized;else Hide();
                ResetWindow();
            });
        }
        public void AnimateShutdown(Action finish){
            ResetWindow();
            if(!IsVisible||WindowState==WindowState.Minimized||!Motion.Enabled){finish();return;}
            ClosingNow=true;shell.IsHitTestVisible=false;
            Motion.WindowOut(shell,finish);
        }
        void ResetWindow(){
            closings++;ClosingNow=false;
            Motion.ResetTransition(shell);shell.IsHitTestVisible=true;
        }
        void EndToast(){
            toastClock.Stop();
            if(!Motion.Enabled){toast.Visibility=Visibility.Collapsed;return;}
            int token=toastVersion;
            var exit=Motion.Tween(toast.Opacity,0,150);
            exit.FillBehavior=FillBehavior.HoldEnd;
            exit.Completed+=delegate{if(token==toastVersion)toast.Visibility=Visibility.Collapsed;};
            toast.BeginAnimation(UIElement.OpacityProperty,exit);
        }
        public void Open(string key){
            bool entering=!IsVisible||ClosingNow||WindowState==WindowState.Minimized;
            if(entering)ResetWindow();
            if(!ask){Fit(false);Navigate(key);}
            if(!IsVisible){Show();Fit(true);}
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            if(entering)Motion.WindowIn(shell);
            Activate();Focus();
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
                if(IsVisible&&!ask&&!ClosingNow){query.Focus();Keyboard.Focus(query);}
            }));
        }
        public void Navigate(string key){
            if(key=="桌面组件"&&page!=key)widgetFromSettings=page=="设置"&&!Finding;
            if(key=="灵动岛"){settingsTab=3;key="设置";}
            silent=true;query.Text="";silent=false;
            if(key=="游戏库")gameFilter="全部";
            if(key=="安装清单")packFilter="全部";
            pageDirection=String.CompareOrdinal(key,page)<0?-1:1;page=key;Rebuild(false);
        }
        int pageDirection=1;
        bool Finding {get{return !String.IsNullOrWhiteSpace(query.Text);}}
        public void Rebuild(bool keep) {
            double old=keep?scroller.VerticalOffset:0;
            transition=!keep&&!Finding&&!hub.Demo&&Motion.Enabled;
            Motion.ResetTransition(content);
            content.Opacity=1;
            clockText=null;dateText=null;preview=null;skyBanner=null;refreshIslandScale=null;rateText=refreshBadge=effectStatus=null;
            debounce.Stop();scroller.IsHitTestVisible=true;
            ReleaseRows();resultsOpen=false;searchCount=null;
            ClearWidgetPreview();
            BuildSide();content.Children.Clear();
            try{
                if(Finding&&page!="安装清单")SearchItems();
                else if(page=="首页")Home();
                else if(page=="游戏库")Games();
                else if(page=="安装清单")Packages();
                else if(page=="应用详情")DetailsView();
                else if(page=="设置")Settings();
                else if(page=="特效中心")Effects();
                else if(page=="桌面组件")WidgetCenter();
                else if(page=="扫描目录")Directories();
                else if(page=="分类管理")EditGroups();
                else if(page=="启动栏")Pins();
                else Browse(page);
            }catch(Exception ex){
                if(hub.Demo)throw;
                Files.Log("视图 "+page,ex);content.Children.Clear();Empty("暂时无法显示此页","按 F5 重新同步，或返回首页。",UI.Refresh);
            }
            if(transition)Motion.PageIn(content,pageDirection);
            scroller.ScrollToVerticalOffset(old);ShowStatus(!hub.Demo&&hub.Sync!=null&&hub.Sync.Busy);
            prompt.Text=page=="安装清单"?"搜索已安装的软件、版本或发布者":"搜索应用、游戏或拼音首字母";
            Time();
        }
        public void ShowStatus(bool busy){
            var all=hub.Visible;int games=all.Count(e=>e.Game(P));
            string count=(all.Count-games)+" 个应用  ·  "+games+" 款游戏";
            string stamp=hub.Data.Scanned.Year>2000?hub.Data.Scanned.ToString("HH:mm"):"";
            bool warning=hub.Data.Issues.Count>0||hub.LastWarning!="";
            foot.Text=busy?"正在同步本机应用…":(hub.LastWarning!=""?hub.LastWarning:!P.AutoSync?"手动同步":warning?"有 "+hub.Data.Issues.Count+" 个位置待检查":stamp+"  已同步")+"     "+count;
            ((Border)dot).Background=UI.B(busy?UI.Blue:warning?UI.Yellow:P.AutoSync?UI.Mint:UI.Mute);
            foot.ToolTip=warning?String.Join("\n",new[]{hub.LastWarning}.Concat(hub.Data.Issues).Where(x=>x!="")):"开始菜单、桌面、安装记录、商店与游戏目录";
            hotkey.Text=hub.Hotkey!=""?hub.Hotkey+"   唤起应用库":"右键应用可管理分类与启动栏";
            refresh.IsEnabled=!busy;
            Motion.Rotate((FrameworkElement)refresh.Content,busy&&IsVisible&&WindowState!=WindowState.Minimized);
        }
        public void Toast(string msg){
            toastVersion++;toast.BeginAnimation(UIElement.OpacityProperty,null);
            toast.Opacity=1;toastLabel.Text=msg;toast.Visibility=Visibility.Visible;
            Motion.Entrance(toast,11,0,230,.975);toastClock.Stop();toastClock.Start();
        }
        void Time(){
            var now=DateTime.Now;
            if(widgetPreview!=null&&IsVisible)selectedWidget.Tick(now);
            if(clockText!=null)clockText.Text=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            if(dateText!=null)dateText.Text=now.ToString("M 月 d 日    dddd",CultureInfo.GetCultureInfo("zh-CN"));
        }
        ContextMenu AddMenu(){
            var m=new ContextMenu();
            m.Items.Add(UI.Item("添加应用或游戏",UI.Plus,hub.ChooseFile));
            m.Items.Add(UI.Item("添加游戏目录",UI.Game,delegate{hub.ChooseFolder(true);}));
            m.Items.Add(UI.Item("添加软件目录",UI.AddFolder,delegate{hub.ChooseFolder(false);}));
            UI.Split(m);m.Items.Add(UI.Item("新建分类",UI.Folder,delegate{hub.AskGroup(null);}));
            return m;
        }
        Button NavButton(string label,string code,int count,string color){
            bool active=page==label&&(page=="安装清单"||!Finding);
            if(label=="设置"&&new[]{"扫描目录","分类管理","已隐藏","启动栏"}.Contains(page)&&!Finding)active=true;
            var row=UI.Columns(25,-1,0);
            bool silk=P.Theme==0;
            UI.Place(row,UI.Glyph(code,16,silk?(active?"#FFF6E8":"#EDC3C5"):active?UI.Blue:color));
            var name=UI.T(label,14,silk?(active?"#FFF9F0":"#FDE8E0"):active?UI.White:UI.Pale,active);name.Margin=new Thickness(7,0,3,0);
            UI.Place(row,name,1);
            if(count>=0){
                var number=UI.Num(count.ToString(),12,silk?(active?"#FFF3E4":"#EEC6C8"):active?UI.Blue:UI.Mute,active);
                number.TextAlignment=TextAlignment.Right;number.MinWidth=22;number.TextTrimming=TextTrimming.None;
                var badge=UI.Box(number,active?(silk?"#35FFFFFF":"#454EA9FF"):null,7);badge.Padding=new Thickness(5,2,5,2);
                badge.VerticalAlignment=VerticalAlignment.Center;UI.Place(row,badge,2);
            }
            var btn=UI.Btn(row,()=>Navigate(label),count>=0?label+"  ·  "+count+" 项":label);
            btn.Padding=new Thickness(7,0,6,0);btn.Height=31;btn.Margin=new Thickness(0,0,0,1);
            if(active){
                btn.Background=silk?(Brush)UI.Paint(UI.Parse("#38FFFFFF")):UI.IsLightPalette?UI.Gradient("#253460","#243553",5):UI.Gradient("#365B9B","#253460",6);
                btn.BorderBrush=silk?UI.Paint(UI.Parse("#79F7D2CA")):UI.B("#4A679F");
                var rail=UI.Size(UI.Box(null,silk?"#FFE3CF":UI.Blue,2),3,16);
                rail.HorizontalAlignment=HorizontalAlignment.Left;
                rail.Margin=new Thickness(-5,0,0,0);
                btn.Content=null;btn.Content=UI.Layers(row,rail);
                if(transition)Motion.Entrance(rail,3,0,230,.68);
            }
            return btn;
        }
        void BuildSide(){
            var all=hub.Visible;
            primaryNav.Children.Clear();
            navigation.Children.Clear();
            primaryNav.Children.Add(NavButton("首页",UI.Home,-1,UI.Soft));
            primaryNav.Children.Add(WidgetNavigation());
            primaryNav.Children.Add(NavButton("全部应用",UI.Apps,all.Count(x=>!x.Game(P)),UI.Soft));
            primaryNav.Children.Add(NavButton("游戏库",UI.Game,all.Count(x=>x.Game(P)),UI.Soft));
            primaryNav.Children.Add(NavButton("我的收藏",UI.Star,all.Count(x=>P.Stars.Contains(x.Id)),UI.Soft));
            primaryNav.Children.Add(NavButton("最近打开",UI.Clock,-1,UI.Soft));
            primaryNav.Children.Add(UI.Margin(UI.Rule(false,"#253752"),7,4,7,2));
            var label=UI.Columns(-1,28);UI.Place(label,UI.Margin(UI.T("应用分类",12,P.Theme==0?"#F0C6C5":UI.Mute,true),12));UI.Place(label,UI.IconBtn(UI.Plus,"新建分类",delegate{hub.AskGroup(null);},26,P.Theme==0?"#F0C6C5":UI.Mute),1);
            primaryNav.Children.Add(UI.Margin(label,0,1,3,2));
            foreach(string c in hub.Cats){
                int n=all.Count(x=>x.Group(P)==c);
                if(n>0||P.Categories.Contains(c))navigation.Children.Add(NavButton(c,UI.Symbol(c),n,UI.ColorFor(c)));
            }
            sidebarFoot.Children.Clear();sidebarFoot.Children.Add(UI.Rule(false,"#273750",3));
            sidebarFoot.Children.Add(NavButton("特效中心","\uE790",-1,UI.Blue));
            sidebarFoot.Children.Add(NavButton("安装清单",UI.List,-1,UI.Soft));
            sidebarFoot.Children.Add(NavButton("设置",UI.Settings,-1,UI.Soft));
        }

        void KeyPress(object sender,KeyEventArgs e) {
            if(ask)return;
            if(hub.DockGesture!=null&&e.Key==Key.Escape){e.Handled=true;hub.DockGesture.Cancel();return;}
            if(!Finding&&(page=="首页"||page=="启动栏"&&pinsTab==2)&&
                (!(Keyboard.FocusedElement is TextBox)||query.IsKeyboardFocused&&query.Text==""&&!query.CanUndo&&!query.CanRedo)&&
                Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)){
                e.Handled=true;if(!e.IsRepeat)hub.RestoreDock(e.Key==Key.Y);return;
            }
            if(e.Key==Key.Escape&&!Finding&&page=="启动栏"&&pinsTab==2&&selectedDockFolder!=null){
                e.Handled=true;EnterDockFolder(null);return;
            }
            if(e.Key==Key.Escape){if(query.Text!=""){query.Clear();query.Focus();}else Collapse();e.Handled=true;return;}
            if(e.Key==Key.F5){if(!hub.Demo)hub.Sync.Run(true);e.Handled=true;return;}
            if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){query.Focus();query.SelectAll();e.Handled=true;return;}
            if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){query.Focus();query.SelectAll();e.Handled=true;return;}
            if(e.Key==Key.Back&&Keyboard.Modifiers==ModifierKeys.Alt){Navigate("首页");e.Handled=true;return;}
            if(!query.IsKeyboardFocusWithin)return;
            if(e.Key==Key.Enter||e.Key==Key.Up||e.Key==Key.Down)FlushSearch();
            if(current.Count==0)return;
            if(e.Key==Key.Enter){int i=Math.Max(0,highlighted);if(i<current.Count){if(page=="已隐藏"&&!Finding){P.Hidden.Remove(current[i].Id);hub.Changed("已恢复显示");}else hub.Launch(current[i]);}e.Handled=true;return;}
            if(e.Key==Key.Down||e.Key==Key.Up||((e.Key==Key.Left||e.Key==Key.Right)&&highlighted>=0)) {
                int next=highlighted<0?0:highlighted+(e.Key==Key.Down?columns:e.Key==Key.Up?-columns:e.Key==Key.Left?-1:1);
                SelectResult(Math.Max(0,Math.Min(next,current.Count-1)));e.Handled=true;
            }
        }
        public void Ask(string title,string subtitle,string initial,Action<string> save,int maxLength=50,Func<string,string> validate=null){
            if(ask)return;
            ask=true;modal=UI.Layers();modal.Background=UI.B("#B6050C1D");
            var box=new TextBox{Name="PromptInput",Text=initial,MaxLength=maxLength,FontSize=15,Foreground=UI.B(UI.White),Background=UI.B("#0C1A32"),BorderThickness=new Thickness(0),Padding=new Thickness(4,6,4,6),CaretBrush=UI.B(UI.Blue)};
            Action cancel=delegate{stage.Children.Remove(modal);modal=null;ask=false;query.Focus();};
            var hint=UI.T(subtitle,13,UI.Soft);
            Action commit=delegate{
                string value=box.Text.Trim();
                string error=validate==null?"":validate(value);
                if(!String.IsNullOrEmpty(error)){
                    hint.Text=error;hint.Foreground=UI.B(UI.IsLightPalette?UI.Blue:UI.Yellow);
                    box.Focus();box.SelectAll();return;
                }
                cancel();save(value);
            };
            var submit=UI.LabelBtn(UI.Check,"保存",commit,true);submit.Name="PromptSave";
            var buttons=UI.End(UI.Row(UI.LabelBtn(null,"取消",cancel),UI.Margin(submit,9)));
            var input=UI.Box(box,"#0C1A32",9,5,"#587ABA");
            var dialog=UI.Col(UI.T(title,19,UI.White,true),UI.Margin(hint,0,8,0,17),input,UI.Margin(buttons,0,18));
            var surface=UI.Box(dialog,"#1A2943",18,24,"#516588");surface.Width=420;surface.Effect=UI.Shadow();
            modal.Children.Add(UI.Center(surface));stage.Children.Add(modal);
            Motion.PageIn(surface);
            KeyboardNavigation.SetTabNavigation(modal,KeyboardNavigationMode.Cycle);
            modal.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;cancel();}
                else if(e.Key==Key.Enter&&box.IsKeyboardFocused){e.Handled=true;commit();}
            };
            box.Focus();Keyboard.Focus(box);box.SelectAll();
        }
        Button SmallLink(string s,Action a,string sym=UI.Arrow){
            var row=UI.Center(UI.Row(UI.T(s,12.5,UI.Blue),UI.Margin(UI.G(sym,11,UI.Blue),6)));
            var b=UI.Btn(row,a);b.Padding=new Thickness(7,0,6,0);b.Height=28;return b;
        }
        void Section(string title,UIElement aside=null,int top=18,int bottom=9,string count=null){
            var row=UI.Columns(-1,0);
            var label=UI.Row(UI.T(title,16.5,UI.White,true));
            if(count!=null)label.Children.Add(UI.Margin(UI.Num(count,14,UI.Mute),9,2));
            UI.Place(row,label);if(aside!=null)UI.Place(row,aside,1);
            row.MinHeight=28;content.Children.Add(UI.Margin(row,1,top,0,bottom));
        }
        TextBlock TitleLine(string title,string subtitle,UIElement aside=null) {
            var row=UI.Columns(-1,0);
            var left=UI.Col(UI.T(title,24.5,UI.White,true));
            var caption=UI.T(subtitle,13,UI.Soft);
            if(subtitle!="")left.Children.Add(UI.Margin(caption,0,6));
            UI.Place(row,left);if(aside!=null)UI.Place(row,aside,1);
            content.Children.Add(UI.Margin(row,1,4,0,20));
            return caption;
        }
        void Empty(string title,string text,string sym,FrameworkElement button=null) {
            var b=UI.Center(UI.Box(UI.Glyph(sym,24,UI.Blue),"#273C5E",17,18));
            var col=UI.Col(b,UI.Margin(UI.Center(UI.T(title,17,UI.White,true)),0,16,0,8),UI.Center(UI.T(text,13.5,UI.Soft)));
            if(button!=null)col.Children.Add(UI.Margin(UI.Center(button),0,20));
            content.Children.Add(UI.Margin(UI.Center(col),0,75));
        }
        SkyLife skyBanner;
        void Home(){
            var all=hub.Visible;
            int games=all.Count(x=>x.Game(P));
            var banner=UI.Layers(skyBanner=new SkyLife());banner.Height=151;
            UpdateRate();
            
            clockText=UI.Num("",45,"#FAFCFF",true);clockText.LineHeight=54;clockText.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            dateText=UI.T("",13.5,"#E0EDFF");
            var date=UI.Col(clockText,UI.Margin(dateText,3,5));
            date.VerticalAlignment=VerticalAlignment.Center;date.Margin=new Thickness(28,-6,0,0);
            var bannerGrid=UI.Columns(205,1,-1);
            UI.Place(bannerGrid,date);
            UI.Place(bannerGrid,UI.Size(UI.Center(UI.Rule(true,"#4CAEC9FF")),1,58),1);
            var count=UI.Row(
                UI.Margin(Counter((all.Count-games).ToString(),"应用","全部应用"),18),
                UI.Margin(Counter(games.ToString(),"游戏","游戏库"),8));
            UI.Place(bannerGrid,count,2);banner.Children.Add(bannerGrid);content.Children.Add(banner);
            var pins=hub.DockSlots;
            Section("启动栏",SmallLink("管理",()=>hub.ManagePins()),18,6);
            if(pins.Count==0){
                var add=UI.LabelBtn(UI.Plus,"固定常用应用",()=>hub.PickDockApps(null,false));content.Children.Add(UI.Margin(UI.Center(add),0,5,0,10));
            }else{
                var grid=new UniformGrid{Columns=8};
                var drag=new DockDrag(hub);
                foreach(var e in pins){
                    var card=PinCard(e,drag);card.Name="HomePin"+grid.Children.Count;if(transition&&Motion.Full)Motion.Entrance(card,10,grid.Children.Count*18,234);
                    grid.Children.Add(card);
                }
                content.Children.Add(grid);
            }
            Section("快速访问",SmallLink("打开桌面文件夹",()=>hub.Quick("桌面文件"),UI.External),15,9);
            var quick=new UniformGrid{Columns=4,Margin=new Thickness(-5,0,-5,0)};
            string[] names={"此电脑","下载","文档","回收站"};
            string[] glyphs={UI.Desktop,"\uE896","\uE8A5",UI.Delete};
            string[] colors={"#83C6FF","#6FDCCC","#B8ABFF","#FFA6B8"};
            for(int i=0;i<names.Length;i++){
                string label=names[i],color=colors[i];
                var icon=UI.Size(UI.Box(UI.Glyph(glyphs[i],19,color),"#1D"+color.Substring(1),11),40,40);
                var inside=UI.Columns(44,-1,16);UI.Place(inside,icon);
                UI.Place(inside,UI.Margin(UI.T(label,14,UI.Ink,true),9),1);UI.Place(inside,UI.G(UI.Arrow,12,UI.Mute),2);
                var b=UI.Btn(inside,()=>hub.Quick(label),label,"#192A45");b.BorderBrush=UI.B("#2B3E5E");b.Padding=new Thickness(13,0,13,0);b.Height=68;
                Motion.Card(b);UI.Animate(b,icon,1.09);
                b.Background=P.Theme==5?UI.MacaronCard(i):UI.Gradient("#1D304F","#16243D",36);
                if(transition&&Motion.Full)Motion.Entrance(b,8,68+quick.Children.Count*19,238);
                quick.Children.Add(UI.Margin(b,5,0,5));
            }
            content.Children.Add(quick);
            var recent=all.Where(x=>x.Last(P)>0).OrderByDescending(x=>x.Last(P)).ToList();
            bool noHistory=recent.Count==0;
            var rows=noHistory?all.Where(x=>!x.Game(P)&&!x.Pinned(P)&&x.Category!=Groups.System&&x.Category!=Groups.Device).OrderByDescending(x=>P.AddedAt(x)).Take(8).ToList():recent.Take(8).ToList();
            Section(noHistory?"近期收录":"最近打开",SmallLink(noHistory?"全部应用":"更多",()=>Navigate(noHistory?"全部应用":"最近打开")),18,5);
            Cards(rows,4,false);
        }
        Button Counter(string value,string label,string nav){
            var val=UI.Center(UI.Num(value,29,"#F1F8FF",true));
            var info=UI.Center(UI.T(label,12,"#DBE9FF"));
            var group=UI.Col(val,UI.Margin(info,0,2));group.VerticalAlignment=VerticalAlignment.Center;
            return UI.Size(UI.Btn(group,()=>Navigate(nav),"查看"+label),64,80);
        }
        Button PinCard(DockSlot e,DockDrag drag) {
            var app=UI.Center(DockPopup.Icon(e,40));
            var text=UI.T(e.Title(P),12.5,UI.Ink);text.TextAlignment=TextAlignment.Center;
            var col=UI.Col(app,UI.Margin(text,2,9,2));
            var marker=DockDrag.Marker();Button b=null;
            b=UI.Btn(UI.Layers(col,marker),()=>hub.OpenSlot(e,b,false),e.Description(P)+"  ·  拖动排序，中心停留"+(e.Grouped?"合并文件夹":"建组")+"，右键管理");b.Height=87;
            b.VerticalContentAlignment=VerticalAlignment.Stretch;
            col.VerticalAlignment=VerticalAlignment.Center;
            drag.Attach(e,b,b,marker);
            Motion.Card(b);UI.Animate(b,app,1.13);UI.Context(b,()=>hub.SlotMenu(e));
            return b;
        }
        void Browse(string mode) {
            var all=hub.Visible;IEnumerable<Entry> matches;
            bool group=mode=="全部应用"&&P.Sort=="分类";
            if(mode=="我的收藏")matches=all.Where(e=>P.Stars.Contains(e.Id)).OrderBy(e=>P.Stars.IndexOf(e.Id));
            else if(mode=="最近打开")matches=all.Where(e=>e.Last(P)>0).OrderByDescending(e=>e.Last(P));
            else if(mode=="已隐藏")matches=hub.Data.Entries.Where(e=>!e.Visible(P));
            else if(mode=="全部应用")matches=all.Where(e=>!e.Game(P));
            else matches=all.Where(e=>e.Group(P)==mode);
            if(mode!="最近打开"&&mode!="我的收藏"&&P.Sort=="收录时间")matches=matches.OrderByDescending(e=>P.AddedAt(e));
            var list=matches.ToList();
            FrameworkElement actions=null;
            if(mode=="全部应用"){
                Button order=null;
                order=UI.LabelBtn(UI.Sort,"按"+P.Sort,delegate{
                    var m=new ContextMenu();
                    foreach(var name in new[]{"分类","名称","收录时间"}){
                        string item=name;m.Items.Add(UI.Item("按"+item,P.Sort==item?UI.Check:null,delegate{P.Sort=item;hub.Save();Rebuild(false);}));
                    }
                    UI.Open(m,order);
                });
                actions=order;
            }else if(mode=="最近打开"&&list.Count>0)actions=SmallLink("清空最近记录",delegate{P.Recent.Clear();hub.Changed("已清空本机记录");},UI.Delete);
            else if(mode=="已隐藏")actions=SmallLink("返回设置",()=>Navigate("设置"),UI.Back);
            string sub=mode=="已隐藏"?"单击入口恢复显示，原程序仍在电脑上":mode=="最近打开"?"仅记录你从星屿桌面打开的项目":mode=="我的收藏"?"右键应用或游戏即可添加到收藏":list.Count+" 个应用    ·    单击打开，右键管理";
            TitleLine(mode,sub,actions);
            if(list.Count==0) {
                string title=mode=="我的收藏"?"还没有收藏":mode=="最近打开"?"暂无最近记录":mode=="已隐藏"?"没有隐藏的项目":"这个分类暂时为空";
                Empty(title,"在应用或游戏上点右键，可调整收藏和分类。",mode=="我的收藏"?UI.Star:UI.Folder,
                    UI.LabelBtn(UI.Apps,"查看全部应用",()=>Navigate("全部应用")));
                return;
            }
            if(group){
                bool first=true;
                foreach(var cat in hub.Cats){
                    var subset=list.Where(x=>x.Group(P)==cat).ToList();if(subset.Count==0)continue;
                    Section(cat,null,first?0:14,4,subset.Count.ToString());Cards(subset,4,false);first=false;
                }
            }else Cards(list,4,false);
        }

        Button MakeCard(Entry e,int index,bool game) {
                var entry=e;
                bool starred=P.Stars.Contains(e.Id);
                var icon=UI.Center(UI.AppIcon(e,game?43:34));
                var row=UI.Columns(game?50:39,-1,game?23:0);
                UI.Place(row,icon);
                string name=e.Title(P);
                
                string group=e.Group(P);
                string label=game?SourceFor(e)+(e.Folder.Length>1&&e.Folder[1]==':'?"   ·   "+e.Folder.Substring(0,1).ToUpperInvariant()+" 盘":""):page=="最近打开"&&!Finding?Ago(e.Last(P)):group;
                var title=UI.T(name,game?14.5:13.3,UI.White,true);
                var desc=UI.T(label,11.5,game?UI.Blue:UI.Soft);
                var text=UI.Col(title,UI.Margin(desc,0,game?6:4));text.VerticalAlignment=VerticalAlignment.Center;
                UI.Place(row,UI.Margin(text,game?12:9,0,2),1);
                if(game)UI.Place(row,UI.G(starred?UI.StarFull:UI.Launch,14,starred?UI.Yellow:"#829BD1"),2);
                else if(starred)UI.Place(row,UI.G(UI.StarFull,13,UI.Yellow),2);
                string hint=e.Title(P)+"\n"+(e.Platform!=""?e.Platform:e.Source)+"  ·  "+group+(e.Exe!=""?"\n"+e.Exe:"");
                bool recover=page=="已隐藏"&&!Finding;
                var b=UI.Btn(row,delegate{
                    if(recover){P.Hidden.Remove(entry.Id);hub.Changed("已恢复 "+entry.Title(P));}
                    else hub.Launch(entry);
                },recover?"单击恢复  "+name:hint,game?"#1B2C4C":"#192942");
                b.Padding=new Thickness(game?14:11,0,game?12:10,0);b.BorderBrush=UI.B(game?"#354C75":"#2A3B57");
                b.Height=game?80:67;
                b.Background=UI.Gradient(game?GameShade(SourceFor(e)):"#1A2B47",game?"#162441":"#15233D",27);
                Motion.Card(b);UI.Animate(b,icon,1.11);
                if(transition&&Motion.Full&&index<20){
                    int offset=page=="首页"?126:16;
                    Motion.Entrance(b,10,offset+Math.Min(index,15)*13,250,.984);
                }
                UI.Context(b,()=>hub.AppMenu(entry));
                return b;
        }
        string GameShade(string platform){
            switch(platform){
                case "Steam":return "#234165";
                case "WeGame":return "#403451";
                case "GOG":return "#392C60";
                case "Epic":return "#303854";
                case "商店":case "Xbox":return "#16464B";
                default:return "#2B3260";
            }
        }
        string Ago(long ticks) {
            if(ticks<=0)return "";
            DateTime d=new DateTime(ticks);var span=DateTime.Now-d;
            if(span.TotalMinutes<1)return "刚刚";
            if(span.TotalMinutes<60)return ((int)span.TotalMinutes)+" 分钟前";
            if(d.Date==DateTime.Today)return "今天 "+d.ToString("HH:mm");
            if(d.Date==DateTime.Today.AddDays(-1))return "昨天 "+d.ToString("HH:mm");
            return d.ToString("M 月 d 日  HH:mm");
        }
        string SourceFor(Entry e) {return e.Platform!=""?e.Platform:"本地";}
        Button Filter(string name,bool selected,Action action){
            var b=UI.Btn(UI.Center(UI.T(name,12.5,selected?UI.White:UI.Soft,selected)),action,null,selected?"#34548C":"#1B2C47");
            b.Padding=new Thickness(14,0,14,0);b.Height=32;b.Margin=new Thickness(0,0,8,5);
            if(selected){b.BorderBrush=UI.B("#7091CE");b.Background=UI.Gradient("#3862A3","#374E89",6);}
            return b;
        }
        void Games() {
            var games=hub.Visible.Where(x=>x.Game(P)).OrderByDescending(x=>x.Last(P)).ToList();
            var platforms=new[]{"Steam","WeGame","Epic","GOG","Xbox","商店","本地"}.Where(z=>games.Any(x=>SourceFor(x)==z)).ToList();
            if(!platforms.Contains(gameFilter))gameFilter="全部";
            var text=UI.Col(UI.T("游戏库",27,"#FAFCFF",true),UI.Margin(UI.T(games.Count+" 款游戏   ·   "+platforms.Count+" 个来源",13.5,"#DFE6FF"),1,8));
            text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new Thickness(26,0,0,0);
            var surface=UI.Layers(skyBanner=new SkyLife(true),text);surface.Height=119;
            UpdateRate();
            var action=UI.LabelBtn(UI.AddFolder,"添加游戏目录",()=>hub.ChooseFolder(true));
            action.Background=UI.B("#D82C3362");action.BorderBrush=UI.B("#807C8CC5");
            action.Margin=new Thickness(0,0,17,13);action.HorizontalAlignment=HorizontalAlignment.Right;action.VerticalAlignment=VerticalAlignment.Bottom;
            if(UI.Illustrated(P.Theme)){
                action.Margin=new Thickness(224,0,0,0);action.HorizontalAlignment=HorizontalAlignment.Left;
                action.VerticalAlignment=VerticalAlignment.Center;
            }
            surface.Children.Add(action);content.Children.Add(surface);
            var filters=new WrapPanel{Margin=new Thickness(0,16,0,6)};
            foreach(string item in new[]{"全部"}.Concat(platforms)){
                string value=item;
                int count=item=="全部"?games.Count:games.Count(x=>SourceFor(x)==item);
                filters.Children.Add(Filter(item+"  "+count,item==gameFilter,delegate{gameFilter=value;Rebuild(false);}));
            }
            content.Children.Add(filters);
            if(games.Count==0){
                Empty("还没有找到已安装的游戏","可添加游戏目录，或将本机游戏拖到这里。",UI.Game,UI.LabelBtn(UI.AddFolder,"添加游戏目录",()=>hub.ChooseFolder(true)));
            }else Cards(games.Where(e=>gameFilter=="全部"||SourceFor(e)==gameFilter),3,true);
        }
        void Packages() {
            searchCount=TitleLine("安装清单"," ",UI.LabelBtn(UI.External,"Windows 设置",()=>hub.Quick("已安装的应用")));
            var filters=new WrapPanel{Margin=new Thickness(0,0,0,12)};
            foreach(var k in new[]{"全部","桌面软件","商店应用","Steam","系统组件"}){
                string kind=k;filters.Children.Add(Filter(kind,packFilter==kind,delegate{packFilter=kind;Rebuild(false);}));
            }
            content.Children.Add(filters);
            PackageRows();
        }
        void PackageRows(){
            string q=TextKey.Clean(query.Text);
            var source=hub.Data.Installed.Where(x=>(!Finding||IndexFor(x).Contains(q))&&(packFilter=="全部"||packFilter==x.Kind)).ToList();
            searchCount.Text=source.Count+" 项    ·    单击名称查看详情与卸载选项";
            if(source.Count==0){Empty("没有匹配的安装记录","可以尝试清空筛选或重新同步。",UI.List);return;}
            var panel=UI.Col();
            var header=UI.Columns(-1,120,192,90,32);
            UI.Place(header,UI.T("名称",12,UI.Mute,true));UI.Place(header,UI.T("版本",12,UI.Mute,true),1);
            UI.Place(header,UI.T("发布者",12,UI.Mute,true),2);UI.Place(header,UI.T("来源",12,UI.Mute,true),3);
            panel.Children.Add(UI.Margin(header,15,13,15,12));
            var rows=new ViewportRows(scroller,content,source.Count,47,delegate(int nrow){
                var pkg=source[nrow];var p=pkg;
                var row=UI.Columns(-1,120,192,90,32);row.Height=46;
                var n=UI.T(pkg.Name,13,UI.White);
                var go=UI.Btn(n,delegate{Details(Management.EntryFor(hub.Data,p),p);},pkg.Name);
                go.Height=35;UI.Place(row,UI.Margin(go,0,0,12));
                var v=UI.T(pkg.Version==""?"—":pkg.Version,12.5,UI.Soft);v.ToolTip=pkg.Version;UI.Place(row,UI.Margin(v,0,0,8),1);
                var pub=UI.T(pkg.Publisher==""?"—":pkg.Publisher,12.5,UI.Soft);pub.ToolTip=pkg.Publisher;UI.Place(row,UI.Margin(pub,0,0,8),2);
                UI.Place(row,UI.T(pkg.Kind,12,pkg.Component?UI.Mute:UI.Blue),3);
                Button info=null;
                info=UI.IconBtn(UI.Menu,"管理 "+pkg.Name,delegate{
                    var m=new ContextMenu();
                    Entry a=Management.EntryFor(hub.Data,p);
                    m.Items.Add(UI.Item("详情与卸载选项",UI.Info,()=>Details(a,p)));
                    if(a!=null)m.Items.Add(UI.Item("打开",UI.Launch,()=>hub.Launch(a)));
                    if(!String.IsNullOrEmpty(p.Folder)&&Directory.Exists(p.Folder))m.Items.Add(UI.Item("安装位置",UI.Folder,()=>hub.OpenFolder(p.Folder)));
                    m.Items.Add(UI.Item("复制名称",UI.Edit,delegate{try{Clipboard.SetText(p.Name);Toast("已复制名称");}catch{Toast("未能复制名称");}}));
                    m.Items.Add(UI.Item("前往 Windows 管理",UI.External,()=>hub.Quick("已安装的应用")));
                    UI.Open(m,info);
                },31);
                UI.Place(row,info,4);return UI.Col(UI.Rule(false,"#2A3A54"),UI.Margin(row,15,0,15));
            },null);
            lists.Add(rows);panel.Children.Add(rows);
            content.Children.Add(UI.Box(panel,"#17263F",13,0,"#2E405E"));
        }
    }
}
