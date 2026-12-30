using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xingyu {
    sealed partial class SkyLife {
        // Exercise the retained clocks on an isolated visual tree, without activating a
        // window or changing the foreground application on the user's desktop.
        internal bool TestGardenLights(){
            Begin();
            var shifts=sky.Children.OfType<FrameworkElement>().Select(f=>f.RenderTransform as TranslateTransform).ToList();
            bool moving=Active&&shifts.Count>0&&shifts.All(t=>t!=null&&t.HasAnimatedProperties);
            Stop();
            return moving&&!Active&&sky.Children.Count==0&&shifts.All(t=>!t.HasAnimatedProperties);
        }
        internal bool TestMoonlight(){
            Begin();
            var motion=sky.Children.OfType<Border>().Last().RenderTransform as TranslateTransform;
            bool animated=Active&&sky.Children.Count==10&&motion!=null&&motion.HasAnimatedProperties&&
                sky.Children.OfType<Border>().All(child=>child.HasAnimatedProperties);
            Stop();
            return animated&&!Active&&sky.Children.Count==0&&!motion.HasAnimatedProperties;
        }
    }
    partial class Preview {
        static int ArtworkCount(DependencyObject root,BitmapSource image){
            var box=root as Border;
            var cover=box==null?null:box.Background as ImageBrush;
            int count=cover!=null&&cover.ImageSource==image?1:0;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                count+=ArtworkCount(VisualTreeHelper.GetChild(root,i),image);
            return count;
        }
        // Exercise a real HWND without showing it or connecting to Windows media.
        // This is safe in the default test suite, even on a locked workstation.
        static void HiddenIslandChecks(){
            var previous=UI.Look;
            using(var h=new Hub(true){P=new Prefs{Theme=2,MotionLevel=2,IslandEnabled=true,IslandMedia=true}}){
                UI.ApplyLook(h.P);int requests=0;
                var window=new IslandWindow(h,()=>{requests++;return new SamplePlayer();});
                try{
                    var native=new System.Windows.Interop.WindowInteropHelper(window);
                    var handle=native.EnsureHandle();
                    window.Configure(true);
                    var face=window.Face;
                    var song=ExampleSong();
                    face.UpdateTrack(song);face.Expand(true,false);face.UpdateStatus(DateTimeOffset.Now,14,47);
                    Check(face.Seek.Begin(.75)&&face.Seek.Preview==175.5,"hidden window starts synthetic seek");
                    foreach(int size in new[]{0,100,125,150})
                    for(int theme=0;theme<UI.Themes.Length;theme++){
                        h.P.Theme=theme;h.P.IslandScale=size;UI.ApplyLook(h.P);window.Configure(true);
                        if(native.Handle!=handle||window.IsVisible||requests!=0||face.Track!=song||
                            !face.PlayerVisible||!face.Pause.IsEnabled||ArtworkCount(face,song.Cover)!=2||
                            !face.Seek.Dragging||face.Seek.Preview!=175.5)
                            throw new InvalidOperationException("Island lost state at theme "+theme+", scale "+size);
                    }
                    Check(handle!=IntPtr.Zero&&(Displays.GetWindowLong(handle,-20)&0x08000080)==0x08000080,
                        "all themes and four scales keep native island, drag, original cover and non-activating style without reading media");
                    face.Seek.Cancel();face.SetBusy(true);
                    h.P.Theme=2;UI.ApplyLook(h.P);window.Configure(true);
                    Check(!face.Pause.IsEnabled&&!face.Seek.Interactive,"changing to moonlight preserves in-flight command lock");
                    face.Expand(false,false);face.UpdateTrack(new IslandTrack{CanPlay=true,Cover=song.Cover});
                    Check(ArtworkCount(face,song.Cover)==0&&face.Resume.Visibility==Visibility.Visible,"clock clears both covers on pause");
                    face.UpdateTrack(song);
                    Check(ArtworkCount(face,song.Cover)==2&&face.Capsule.Width==IslandFace.SongWidth&&face.Pause.IsEnabled,
                        "resuming a cached cover restores compact and expanded artwork on the first frame");
                    face.UpdateTrack(new IslandTrack{Playing=true,Title="无封面"});
                    Check(ArtworkCount(face,song.Cover)==0,"track without art switches to theme glyph");
                }finally{window.Shutdown();UI.ApplyLook(previous);}
            }
        }
        static void CheckIslandInk(Color ink,Color background){
            if(PaletteContrast.Ratio(ink,background)<4.5)
                throw new InvalidOperationException("Island contrast: theme "+UI.Theme+", accent "+UI.AccentHex+", "+ink+" on "+background);
        }
        static void CheckIslandRamp(){
            var stops=IslandPalette.Plate.GradientStops;
            for(int i=0;i<stops.Count-1;i++)
            for(int n=0;n<=8;n++){
                var fill=UI.Mix(stops[i].Color,stops[i+1].Color,n/8d);
                foreach(var wallpaper in new[]{Colors.White,Colors.Black}){
                    var bg=UI.Mix(wallpaper,fill,fill.A/255d);
                    foreach(var panel in new[]{Colors.Transparent,IslandPalette.Tile.Color,IslandPalette.CpuTile.Color,IslandPalette.RamTile.Color}){
                        var surface=UI.Mix(bg,panel,panel.A/255d);
                        foreach(var brush in new[]{IslandPalette.Text,IslandPalette.Muted,IslandPalette.Accent,IslandPalette.Secondary})
                            CheckIslandInk(brush.Color,surface);
                    }
                }
            }
            foreach(var gradient in new[]{IslandPalette.Cover,IslandPalette.Button})
            for(int n=0;n<=8;n++){
                var bg=UI.Mix(gradient.GradientStops[0].Color,gradient.GradientStops[1].Color,n/8d);
                CheckIslandInk(gradient==IslandPalette.Cover?IslandPalette.OnCover.Color:IslandPalette.OnAccent.Color,bg);
            }
        }
        static void IslandMaterialChecks(){
            var previous=UI.Look;
            try{
                var p=new Prefs{MotionLevel=2};UI.ValidateMaterials(p);
                int count=0;
                for(int t=0;t<UI.Themes.Length;t++){
                    p.Theme=t;
                    foreach(var accent in new[]{"#000000","#FFFFFF","#00FF00","#FF00FF","#6442A4",UI.ThemeDefaultAccents[t]})
                    foreach(int opacity in new[]{64,98})
                    foreach(int blur in new[]{0,48}){
                        if(t==3){p.Accent=accent;p.GlassOpacity=opacity;p.Blur=blur;}
                        else{var m=UI.Material(p,t);m.Glass=true;m.Accent=accent;m.Opacity=opacity;m.Blur=blur;}
                        UI.ApplyLook(p);CheckIslandRamp();count++;
                        if(UI.MaterialAccent(p,t)!=accent)throw new InvalidOperationException("Changed saved accent");
                    }
                }
                Check(count==UI.Themes.Length*24,"island labels, metrics and icons retain contrast across all material combinations on dark and light desktops");
            }finally{UI.ApplyLook(previous);}
        }
        static void IllustratedChecks(){
            Check(UI.ThemeOrder.OrderBy(t=>t).SequenceEqual(Enumerable.Range(0,10))&&UI.Themes.Length==10&&
                UI.Themes[8]=="月蝶花庭"&&UI.Themes[9]=="紫翼花语"&&UI.ThemeCaptions.Length==10&&
                UI.MaterialThemes.SequenceEqual(Enumerable.Range(0,10).Where(t=>t!=3)),
                "ten selectable themes keep unique storage IDs and separate materials");
            var old=UI.Look;
            try{
                foreach(int t in new[]{8,9}){
                    UI.ApplyLook(new Prefs{Theme=t});
                    var full=IllustratedArt.Image(t,4096);
                    Check(full.PixelWidth==3072&&full.PixelHeight==(t==8?792:832)&&full.IsFrozen&&
                        IllustratedArt.Image(t,300).PixelWidth==384&&IllustratedArt.Image(t,300)==IllustratedArt.Image(t,350)&&
                        IllustratedArt.Image(t,600)==IllustratedArt.Image(t,860)&&IllustratedArt.Image(t,2100)==full,
                        "embedded art "+t+" uses bounded frozen decode sizes");
                    Check(UI.IsLightPalette&&UI.ThemeIsLight(t)&&UI.HasGlass&&SkyLife.AnimatedTheme&&
                        new[]{UI.White,UI.Soft,UI.Blue}.All(key=>PaletteContrast.Ratio(UI.B(key).Color,UI.NightBase(t,0))>=4.5)&&
                        IslandPalette.Plate.GradientStops.All(stop=>stop.Color.R>190&&stop.Color.G>190&&stop.Color.B>210),
                        "illustration "+t+" has light panels, readable type and a light island");
                    foreach(bool game in new[]{false,true}){
                        var life=new SkyLife(game);
                        life.DisplayChanged(240);
                        Check(life.TestGardenLights(),"release foreground clocks on theme "+t+" games="+game);
                    }
                    foreach(int percent in new[]{100,110,125,150,175,200,225,250,300,400}){
                        double dpi=percent/100d;
                        foreach(int h in new[]{76,119,151}){
                            bool tile=h==76;int w=tile?161:865;
                            Rect rect=IllustratedArt.Placement(t,w,h,tile);
                            double focus=rect.Left+rect.Width*(t==8?.744:.758);
                            if(focus<w*.72||focus>w*.90||rect.Top>0||rect.Bottom<h-.01||
                                Math.Abs(rect.Width/rect.Height-(double)full.PixelWidth/full.PixelHeight)>.001)
                                throw new InvalidOperationException("Incorrect art placement: "+rect);
                            var frame=Snapshot(tile?(FrameworkElement)new Swatch{Scheme=t}:new Horizon{Games=h==119},w,h,dpi);
                            int width=frame.PixelWidth;
                            var pixels=Pixels(frame);
                            bool readable=true;int min=255,max=0;
                            for(int y=14;y<h-14;y+=5)for(int x=16;x<w-10;x+=4){
                                int i=4*(width*(int)(y*dpi)+(int)(x*dpi));
                                var colour=Color.FromRgb(pixels[i+2],pixels[i+1],pixels[i]);
                                if(x<(tile?98:348))readable&=pixels[i+3]>250&&PaletteContrast.Ratio(UI.ThemeTitle(t),colour)>=4.5;
                                if(x>w*.72){min=Math.Min(min,(int)colour.G);max=Math.Max(max,(int)colour.G);}
                            }
                            Check(readable&&max-min>65&&pixels[3]<16,
                                "illustrated text contrast, image detail and rounded clip "+t+" "+h+" at "+percent+"%");
                        }
                    }
                }
            }finally{UI.ApplyLook(old);}
        }
        static void IslandThemeChecks(){
            HiddenIslandChecks();IslandMaterialChecks();IllustratedChecks();
            var previous=UI.Look;
            var p=new Prefs{Theme=3,MotionLevel=2,IslandEnabled=true};
            UI.ApplyLook(p);
            var song=ExampleSong();
            var faces=new[]{new IslandFace(null,null),new IslandFace(null,null),new IslandFace(null,null),new IslandFace(null,null)};
            var now=new DateTimeOffset(2026,12,29,20,36,18,TimeSpan.FromHours(8));
            try{
                var frames=new List<byte[][]>();
                for(int n=0;n<4;n++){
                    faces[n].UpdateTrack(n%2==1?song:null);faces[n].Expand(n>=2,false);
                    faces[n].UpdateStatus(now,14,47);
                }
                Func<byte[][]> pixels=()=>faces.Select(f=>Pixels(Paint(f,360,172))).ToArray();
                for(int t=0;t<UI.Themes.Length;t++){
                    p.Theme=t;UI.ApplyLook(p);
                    var shots=pixels();
                    Check(frames.All(old=>Enumerable.Range(0,4).All(i=>!old[i].SequenceEqual(shots[i])))&&
                        shots.All(frame=>frame[3]==0&&frame[4*(19*360+180)+3]>220)&&
                        faces[3].Track==song&&faces[3].PlayerVisible&&faces[1].Playing&&!faces[1].Expanded&&
                        faces[2].Expanded&&!faces[2].Playing,"live island theme "+t+" renders four distinct states without losing the player");
                    frames.Add(shots);
                    var original=p.Clone();
                    var material=t==3?null:UI.Material(p,t);
                    if(t==3){p.GlassOpacity=64;p.Blur=0;}else{material.Opacity=64;material.Blur=0;}
                    UI.ApplyLook(p);var low=Pixels(Paint(faces[2],360,172));
                    if(t==3)p.Blur=48;else material.Blur=48;
                    UI.ApplyLook(p);var high=Pixels(Paint(faces[2],360,172));
                    Check(!low.SequenceEqual(high)&&IslandPalette.Plate.GradientStops[0].Color.A<240,
                        "island glass and soft light affect the existing surface "+t);
                    foreach(var accent in new[]{"#FFFFFF","#000000","#00FF00","#3C27D9"}){
                        if(t==3)p.Accent=accent;else material.Accent=accent;
                        UI.ApplyLook(p);
                        bool contrast=IslandPalette.Plate.GradientStops.All(stop=>new[]{Colors.Black,Colors.White}.All(back=>{
                            var surface=UI.Mix(back,stop.Color,stop.Color.A/255d);
                            return new[]{IslandPalette.Text,IslandPalette.Muted,IslandPalette.Accent,IslandPalette.Secondary}
                                .All(b=>IslandPalette.Contrast(b.Color,surface)>=4.5);
                        }));
                        Check(contrast&&UI.MaterialAccent(p,t)==accent&&IslandPalette.Button.GradientStops.All(s=>
                            IslandPalette.Contrast(s.Color,IslandPalette.OnAccent.Color)>=4.5),
                            "readable island text and play controls on light and dark wallpapers: theme "+t+" "+accent);
                    }
                    if(material!=null){
                        material.Glass=false;UI.ApplyLook(p);
                        Check(IslandPalette.Plate.GradientStops.All(s=>s.Color.A==255),"opaque setting reaches island "+t);
                    }
                    p=original;UI.ApplyLook(p);
                    var restored=pixels();
                    Check(Enumerable.Range(0,4).All(i=>restored[i].SequenceEqual(shots[i])),
                        "restoring material reproduces all four island views "+t);
                }
                p.Theme=2;UI.ApplyLook(p);
                var stars=Pixels(Paint(new Horizon(),865,151));
                Check(UI.Themes.Length==10&&UI.Themes[2]=="鎏金山月"&&SkyLife.AnimatedTheme&&!UI.ThemeIsLight(2)&&
                    UI.B(UI.Blue).Color.R>UI.B(UI.Blue).Color.B&&UI.B(UI.White).Color.R>220&&
                    IslandPalette.Contrast(UI.B(UI.White).Color,UI.NightBase(2,1))>6,
                    "moonlight remains in slot two and uses readable ivory labels and gold controls");
                int moon=0,reflection=0,night=0;
                for(int y=0;y<151;y++)for(int x=0;x<865;x++){
                    int i=(y*865+x)*4;
                    if(stars[i+2]>190&&stars[i+2]>stars[i]+40&&stars[i+1]>125){
                        if(y<90&&x>620&&x<715)moon++;
                        if(y>110&&x>600&&x<730)reflection++;
                    }
                    if(stars[i+2]<60&&stars[i+1]<60)night++;
                }
                Check(moon>1600&&reflection>80&&night>44000,"golden moon and lake reflection stand out over the dark surrounding mountains");
                foreach(bool games in new[]{false,true}){
                    var banner=new SkyLife(games);
                    Paint(banner,865,games?119:151);
                    Check(banner.TestMoonlight(),"obsidian "+(games?"games":"home")+" lights start and release every clock");
                }
                var saved=p.Clone();UI.Material(saved,2).Accent="#81DFDA";UI.Material(saved,2).Opacity=72;
                UI.Material(saved,2).Blur=11;saved.IslandExpandMode=2;
                string raw=Json.Write(saved);UI.ApplyLook(saved);
                Check(Json.Write(saved)==raw&&UI.AccentHex=="#81DFDA"&&UI.OpacitySetting==72&&UI.BlurSetting==11,
                    "moonlight skin keeps custom material, identity, interaction and all other preferences");
            }finally{
                foreach(var f in faces)f.Stop();UI.ApplyLook(previous);
            }
        }
        static void IslandSeekChecks(){
            const long second=TimeSpan.TicksPerSecond;
            long ticks;
            var range=new IslandRange(30*second,150*second,42*second,145*second);
            Check(range.Valid&&range.Target(0,out ticks)&&ticks==42*second&&range.Target(60.5,out ticks)&&ticks==905000000&&
                range.Target(190,out ticks)&&ticks==145*second,"relative seek honours nonzero origins, fractional seconds and partial ranges");
            Check(!range.Target(Double.NaN,out ticks)&&!range.Target(Double.NegativeInfinity,out ticks)&&
                !new IslandRange(0,10,8,7).Valid&&!new IslandRange(0,10,0,0).Valid&&
                !new IslandRange(long.MinValue,long.MaxValue,long.MinValue,long.MaxValue).Valid&&
                new IslandRange(long.MaxValue-second,long.MaxValue,long.MinValue,long.MaxValue).Target(1,out ticks)&&ticks==long.MaxValue,
                "malformed, unbounded and near-limit timelines cannot overflow");
            var now=DateTimeOffset.Now;var song=ExampleSong();
            var old=UI.Look;var p=new Prefs{Theme=2,MotionLevel=2};UI.ApplyLook(p);
            int jumps=0;long last=-1;
            var face=new IslandFace(null,null,(item,n)=>{jumps++;last=n;});
            try{
                face.UpdateTrack(song);face.Expand(true,false);face.UpdateStatus(now,14,47);
                var bar=face.Seek;
                Check(bar.Interactive&&bar.Begin(.25)&&bar.Preview==58.5&&jumps==0,
                    "seek starts with a local preview only");
                bar.Drag(.75);
                var poll=ExampleSong();poll.Item=song.Item;poll.Position=123;
                face.UpdateTrack(poll);face.UpdateStatus(now,16,48);
                p.Theme=1;UI.ApplyLook(p);
                Check(bar.Dragging&&bar.Preview==175.5&&face.PlayerVisible&&jumps==0,
                    "polls and live theme changes preserve the drag preview");
                bar.Finish(.5);bar.Finish(.6);
                Check(jumps==1&&last==117*second&&!bar.Dragging&&!bar.Preview.HasValue,"release commits precisely once");
                bar.Begin(.2);face.UpdateTrack(ExampleSong());bar.Finish(.3);
                Check(jumps==1&&!bar.Dragging,"identically titled replacement song invalidates a drag");
                bar.Begin(.5);face.SetBusy(true);bar.Finish(.9);
                Check(!bar.Interactive&&!bar.Begin(.6)&&jumps==1,"in-flight command disables seeking");
                face.SetBusy(false);bar.Begin(.6);face.Expand(false,false);bar.Finish(.2);
                Check(jumps==1&&!bar.Dragging,"collapse cancels an unfinished seek");
                face.Expand(true,false);bar.Begin(.4);bar.Drag(Double.NaN);bar.Finish(.8);
                Check(jumps==1&&!bar.Dragging,"invalid pointer input cancels without a command");
                face.ShowStatus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));face.UpdateTrack(poll);
                Check(face.Playing&&!face.PlayerVisible&&face.Expanded&&face.ShowMusic.Visibility==Visibility.Visible,
                    "manual clock panel survives a media poll while the player runs");
                face.ShowMusic.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(face.PlayerVisible&&jumps==1,"returning to player leaves playback untouched");
                face.ShowStatus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));face.Expand(false,false);face.Expand(true,false);
                Check(face.PlayerVisible,"each new expansion returns to automatic panel selection");
                poll.Seek=null;face.UpdateTrack(poll);face.UpdateStatus(now,5,7);
                Check(!bar.Interactive&&bar.Visibility==Visibility.Visible&&!bar.Begin(.42),"read-only duration has no jump action");
                poll.Duration=0;face.UpdateStatus(now,5,7);
                Check(bar.Visibility==Visibility.Collapsed,"unknown duration has no misleading progress");
                Check(IslandFace.HoverDelay(0)==235&&IslandFace.HoverDelay(1)==650&&IslandFace.HoverDelay(2)==0&&
                    Files.Validate(new Prefs{IslandExpandMode=8}).IslandExpandMode==0,"hover, delayed and click-only modes retain compatible defaults");
                var longSong=ExampleSong();longSong.Title=new string('山',256);longSong.Artist=longSong.Title;
                longSong.Duration=359999;longSong.Position=358012;
                longSong.Range=new IslandRange(0,359999*second,0,359999*second);
                face.UpdateTrack(longSong);face.UpdateStatus(now,100,100);
                foreach(int percent in new[]{100,125,150,175,200,225,250,300,350,400}){
                    double scale=percent/100d;
                    VisualTreeHelper.SetRootDpi(face,new DpiScale(scale,scale));
                    Action layout=delegate{face.Measure(new Size(360,172));face.Arrange(new Rect(0,0,360,172));face.UpdateLayout();};
                    layout();
                    Func<FrameworkElement,bool> inside=b=>new Rect(0,0,360,172).Contains(b.TransformToAncestor(face).TransformBounds(new Rect(b.RenderSize)));
                    bool ok=inside(bar)&&bar.ActualWidth>=210&&bar.ActualHeight>=28&&inside(face.ShowStatus)&&inside(face.Pause);
                    face.ShowStatus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();
                    Check(ok&&inside(face.ShowMusic)&&face.ShowMusic.ActualWidth>=65,
                        "seek target and panel controls fit at "+percent+" percent DPI");
                    face.ShowMusic.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }finally{face.Stop();UI.ApplyLook(old);}
        }
        static void ExampleStats(IslandFace face){
            face.SetStats(new IslandStats{Gpu=26,Temperature=48,Download=2.4*1048576,Upload=63488});
        }
        static IslandTrack ExampleSong(){
            var source=new IslandSource(new object(),"星屿电台",true,false,true,true);
            return new IslandTrack{Source=source,Sources=new[]{source},Title="晚风经过海岸",Artist="星屿电台",Playing=true,CanPrevious=true,CanNext=true,CanPause=true,
                Cover=(BitmapSource)SampleIcon(2,true,UI.Star),Position=88,Duration=234,
                Range=new IslandRange(0,234*TimeSpan.TicksPerSecond,0,234*TimeSpan.TicksPerSecond),
                Seek=ticks=>Task.FromResult(true)};
        }
        static void At(Canvas parent,FrameworkElement child,double x,double y){
            Canvas.SetLeft(child,x);Canvas.SetTop(child,y);parent.Children.Add(child);
        }
        static TextBlock Caption(string value,double size,string color,bool bold=false){
            return new TextBlock{Text=value,FontSize=size,FontFamily=UI.Han,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=UI.Paint(UI.Parse(color))};
        }
        static RenderTargetBitmap Snapshot(FrameworkElement root,int w,int h,double scale){
            VisualTreeHelper.SetRootDpi(root,new DpiScale(scale,scale));
            root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
            var result=new RenderTargetBitmap((int)Math.Round(w*scale),(int)Math.Round(h*scale),
                96*scale,96*scale,PixelFormats.Pbgra32);
            result.Render(root);result.Freeze();return result;
        }
        static void IslandSizeComparison(int theme,string name){
            var old=UI.Look;
            UI.ApplyLook(new Prefs{Theme=theme,IslandEnabled=true,MotionLevel=2});
            var output=new System.Drawing.Rectangle(0,0,2560,1440);
            var desktop=new System.Drawing.Rectangle(0,0,2560,1392);
            var board=new Canvas{Width=1024,Height=710,Background=new LinearGradientBrush(
                UI.Parse("#193861"),UI.Parse("#546098"),40)};
            At(board,Caption("灵动岛大小",24,"#FFFFFF",true),42,23);
            At(board,Caption("2560 × 1440    /    Windows 100%    /    "+UI.Themes[theme],14,"#E1EDFF"),654,33);
            var now=new DateTimeOffset(2026,12,29,21,10,5,TimeSpan.FromHours(8));
            var faces=new List<IslandFace>();
            for(int i=0;i<2;i++){
                var size=IslandSize.Bounds(output,desktop,1,0,i==0?100:0);
                double center=i==0?248:745;
                var label=Caption((i==0?"原尺寸  100%":"自动  125%")+"      "+size.Width+" × "+size.Height+" px",16,i==0?"#D4E5FC":"#BEFFF1",true);
                label.Width=444;label.TextAlignment=TextAlignment.Center;At(board,label,center-222,76);
                for(int state=0;state<4;state++){
                    var f=new IslandFace(null,null);faces.Add(f);
                    if(state>=2)f.UpdateTrack(ExampleSong());
                    f.Expand(state%2!=0,false);f.UpdateStatus(now,24,37);ExampleStats(f);
                    var box=new Viewbox{Child=f,Width=size.Width,Height=size.Height,Stretch=Stretch.Uniform};
                    var top=new[]{123,184,414,475}[state];
                    double height=(state%2==0?IslandFace.SmallHeight:IslandFace.FullHeight)*size.Width/IslandFace.FullWidth;
                    double row=state%2==0?48:215;
                    At(board,box,center-size.Width/2d,top+Math.Floor((row-height)/2));
                }
            }
            At(board,new Border{Background=UI.Paint(UI.Parse("#40C5DCF8")),Width=1,Height=598},465,81);
            Save(Snapshot(board,1024,710,1),name);
            foreach(var f in faces)f.Stop();
            UI.ApplyLook(old);
        }
        static void IslandGallery(){
            IslandSizeComparison(5,"island-size");
            IslandSizeComparison(1,"island-size-petal");
            var previous=UI.Look;
            var p=new Prefs{Theme=1,MotionLevel=2,IslandEnabled=true};
            UI.ApplyLook(p);
            var sample=ExampleSong();
            var now=new DateTimeOffset(2026,12,29,20,36,18,TimeSpan.FromHours(8));
            const int width=1152,rowHeight=200,top=114;
            int height=top+UI.Themes.Length*rowHeight+26;
            var board=new Canvas{Width=width,Height=height,Background=new LinearGradientBrush(
                UI.Parse("#151E31"),UI.Parse("#313354"),44)};
            At(board,Caption("星屿桌面   /   灵动岛",26,"#FAFBFF",true),44,20);
            At(board,Caption("v"+Files.Version,14,"#AFBDDF"),1052,32);
            At(board,Caption("主题与收起状态",14,"#BCCAE7",true),49,80);
            At(board,Caption("时钟与系统状态",14,"#BCCAE7",true),370,80);
            At(board,Caption("媒体播放",14,"#BCCAE7",true),752,80);
            var row=new Canvas{Width=width,Height=rowHeight};
            var faces=new List<IslandFace>();
            for(int i=0;i<4;i++){
                var face=new IslandFace(null,null);
                face.UpdateTrack(i==1||i==3?sample:new IslandTrack{CanPlay=true});
                face.Expand(i>=2,false);face.UpdateStatus(now,14,47);ExampleStats(face);
                At(row,face,i<2?8:i==2?370:752,i<2?62+i*54:14);faces.Add(face);
            }
            int index=0;
            foreach(int t in UI.ThemeOrder){
                p.Theme=t;UI.ApplyLook(p);
                var name=Caption(UI.Themes[t],16,"#F9FAFF",true);
                var caption=Caption(UI.ThemeCaptions[t],13,"#C0CBE0");
                At(row,name,52,21);At(row,caption,161,25);
                var line=new Border{Background=UI.Paint(UI.Parse("#27FFFFFF")),Width=width-84,Height=1};
                At(row,line,42,0);
                var shot=Snapshot(row,width,rowHeight,1.5);
                At(board,new Image{Source=shot,Width=width,Height=rowHeight},0,top+index*rowHeight);
                row.Children.Remove(name);row.Children.Remove(caption);row.Children.Remove(line);
                index++;
            }
            foreach(var f in faces)f.Stop();
            Save(Snapshot(board,width,height,1.5),"island-themes");
            Save(Snapshot(board,width,height,1),"island-contact");
            using(var h=new Hub(true){P=p,DesktopHidden=true,Hotkey="Ctrl + Alt + 空格",Ready=true}){
                Populate(h);p.Theme=2;p.Quality=4;UI.ApplyLook(p);
                var w=new Library(h);h.Window=w;
                var root=(FrameworkElement)w.Content;w.Content=null;
                w.Navigate("首页");w.ExampleClock();Save(Paint(root,w.Width,w.Height),"obsidian-home");
                w.Navigate("游戏库");w.ExampleClock();Save(Paint(root,w.Width,w.Height),"obsidian-games");
                w.Navigate("灵动岛");Save(Paint(root,w.Width,w.Height),"obsidian-island");
                var sampleToggle=(Button)LogicalTreeHelper.FindLogicalNode(root,"IslandExampleToggle");
                sampleToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Save(Paint(root,w.Width,w.Height),"obsidian-compact");
                w.TabForTest(1);Save(Paint(root,w.Width,w.Height),"obsidian-settings");
                var dock=new Shelf(h);h.Dock=dock;
                var view=(FrameworkElement)dock.Content;dock.Content=null;dock.RefreshShelf();
                Save(Paint(view,dock.Width,dock.Height),"obsidian-dock");
                p.Theme=1;UI.ApplyLook(p);w.Navigate("灵动岛");Save(Paint(root,w.Width,w.Height),"petal-island");
                foreach(int t in new[]{8,9}){
                    string prefix=t==8?"garden-":"wings-";
                    p.Theme=t;UI.ApplyLook(p);w.Navigate("首页");w.ExampleClock();
                    Save(Paint(root,w.Width,w.Height),prefix+"home");
                    w.Navigate("游戏库");Save(Paint(root,w.Width,w.Height),prefix+"games");
                    w.TabForTest(1);Save(Paint(root,w.Width,w.Height),prefix+"settings");
                    w.TabForTest(3);Save(Paint(root,w.Width,w.Height),prefix+"island");
                    dock.RefreshShelf();Save(Paint(view,dock.Width,dock.Height),prefix+"dock");
                }
                w.EndTest();
            }
            UI.ApplyLook(previous);
            Console.WriteLine("Rendered all island themes, obsidian and illustrated views with synthetic data.");
        }
    }
}
