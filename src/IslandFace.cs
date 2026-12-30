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
    sealed partial class IslandFace:Grid {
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
        readonly TextBlock live=Label("播放中 · 无进度信息",12,Skin.Accent,true);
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
        internal bool PlayerVisible{get{return Expanded&&Playing&&!inspectStatus&&Page==IslandPage.Summary;}}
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
            Reflow();
            foreach(var part in new[]{mini,expanded,miniMusic,music,listing}){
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
            var row=UI.Columns(54,16,0,0,0);
            row.Width=224;row.Height=SmallHeight-2;
            UI.Place(row,UI.Center(clock));
            UI.Place(row,UI.Center(UI.Size(Pill(null,Skin.Rail,1),1,14)),1);
            miniCpu=UI.Place(row,UI.Center(UI.Size(StatusPart("CPU",cpu,Skin.Accent),78)),2);
            miniRam=UI.Place(row,UI.Center(UI.Size(StatusPart("内存",ram,Skin.Secondary),76)),3);
            UI.Place(row,UI.Center(UI.Size(miniDate,100)),4);
            return row;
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
            // Reserve equal side rails so playback is centered independently of the source.
            var footer=UI.Columns(72,46,11,62,11,46,72);
            var picker=UI.Columns(-1,10);picker.Width=60;sourceLabel.FontSize=11.5;
            UI.Place(picker,UI.Margin(sourceLabel,0,0,1));
            UI.Place(picker,Glyph(UI.Down,9,Skin.Muted),1);
            SwitchSource=ActionButton(picker,"切换播放器",delegate{ShowPage(IslandPage.Players);},66,34,Skin.Tile);
            SwitchSource.Name="SwitchIslandSource";
            UI.Place(footer,SwitchSource);UI.Place(footer,Previous,1);UI.Place(footer,Pause,3);UI.Place(footer,Next,5);
            UI.Place(panel,footer,0,2);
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
        void TimingMode(){
            bool known=Playing&&track.HasDuration;
            Seek.Visibility=VisibleWhen(known);
            live.Visibility=VisibleWhen(Playing&&!known);
            if(!known)time.Text=total.Text="";
        }
        public void UpdateStatus(DateTimeOffset now,int cpuPercent,int memoryPercent){
            clock.Text=playerClock.Text=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            miniDate.Text=now.ToString("M月d日 ddd",Chinese);
            bigClock.Text=now.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
            date.Text=now.ToString("M/d  ddd",Chinese);
            cpu.Text=cpuDetail.Text=Percent(cpuPercent);ram.Text=ramDetail.Text=Percent(memoryPercent);
            cpuBar.Width=46*Math.Max(0,Math.Min(100,cpuPercent))/100.0;
            ramBar.Width=46*Math.Max(0,Math.Min(100,memoryPercent))/100.0;
            if(!PlayerVisible)return;
            elapsed=track.Elapsed(now);
            TimingMode();
            PreviewTime(Seek.Preview);total.Text=track.HasDuration?Stamp(track.Duration):"";
            Seek.SetPosition(elapsed,PlayerVisible&&track.Updated!=default(DateTimeOffset)&&track.Updated<=now&&
                track.Rate>0&&track.Rate<=32?track.Rate:0);
        }
        public void UpdateTrack(IslandTrack value){
            bool wasPlaying=Playing;
            bool refreshList=Page==IslandPage.Players&&SourcesChanged(track,value);
            var oldCover=wasPlaying?track.Cover:null;
            track=value;
            TimingMode();
            if(!Playing)inspectStatus=false;
            ShowMusic.Visibility=VisibleWhen(Playing);
            SourcesButton.Visibility=VisibleWhen(Has(IslandParts.Media)&&!Playing);
            sourceLabel.Text=track==null||track.Player==""?"播放器":track.Player;
            sourceLabel.ToolTip=sourceLabel.Text;
            if(refreshList)RebuildList();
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
            Resume.ToolTip=resume&&track.Player!=""?"继续播放 · "+track.Player:"继续播放";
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
            if(!value){
                inspectStatus=false;Page=IslandPage.Summary;pageIndex=0;
                listing.Children.Clear();Seek.Cancel();hover.Stop();
            }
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
            var show=Expanded?(Page!=IslandPage.Summary?listing:PlayerVisible?music:expanded):(Playing?miniMusic:mini);
            foreach(var view in new[]{mini,expanded,miniMusic,music,listing})
                view.Visibility=view==show?Visibility.Visible:Visibility.Collapsed;
            Resize(WidthProperty,Expanded?FullWidth:Playing?SongWidth:mini.Width+18,animate);
            Resize(HeightProperty,Expanded?FullHeight:SmallHeight,animate);
            show.BeginAnimation(OpacityProperty,null);
            if(animate&&Motion.Enabled){
                var fade=Motion.Tween(.1,1,210);
                if(Motion.Quality==EffectField.HighRefresh)Motion.Pace(fade,Motion.RateFor(this));
                show.BeginAnimation(OpacityProperty,fade);
            }
            AnimateWaves();
            if(ViewChanged!=null)ViewChanged();
        }
        public void AnimateWaves(){
            bool run=!disposed&&send!=null&&Playing&&!Expanded&&Motion.Full&&IsVisible;
            // Idle decoration has a separate budget from monitor-paced interactions.
            int rate=!run?0:Motion.Quality==EffectField.HighRefresh?Math.Min(30,Motion.RateFor(this)):20;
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
