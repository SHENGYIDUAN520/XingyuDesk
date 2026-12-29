using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Xingyu {
    // A single transparent host keeps the top edge and mouse hit area stable during a morph.
    // The same WPF tree is used for the live window and per-monitor layout checks.
    sealed class IslandFace:Grid {
        public const double FullWidth=360,FullHeight=172,SmallHeight=38,TimeWidth=242,SongWidth=274;
        static readonly Brush White=Ink("#FFF7FAFF"),Soft=Ink("#FFB3BED1"),Mint=Ink("#FF68E7D4"),
            Lilac=Ink("#FFBAA5FF"),Line=Ink("#26FFFFFF"),Tile=Ink("#10FFFFFF");
        static readonly CultureInfo Chinese=CultureInfo.GetCultureInfo("zh-CN");
        static SolidColorBrush Ink(string code){
            var brush=new SolidColorBrush(UI.Parse(code));brush.Freeze();return brush;
        }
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
        readonly Grid seek=UI.Layers(LineBar(222,Line,4));
        readonly TextBlock live=Label("正在播放",12,Mint,true);
        readonly TextBlock clock=Text(16,White,true,true),date=Text(13,Soft),bigClock=Text(26,White,true,true);
        readonly TextBlock cpu=Text(13,White,true,true),ram=Text(13,White,true,true),
            cpuDetail=Text(17,Mint,true,true),ramDetail=Text(17,Lilac,true,true);
        readonly Border cpuBar=LineBar(0,Mint,4),ramBar=LineBar(0,Lilac,4);
        readonly TextBlock shortTitle=Text(13,White,true),shortArtist=Text(11.5,Soft),
            title=Text(17,White,true),artist=Text(13,Soft),time=Text(11.5,Soft,false,true),total=Text(11.5,Soft,false,true);
        readonly Border progress=LineBar(0,Mint,4),smallArt=new Border(),largeArt=new Border();
        readonly ScaleTransform[] waves=new ScaleTransform[5];
        readonly Grid mini,expanded,miniMusic,music;
        internal readonly Border Capsule;
        internal Button Previous,Pause,Next,Resume;
        Button effects;
        internal bool Expanded{get;private set;}
        internal bool Playing{get{return track!=null&&track.Playing;}}
        internal IslandTrack Track{get{return track;}}
        IslandTrack track;
        int waveRate;
        bool disposed;
        public IslandFace(Action<string> openPage,Action<IslandCommand> mediaAction){
            open=openPage;send=mediaAction;
            Width=FullWidth;Height=FullHeight;VerticalAlignment=VerticalAlignment.Top;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            var surface=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Parse("#FF151C28"),0),new GradientStop(UI.Parse("#FF090C13"),.52),
                new GradientStop(UI.Parse("#FF171827"),1)},22);
            Capsule=new Border{Background=surface,BorderThickness=new Thickness(1),BorderBrush=Ink("#465F7898"),
                CornerRadius=new CornerRadius(20),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center,
                Child=body,Cursor=Cursors.Hand};
            Children.Add(Capsule);
            var clip=new RectangleGeometry{RadiusX=19,RadiusY=19};
            body.Clip=clip;
            body.SizeChanged+=delegate{clip.Rect=new Rect(body.RenderSize);};
            mini=SmallStatus();expanded=LargeStatus();miniMusic=SmallMusic();music=LargeMusic();
            foreach(var part in new[]{mini,expanded,miniMusic,music}){
                part.HorizontalAlignment=HorizontalAlignment.Center;part.VerticalAlignment=VerticalAlignment.Top;
                body.Children.Add(part);
            }
            Capsule.MouseEnter+=delegate{Arm(true);};
            Capsule.MouseLeave+=delegate{Arm(false);};
            Capsule.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                e.Handled=true;Expand(!Expanded);
            };
            hover.Tick+=delegate{hover.Stop();Expand(Capsule.IsMouseOver);};
            UpdateTrack(null);LayoutFace(false);
        }
        void Arm(bool inside){
            hover.Stop();
            if(disposed||Expanded==inside)return;
            hover.Interval=TimeSpan.FromMilliseconds(inside?235:410);hover.Start();
        }
        void Visit(string page){Expand(false);if(open!=null)open(page);}
        Button Settings(){
            return ActionButton(Glyph(UI.Settings,16,Soft),"打开设置",delegate{Visit("设置");},32,32,Tile);
        }
        static Grid StatusPart(string name,TextBlock value,Brush brush){
            var row=UI.Columns(10,0,0);
            UI.Place(row,Dot(brush,6));
            UI.Place(row,UI.Margin(Label(name,11,Soft),3,0,4),1);
            UI.Place(row,value,2);return row;
        }
        Grid SmallStatus(){
            var row=UI.Columns(54,16,78,76);
            row.Width=224;row.Height=SmallHeight-2;
            UI.Place(row,UI.Center(clock));
            UI.Place(row,UI.Center(UI.Size(Pill(null,Line,1),1,14)),1);
            UI.Place(row,UI.Center(StatusPart("CPU",cpu,Mint)),2);
            UI.Place(row,UI.Center(StatusPart("内存",ram,Lilac)),3);
            return row;
        }
        static Border Metric(string name,TextBlock value,Border bar,Brush color){
            var inner=UI.Rows(28,12);
            UI.Place(inner,UI.Layers(UI.Row(UI.Margin(Dot(color,7),0,0,7),Label(name,12,Soft,true)),UI.End(value)));
            UI.Place(inner,UI.Layers(LineBar(134,Line,4),bar),0,1);
            return UI.Size(Pill(UI.Margin(inner,12,5,12,5),Tile,13),158,50);
        }
        Grid LargeStatus(){
            var panel=UI.Rows(42,62,44);panel.Width=326;panel.Height=148;panel.Margin=new Thickness(0,10,0,0);
            UI.Place(panel,UI.Layers(UI.Row(bigClock,UI.Margin(date,12,5)),UI.End(Settings())));
            UI.Place(panel,UI.Layers(UI.Row(Metric("CPU",cpuDetail,cpuBar,Mint)),
                UI.End(Metric("内存",ramDetail,ramBar,Lilac))),0,1);
            var actions=UI.Columns(-1,8,-1,8,100);
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Apps,14,Mint),0,0,6),Label("应用库",12,White)),"打开应用库",delegate{Visit("首页");},104,32,Tile));
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Game,14,Lilac),0,0,6),Label("游戏库",12,White)),"打开游戏库",delegate{Visit("游戏库");},104,32,Tile),2);
            Resume=ActionButton(UI.Row(UI.Margin(Glyph(UI.Launch,13,Mint),0,0,6),Label("继续播放",12,White)),"继续播放",delegate{Do(IslandCommand.Play);},100,32,Tile);
            UI.Place(actions,Resume,4);
            effects=ActionButton(UI.Row(UI.Margin(Glyph("\uE790",13,Mint),0,0,6),Label("特效",12,White)),"特效中心",delegate{Visit("特效中心");},100,32,Tile);
            UI.Place(actions,effects,4);
            UI.Place(panel,actions,0,2);
            return panel;
        }
        static Border Art(Border box,double size){
            UI.Size(box,size,size);box.CornerRadius=new CornerRadius(size*.27);
            box.Background=new LinearGradientBrush(UI.Parse("#276865"),UI.Parse("#57468D"),50);
            box.Child=Glyph("\uE8D6",size*.48,White);
            return box;
        }
        StackPanel Wave(){
            var bars=UI.Row();
            var heights=new[]{7,14,19,12,8};
            for(int i=0;i<waves.Length;i++){
                var bar=UI.Size(Pill(null,i<3?Mint:Lilac,1.6),3,heights[i]);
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
            var header=UI.Columns(68,-1,38);
            UI.Place(header,UI.Center(Art(largeArt,56)));
            UI.Place(header,UI.Margin(new StackPanel{Children={title,UI.Margin(artist,0,4)},VerticalAlignment=VerticalAlignment.Center},8,0,10),1);
            UI.Place(header,UI.End(Settings()),2);UI.Place(panel,header);
            var timing=UI.Columns(49,-1,49);
            time.TextAlignment=TextAlignment.Left;total.TextAlignment=TextAlignment.Right;
            UI.Place(timing,time);
            seek.Children.Add(progress);
            UI.Place(timing,seek,1);
            UI.Place(timing,UI.Center(live),1);
            UI.Place(timing,total,2);UI.Place(panel,timing,0,1);
            Previous=ActionButton(Glyph("\uE892",18,White),"上一首",delegate{Do(IslandCommand.Previous);},46,38,Tile);
            Pause=ActionButton(Glyph("\uE769",18,Ink("#0B2324")),"暂停",delegate{Do(IslandCommand.Pause);},62,40,Mint);
            Next=ActionButton(Glyph("\uE893",18,White),"下一首",delegate{Do(IslandCommand.Next);},46,38,Tile);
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
        public void UpdateStatus(DateTimeOffset now,int cpuPercent,int memoryPercent){
            clock.Text=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            bigClock.Text=now.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
            date.Text=now.ToString("M月d日  ddd",Chinese);
            cpu.Text=cpuDetail.Text=Percent(cpuPercent);ram.Text=ramDetail.Text=Percent(memoryPercent);
            cpuBar.Width=134*Math.Max(0,Math.Min(100,cpuPercent))/100.0;
            ramBar.Width=134*Math.Max(0,Math.Min(100,memoryPercent))/100.0;
            if(!Playing)return;
            double elapsed=track.Elapsed(now);
            bool known=track.Duration>0&&track.Duration<360000;
            seek.Visibility=known?Visibility.Visible:Visibility.Collapsed;
            live.Visibility=known?Visibility.Collapsed:Visibility.Visible;
            time.Text=known?Stamp(elapsed):"";total.Text=known?Stamp(track.Duration):clock.Text;
            progress.Width=known?222*elapsed/track.Duration:0;
        }
        public void UpdateTrack(IslandTrack value){
            bool wasPlaying=Playing;
            var oldCover=track==null?null:track.Cover;
            track=value;
            if(Playing){
                title.Text=shortTitle.Text=String.IsNullOrEmpty(track.Title)?"正在播放":track.Title;
                artist.Text=String.IsNullOrEmpty(track.Artist)?"媒体播放":track.Artist;
                shortArtist.Text=track.Artist??"";
            }else{
                title.Text=shortTitle.Text=artist.Text=shortArtist.Text="";
            }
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
            if(wasPlaying!=Playing)LayoutFace(true);
        }
        public void SetBusy(bool busy){
            Previous.IsEnabled=!busy&&Playing&&track.CanPrevious;
            Next.IsEnabled=!busy&&Playing&&track.CanNext;
            Pause.IsEnabled=!busy&&Playing&&track.CanPause;
            Resume.IsEnabled=!busy&&track!=null&&track.Allows(IslandCommand.Play);
        }
        internal void Expand(bool value,bool animate=true){
            hover.Stop();if(Expanded==value||disposed)return;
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
            var show=Playing?(Expanded?music:miniMusic):(Expanded?expanded:mini);
            foreach(var view in new[]{mini,expanded,miniMusic,music})
                view.Visibility=view==show?Visibility.Visible:Visibility.Collapsed;
            Resize(WidthProperty,Expanded?FullWidth:Playing?SongWidth:TimeWidth,animate);
            Resize(HeightProperty,Expanded?FullHeight:SmallHeight,animate);
            show.BeginAnimation(OpacityProperty,null);
            if(animate&&Motion.Enabled)show.BeginAnimation(OpacityProperty,Motion.Tween(.1,1,210));
            AnimateWaves();
        }
        public void AnimateWaves(){
            bool run=!disposed&&Playing&&!Expanded&&Motion.Full&&IsVisible;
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
            disposed=true;hover.Stop();UpdateTrack(null);AnimateWaves();
        }
    }
}
