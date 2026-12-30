using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Skin=Xingyu.IslandPalette;

namespace Xingyu {
    // A single transparent host keeps the top edge and mouse hit area stable during a morph.
    // The same WPF tree is used for the live window and per-monitor layout checks.
    sealed class IslandFace:Grid {
        public const double FullWidth=360,FullHeight=172,SmallHeight=38,TimeWidth=242,SongWidth=274;
        static readonly CultureInfo Chinese=CultureInfo.GetCultureInfo("zh-CN");
        static TextBlock Text(double size,Brush color,bool strong=false,bool number=false){
            var t=new TextBlock{FontFamily=number?UI.Numbers:UI.Han,Foreground=color,FontSize=size,
                FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,
                TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};
            if(number)System.Windows.Documents.Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
            return t;
        }
        static TextBlock Label(string value,double size,Brush color,bool strong=false){
            var t=Text(size,color,strong);t.Text=value;return t;
        }
        static TextBlock Glyph(string code,double size,Brush color){
            var g=UI.G(code,size);g.Foreground=color;return g;
        }
        static Border Pill(UIElement child,Brush color,double radius){
            return new Border{Child=child,Background=color,CornerRadius=new CornerRadius(radius)};
        }
        static Button ActionButton(UIElement content,string name,Action action,double width,double height,Brush brush){
            var b=UI.Size(UI.Btn(content,action,name),width,height);
            b.Focusable=false;b.IsTabStop=false;b.Background=brush;
            b.HorizontalContentAlignment=HorizontalAlignment.Center;b.VerticalContentAlignment=VerticalAlignment.Center;
            return b;
        }
        static Border Dot(Brush brush,double size){return UI.Size(Pill(null,brush,size/2),size,size);}
        static Border LineBar(double width,Brush brush,double height){
            var bar=UI.Size(Pill(null,brush,height/2),width,height);
            bar.HorizontalAlignment=HorizontalAlignment.Left;return bar;
        }
        readonly Action<string> open;
        readonly Action<IslandCommand> send;
        readonly DispatcherTimer hover=new DispatcherTimer(DispatcherPriority.Background);
        readonly Grid body=new Grid{ClipToBounds=true};
        readonly Border decoration=new Border{IsHitTestVisible=false};
        internal readonly IslandSeekBar Seek;
        readonly TextBlock live=Label("正在播放",12,Skin.Accent,true);
        readonly TextBlock playerClock=Text(13,Skin.Text,true,true);
        readonly TextBlock clock=Text(16,Skin.Text,true,true),date=Text(13,Skin.Muted),bigClock=Text(26,Skin.Text,true,true);
        readonly TextBlock cpu=Text(13,Skin.Text,true,true),ram=Text(13,Skin.Text,true,true),
            cpuDetail=Text(17,Skin.Accent,true,true),ramDetail=Text(17,Skin.Secondary,true,true);
        readonly Border cpuBar=LineBar(0,Skin.Accent,4),ramBar=LineBar(0,Skin.Secondary,4);
        readonly TextBlock shortTitle=Text(13,Skin.Text,true),shortArtist=Text(11.5,Skin.Muted),
            title=Text(17,Skin.Text,true),artist=Text(13,Skin.Muted),time=Text(11.5,Skin.Muted,false,true),total=Text(11.5,Skin.Muted,false,true);
        readonly Border smallArt=new Border(),largeArt=new Border();
        readonly ScaleTransform[] waves=new ScaleTransform[5];
        readonly Grid mini,expanded,miniMusic,music;
        internal readonly Border Capsule;
        internal Button Previous,Pause,Next,Resume,ShowStatus,ShowMusic;
        Button effects;
        internal bool Expanded{get;private set;}
        internal bool Playing{get{return track!=null&&track.Playing;}}
        internal bool PlayerVisible{get{return Expanded&&Playing&&!inspectStatus;}}
        internal IslandTrack Track{get{return track;}}
        IslandTrack track;
        int waveRate,expandMode;
        bool disposed,inspectStatus,pressedBody;
        double elapsed;
        public IslandFace(Action<string> openPage,Action<IslandCommand> mediaAction,Action<IslandTrack,long> jump=null){
            open=openPage;send=mediaAction;
            Seek=new IslandSeekBar(Skin.Rail,Skin.Accent,PreviewTime,jump);
            Seek.LostMouseCapture+=delegate{if(!Capsule.IsMouseOver)Arm(false);};
            Width=FullWidth;Height=FullHeight;VerticalAlignment=VerticalAlignment.Top;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            Capsule=new Border{Background=Skin.Plate,BorderThickness=new Thickness(1),BorderBrush=Skin.Rim,
                CornerRadius=new CornerRadius(20),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center,
                Child=body,Cursor=Cursors.Hand};
            Children.Add(Capsule);
            IsVisibleChanged+=delegate{if(!IsVisible)hover.Stop();AnimateWaves();};
            var clip=new RectangleGeometry{RadiusX=19,RadiusY=19};
            body.Clip=clip;
            body.SizeChanged+=delegate{clip.Rect=new Rect(body.RenderSize);};
            body.Children.Add(decoration);
            mini=SmallStatus();expanded=LargeStatus();miniMusic=SmallMusic();music=LargeMusic();
            foreach(var part in new[]{mini,expanded,miniMusic,music}){
                part.HorizontalAlignment=HorizontalAlignment.Center;part.VerticalAlignment=VerticalAlignment.Top;
                body.Children.Add(part);
            }
            Capsule.MouseEnter+=delegate{Arm(true);};
            Capsule.MouseLeave+=delegate{Arm(false);};
            Capsule.PreviewMouseLeftButtonDown+=delegate{pressedBody=false;hover.Stop();};
            Capsule.MouseLeftButtonDown+=delegate{pressedBody=true;};
            Capsule.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                if(pressedBody){e.Handled=true;pressedBody=false;Expand(!Expanded);}
            };
            hover.Tick+=delegate{
                hover.Stop();
                if(Seek.Dragging)return;
                bool inside=Capsule.IsMouseOver;
                if(!inside||expandMode!=2&&Mouse.LeftButton!=MouseButtonState.Pressed)Expand(inside);
            };
            UpdateTrack(null);LayoutFace(false);
        }
        internal static int HoverDelay(int mode){return mode==2?0:mode==1?650:235;}
        internal void SetExpandMode(int mode){
            if(expandMode==mode)return;
            expandMode=mode;Arm(Capsule.IsMouseOver);
        }
        void Arm(bool inside){
            hover.Stop();
            if(!inside)pressedBody=false;
            if(disposed||Expanded==inside||Seek.Dragging)return;
            int delay=inside?HoverDelay(expandMode):410;
            if(delay==0)return;
            hover.Interval=TimeSpan.FromMilliseconds(delay);hover.Start();
        }
        void Visit(string page){Expand(false);if(open!=null)open(page);}
        Button Settings(){
            return ActionButton(Glyph(UI.Settings,16,Skin.Muted),"灵动岛设置",delegate{Visit("灵动岛");},32,32,Skin.Tile);
        }
        void SwitchPanel(bool status){
            if(disposed||!Playing||!Expanded||Seek.Dragging||inspectStatus==status)return;
            inspectStatus=status;LayoutFace(true);
        }
        static Grid StatusPart(string name,TextBlock value,Brush brush){
            var row=UI.Columns(10,0,0);
            UI.Place(row,Dot(brush,6));
            UI.Place(row,UI.Margin(Label(name,11,Skin.Muted),3,0,4),1);
            UI.Place(row,value,2);return row;
        }
        Grid SmallStatus(){
            var row=UI.Columns(54,16,78,76);
            row.Width=224;row.Height=SmallHeight-2;
            UI.Place(row,UI.Center(clock));
            UI.Place(row,UI.Center(UI.Size(Pill(null,Skin.Rail,1),1,14)),1);
            UI.Place(row,UI.Center(StatusPart("CPU",cpu,Skin.Accent)),2);
            UI.Place(row,UI.Center(StatusPart("内存",ram,Skin.Secondary)),3);
            return row;
        }
        static Border Metric(string name,TextBlock value,Border bar,Brush color,Brush surface){
            var inner=UI.Rows(28,12);
            UI.Place(inner,UI.Layers(UI.Row(UI.Margin(Dot(color,7),0,0,7),Label(name,12,Skin.Muted,true)),UI.End(value)));
            UI.Place(inner,UI.Layers(LineBar(134,Skin.Rail,4),bar),0,1);
            var panel=UI.Size(Pill(UI.Margin(inner,11,4,11,4),surface,13),158,50);
            panel.BorderBrush=Skin.TileEdge;panel.BorderThickness=new Thickness(1);
            return panel;
        }
        Grid LargeStatus(){
            var panel=UI.Rows(42,62,44);panel.Width=326;panel.Height=148;panel.Margin=new Thickness(0,10,0,0);
            ShowMusic=ActionButton(UI.Row(UI.Margin(Glyph("\uE8D6",14,Skin.Accent),0,0,5),Label("播放",12,Skin.Text)),
                "返回播放面板",delegate{SwitchPanel(false);},68,32,Skin.Tile);
            var header=UI.Columns(0,-1,0);
            UI.Place(header,bigClock);UI.Place(header,UI.Margin(date,10,4,4),1);
            UI.Place(header,UI.Row(UI.Margin(ShowMusic,0,0,6),Settings()),2);
            UI.Place(panel,header);
            UI.Place(panel,UI.Layers(UI.Row(Metric("CPU",cpuDetail,cpuBar,Skin.Accent,Skin.CpuTile)),
                UI.End(Metric("内存",ramDetail,ramBar,Skin.Secondary,Skin.RamTile))),0,1);
            var actions=UI.Columns(-1,8,-1,8,100);
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Apps,14,Skin.Accent),0,0,6),Label("应用库",12,Skin.Text)),"打开应用库",delegate{Visit("首页");},104,32,Skin.Tile));
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Game,14,Skin.Secondary),0,0,6),Label("游戏库",12,Skin.Text)),"打开游戏库",delegate{Visit("游戏库");},104,32,Skin.Tile),2);
            Resume=ActionButton(UI.Row(UI.Margin(Glyph(UI.Launch,13,Skin.Accent),0,0,6),Label("继续播放",12,Skin.Text)),"继续播放",delegate{Do(IslandCommand.Play);},100,32,Skin.Tile);
            UI.Place(actions,Resume,4);
            effects=ActionButton(UI.Row(UI.Margin(Glyph("\uE790",13,Skin.Accent),0,0,6),Label("特效",12,Skin.Text)),"特效中心",delegate{Visit("特效中心");},100,32,Skin.Tile);
            UI.Place(actions,effects,4);
            UI.Place(panel,actions,0,2);
            return panel;
        }
        static Border Art(Border box,double size){
            UI.Size(box,size,size);box.CornerRadius=new CornerRadius(size*.27);
            box.Background=Skin.Cover;
            box.Child=Glyph("\uE8D6",size*.48,Skin.OnCover);
            return box;
        }
        StackPanel Wave(){
            var bars=UI.Row();
            var heights=new[]{7,14,19,12,8};
            for(int i=0;i<waves.Length;i++){
                var bar=UI.Size(Pill(null,i<3?Skin.Accent:Skin.Secondary,1.6),3,heights[i]);
                bar.RenderTransformOrigin=new Point(.5,.5);bar.RenderTransform=waves[i]=new ScaleTransform(1,1);
                bars.Children.Add(UI.Margin(bar,1,0,1));
            }
            return bars;
        }
        Grid SmallMusic(){
            var row=UI.Columns(34,-1,36);row.Width=260;row.Height=SmallHeight-2;
            UI.Place(row,UI.Center(Art(smallArt,26)));
            var headline=UI.Columns(-1,0);
            shortArtist.MaxWidth=75;
            UI.Place(headline,shortTitle);
            UI.Place(headline,UI.Margin(shortArtist,6,0,0),1);
            UI.Place(row,UI.Margin(headline,6,0,3),1);
            UI.Place(row,UI.Center(Wave()),2);
            return row;
        }
        Grid LargeMusic(){
            var panel=UI.Rows(62,38,46);panel.Width=320;panel.Margin=new Thickness(0,12,0,0);panel.Height=146;
            var header=UI.Columns(60,-1,112);
            UI.Place(header,UI.Center(Art(largeArt,56)));
            UI.Place(header,UI.Margin(new StackPanel{Children={title,UI.Margin(artist,0,4)},VerticalAlignment=VerticalAlignment.Center},8,0,10),1);
            ShowStatus=ActionButton(UI.Row(UI.Margin(Glyph(UI.Clock,13,Skin.Accent),0,0,5),playerClock),
                "查看时钟与系统状态",delegate{SwitchPanel(true);},74,32,Skin.Tile);
            UI.Place(header,UI.End(UI.Row(ShowStatus,UI.Margin(Settings(),6))),2);UI.Place(panel,header);
            var timing=UI.Columns(52,-1,52);
            time.TextAlignment=TextAlignment.Left;total.TextAlignment=TextAlignment.Right;
            UI.Place(timing,time);
            UI.Place(timing,Seek,1);
            UI.Place(timing,UI.Center(live),1);
            UI.Place(timing,total,2);UI.Place(panel,timing,0,1);
            Previous=ActionButton(Glyph("\uE892",18,Skin.Text),"上一首",delegate{Do(IslandCommand.Previous);},46,38,Skin.Tile);
            Pause=ActionButton(Glyph("\uE769",18,Skin.OnAccent),"暂停",delegate{Do(IslandCommand.Pause);},62,40,Skin.Button);
            Next=ActionButton(Glyph("\uE893",18,Skin.Text),"下一首",delegate{Do(IslandCommand.Next);},46,38,Skin.Tile);
            UI.Place(panel,UI.Center(UI.Row(Previous,UI.Margin(Pause,20,0,20),Next)),0,2);
            return panel;
        }
        void Do(IslandCommand action){
            if(track!=null&&track.Allows(action)&&send!=null)send(action);
        }
        static string Percent(int value){return value<0?"—":Math.Min(value,100)+"%";}
        static string Stamp(double seconds){
            seconds=Math.Max(0,Math.Min(359999,seconds));
            int n=(int)seconds;
            return (n>=3600?(n/3600)+":"+(n%3600/60).ToString("00"):(n/60).ToString())+":"+(n%60).ToString("00");
        }
        void PreviewTime(double? value){
            time.Text=track!=null&&track.HasDuration?Stamp(value??elapsed):"";
            time.Foreground=value.HasValue?Skin.Accent:Skin.Muted;
        }
        public void UpdateStatus(DateTimeOffset now,int cpuPercent,int memoryPercent){
            clock.Text=playerClock.Text=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            bigClock.Text=now.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
            date.Text=now.ToString("M月d日  ddd",Chinese);
            cpu.Text=cpuDetail.Text=Percent(cpuPercent);ram.Text=ramDetail.Text=Percent(memoryPercent);
            cpuBar.Width=134*Math.Max(0,Math.Min(100,cpuPercent))/100.0;
            ramBar.Width=134*Math.Max(0,Math.Min(100,memoryPercent))/100.0;
            if(!Playing)return;
            elapsed=track.Elapsed(now);
            bool known=track.HasDuration;
            Seek.Visibility=known?Visibility.Visible:Visibility.Collapsed;
            live.Visibility=known?Visibility.Collapsed:Visibility.Visible;
            PreviewTime(Seek.Preview);total.Text=known?Stamp(track.Duration):"";
            Seek.SetPosition(elapsed,PlayerVisible&&track.Updated!=default(DateTimeOffset)&&track.Updated<=now&&
                track.Rate>0&&track.Rate<=32?track.Rate:0);
        }
        public void UpdateTrack(IslandTrack value){
            bool wasPlaying=Playing;
            var oldCover=wasPlaying?track.Cover:null;
            track=value;
            if(!Playing)inspectStatus=false;
            ShowMusic.Visibility=Playing?Visibility.Visible:Visibility.Collapsed;
            if(Playing){
                title.Text=shortTitle.Text=String.IsNullOrEmpty(track.Title)?"正在播放":track.Title;
                artist.Text=String.IsNullOrEmpty(track.Artist)?"媒体播放":track.Artist;
                shortArtist.Text=track.Artist??"";
            }else{
                title.Text=shortTitle.Text=artist.Text=shortArtist.Text="";
            }
            title.ToolTip=title.Text.Length>0?title.Text:null;
            artist.ToolTip=artist.Text.Length>0?artist.Text:null;
            var cover=Playing?track.Cover:null;
            if(oldCover!=cover){
                foreach(var art in new[]{smallArt,largeArt}){
                    if(cover==null)Art(art,art.Width);
                    else{art.Child=null;art.Background=new ImageBrush(cover){Stretch=Stretch.UniformToFill};}
                }
            }
            bool resume=track!=null&&track.Allows(IslandCommand.Play);
            Resume.Visibility=resume?Visibility.Visible:Visibility.Collapsed;
            effects.Visibility=resume?Visibility.Collapsed:Visibility.Visible;
            SetBusy(false);
            if(wasPlaying!=Playing)LayoutFace(IsLoaded&&IsVisible);
        }
        public void SetBusy(bool busy){
            Seek.Bind(track,busy);
            Previous.IsEnabled=!busy&&Playing&&track.CanPrevious;
            Next.IsEnabled=!busy&&Playing&&track.CanNext;
            Pause.IsEnabled=!busy&&Playing&&track.CanPause;
            Resume.IsEnabled=!busy&&track!=null&&track.Allows(IslandCommand.Play);
        }
        internal void Expand(bool value,bool animate=true){
            hover.Stop();if(Expanded==value||disposed)return;
            if(!value){inspectStatus=false;Seek.Cancel();hover.Stop();}
            Expanded=value;LayoutFace(animate);
        }
        void Resize(DependencyProperty key,double value,bool animate){
            double from=(double)Capsule.GetValue(key);
            Capsule.BeginAnimation(key,null);Capsule.SetValue(key,value);
            if(animate&&Motion.Enabled&&from!=value){
                var transition=Motion.Tween(from,value,Expanded?230:190);
                if(Motion.Quality==EffectField.HighRefresh)Motion.Pace(transition,Motion.RateFor(this));
                Capsule.BeginAnimation(key,transition);
            }
        }
        void LayoutFace(bool animate){
            decoration.Background=Expanded?Skin.ExpandedArt:Skin.CompactArt;
            var show=Expanded?(PlayerVisible?music:expanded):(Playing?miniMusic:mini);
            foreach(var view in new[]{mini,expanded,miniMusic,music})
                view.Visibility=view==show?Visibility.Visible:Visibility.Collapsed;
            Resize(WidthProperty,Expanded?FullWidth:Playing?SongWidth:TimeWidth,animate);
            Resize(HeightProperty,Expanded?FullHeight:SmallHeight,animate);
            show.BeginAnimation(OpacityProperty,null);
            if(animate&&Motion.Enabled){
                var fade=Motion.Tween(.1,1,210);
                if(Motion.Quality==EffectField.HighRefresh)Motion.Pace(fade,Motion.RateFor(this));
                show.BeginAnimation(OpacityProperty,fade);
            }
            AnimateWaves();
        }
        public void AnimateWaves(){
            bool run=!disposed&&send!=null&&Playing&&!Expanded&&Motion.Full&&IsVisible;
            int rate=!run?0:Motion.Quality==EffectField.HighRefresh?Motion.RateFor(this):24;
            if(rate==waveRate)return;
            waveRate=rate;
            for(int i=0;i<waves.Length;i++){
                var a=run?new DoubleAnimation(1,.32,TimeSpan.FromMilliseconds(330+i%3*92)){
                    AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromMilliseconds(i*75)}:null;
                if(a!=null)Timeline.SetDesiredFrameRate(a,rate);
                waves[i].BeginAnimation(ScaleTransform.ScaleYProperty,a);
            }
        }
        public void Stop(){
            disposed=true;hover.Stop();Seek.Cancel();UpdateTrack(null);AnimateWaves();
        }
    }
}
