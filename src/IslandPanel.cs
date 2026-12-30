using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Skin=Xingyu.IslandPalette;

namespace Xingyu {
    sealed partial class IslandFace {
        internal IslandPage Page{get;private set;}
        internal IslandParts Parts=IslandParts.All;
        internal bool Has(IslandParts bit){return (Parts&bit)!=0;}
        internal bool SummaryVisible{get{return Expanded&&Page==IslandPage.Summary&&!PlayerVisible;}}
        internal event Action ViewChanged;
        internal event Action<object> SourceChosen;
        internal Button DevicesButton,SourcesButton,SwitchSource;
        readonly Grid widgets=new Grid{Width=326,Height=74};
        readonly TextBlock gpu=Text(14,Skin.Accent,true,true),heat=Text(13,Skin.Secondary,true,true);
        readonly TextBlock down=Text(12.5,Skin.Text,true,true),up=Text(12.5,Skin.Text,true,true);
        readonly TextBlock miniDate=Text(12.5,Skin.Muted);
        Border cpuTile,ramTile,gpuTile,netTile;
        Grid miniCpu,miniRam;
        readonly Grid listing=new Grid{Width=326,Height=154,Margin=new Thickness(0,8,0,0)};
        readonly TextBlock sourceLabel=Text(12,Skin.Text,true);
        int pageIndex;
        bool deviceFailure,choosing,mediaFailure;
        internal void MediaUnavailable(bool unavailable){
            if(mediaFailure==unavailable)return;
            mediaFailure=unavailable;
            if(Page==IslandPage.Players)RebuildList();
        }
        IslandBattery[] batteries;
        internal bool HasPlayers{get{return track!=null&&track.Sources.Length>0;}}
        internal void ConfigureParts(IslandParts parts){
            if(parts==Parts)return;
            Parts=parts;
            if(Page==IslandPage.Devices&&!Has(IslandParts.Battery)||Page==IslandPage.Players&&!Has(IslandParts.Media)){
                Page=IslandPage.Summary;pageIndex=0;
            }
            if(!Has(IslandParts.Battery))batteries=null;
            Reflow();LayoutFace(false);
        }
        static Visibility VisibleWhen(bool test){return test?Visibility.Visible:Visibility.Collapsed;}
        internal void ShowPage(IslandPage view){
            if(disposed||!Expanded||Seek.Dragging||Page==view||
                view==IslandPage.Devices&&!Has(IslandParts.Battery)||view==IslandPage.Players&&!Has(IslandParts.Media))return;
            Page=view;pageIndex=0;
            RebuildList();LayoutFace(IsLoaded&&IsVisible);
        }
        static readonly string[] units={"B","K","M","G","T"};
        internal static string Speed(double bytes){
            if(bytes<0||Double.IsInfinity(bytes)||Double.IsNaN(bytes))return "—";
            int n=0;
            while(bytes>=1023.5&&n<units.Length-1){bytes/=1024;n++;}
            return bytes.ToString(n>0&&bytes<10?"0.0":"0",CultureInfo.InvariantCulture)+units[n];
        }
        internal void SetStats(IslandStats stats){
            gpu.Text=Percent(stats.Gpu);heat.Text=stats.Temperature<0?"— °C":stats.Temperature+"°C";
            up.Text=Speed(stats.Upload);down.Text=Speed(stats.Download);
            netTile.ToolTip="下载 "+down.Text+"  /  上传 "+up.Text+"   ·   每秒字节数，K、M、G 按 1024 进位";
            gpuTile.ToolTip=Has(IslandParts.Gpu)&&stats.Gpu<0||Has(IslandParts.Temperature)&&stats.Temperature<0?
                "正在采样，或当前显卡未提供该读数":"GPU 最忙引擎占用与显卡温度";
        }
        internal void SetDevices(IslandBattery[] devices,bool failed){
            batteries=devices;deviceFailure=failed;
            if(Page==IslandPage.Devices)RebuildList();
        }
        static Border Card(FrameworkElement inner,Brush surface){
            var tile=Pill(UI.Margin(inner,10,0,10),surface,11);
            tile.BorderBrush=Skin.TileEdge;tile.BorderThickness=new Thickness(1);
            return tile;
        }
        static Border Metric(string name,TextBlock value,Border bar,Brush color,Brush surface){
            var row=UI.Columns(0,-1,0);
            UI.Place(row,Label(name,12,Skin.Muted,true));
            var track=UI.Size(Pill(null,Skin.Rail,1.75),46,3.5);
            UI.Place(row,UI.Center(UI.Layers(track,bar)),1);
            value.FontSize=15;
            UI.Place(row,UI.End(value),2);
            return Card(row,surface);
        }
        void MakeCards(){
            cpuTile=Metric("CPU",cpuDetail,cpuBar,Skin.Accent,Skin.CpuTile);
            ramTile=Metric("内存",ramDetail,ramBar,Skin.Secondary,Skin.RamTile);
            gpuTile=Card(UI.Layers(Label("GPU",12,Skin.Muted,true),UI.End(UI.Row(gpu,UI.Margin(heat,9)))),Skin.Tile);
            var rates=UI.Columns(-1,-1);
            UI.Place(rates,UI.Center(UI.Row(UI.Margin(Glyph("\uE74B",12,Skin.Accent),0,0,4),down)));
            UI.Place(rates,UI.Center(UI.Row(UI.Margin(Glyph("\uE74A",12,Skin.Secondary),0,0,4),up)),1);
            netTile=Card(rates,Skin.Tile);
            SetStats(IslandStats.Unknown);
        }
        void Reflow(){
            bool showCpu=Has(IslandParts.Cpu),showRam=Has(IslandParts.Ram);
            miniCpu.Visibility=VisibleWhen(showCpu);miniRam.Visibility=VisibleWhen(showRam);
            miniDate.Visibility=VisibleWhen(!showCpu&&!showRam);
            mini.Width=70+(showCpu?78:0)+(showRam?76:0)+(!showCpu&&!showRam?100:0);
            DevicesButton.Visibility=VisibleWhen(Has(IslandParts.Battery));
            SourcesButton.Visibility=VisibleWhen(Has(IslandParts.Media)&&!Playing);
            ShowMusic.Visibility=VisibleWhen(Playing);
            gpu.Visibility=VisibleWhen(Has(IslandParts.Gpu));
            heat.Visibility=VisibleWhen(Has(IslandParts.Temperature));
            var cards=new List<Border>();
            if(showCpu)cards.Add(cpuTile);
            if(showRam)cards.Add(ramTile);
            if(Has(IslandParts.Gpu|IslandParts.Temperature))cards.Add(gpuTile);
            if(Has(IslandParts.Network))cards.Add(netTile);
            widgets.Children.Clear();widgets.RowDefinitions.Clear();widgets.ColumnDefinitions.Clear();
            if(cards.Count==0){
                widgets.Children.Add(UI.Center(ActionButton(UI.Row(Glyph(UI.Settings,15,Skin.Accent),
                    UI.Margin(Label("选择要显示的模块",13,Skin.Text,true),7)),"灵动岛设置",delegate{Visit("灵动岛");},196,38,Skin.Tile)));
                return;
            }
            widgets.ColumnDefinitions.Add(new ColumnDefinition());
            widgets.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
            widgets.ColumnDefinitions.Add(new ColumnDefinition());
            widgets.RowDefinitions.Add(new RowDefinition());
            if(cards.Count>2){
                widgets.RowDefinitions.Add(new RowDefinition{Height=new GridLength(6)});
                widgets.RowDefinitions.Add(new RowDefinition());
            }
            for(int i=0;i<cards.Count;i++){
                var card=cards[i];card.Height=cards.Count>2?34:54;
                UI.Place(widgets,card,(i%2)*2,(i/2)*2);
                Grid.SetColumnSpan(card,i%2==0&&i==cards.Count-1?3:1);
            }
        }
        Grid LargeStatus(){
            var panel=UI.Rows(34,6,74,6,32);panel.Width=326;panel.Height=152;panel.Margin=new Thickness(0,9,0,0);
            bigClock.FontSize=23;date.FontSize=11.5;
            var header=UI.Columns(0,-1,0);
            UI.Place(header,bigClock);UI.Place(header,UI.Margin(date,8,4,3),1);
            DevicesButton=ActionButton(UI.Row(Glyph("\uE702",12,Skin.Accent),UI.Margin(Label("外设",12,Skin.Text,true),4)),
                "查看蓝牙外设电量",delegate{ShowPage(IslandPage.Devices);},56,28,Skin.Tile);
            DevicesButton.Name="OpenIslandDevices";
            SourcesButton=ActionButton(UI.Row(Glyph("\uE8D6",12,Skin.Secondary),UI.Margin(Label("音源",12,Skin.Text,true),4)),
                "选择播放器",delegate{ShowPage(IslandPage.Players);},56,28,Skin.Tile);
            SourcesButton.Name="OpenIslandSources";
            ShowMusic=ActionButton(UI.Row(Glyph("\uE8D6",12,Skin.Accent),UI.Margin(Label("播放",12,Skin.Text,true),4)),
                "返回播放面板",delegate{SwitchPanel(false);},66,28,Skin.Tile);
            UI.Place(header,UI.Row(UI.Margin(DevicesButton,0,0,5),UI.Margin(SourcesButton,0,0,5),
                UI.Margin(ShowMusic,0,0,5),Settings()),2);
            UI.Place(panel,header);
            MakeCards();UI.Place(panel,widgets,0,2);
            var actions=UI.Columns(104,8,104,8,102);
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Apps,14,Skin.Accent),0,0,6),Label("应用库",12,Skin.Text)),"打开应用库",delegate{Visit("首页");},104,31,Skin.Tile));
            UI.Place(actions,ActionButton(UI.Row(UI.Margin(Glyph(UI.Game,14,Skin.Secondary),0,0,6),Label("游戏库",12,Skin.Text)),"打开游戏库",delegate{Visit("游戏库");},104,31,Skin.Tile),2);
            Resume=ActionButton(UI.Row(UI.Margin(Glyph(UI.Launch,13,Skin.Accent),0,0,6),Label("继续播放",12,Skin.Text)),"继续播放",delegate{Do(IslandCommand.Play);},102,31,Skin.Tile);
            UI.Place(actions,Resume,4);
            effects=ActionButton(UI.Row(UI.Margin(Glyph("\uE790",13,Skin.Accent),0,0,6),Label("特效",12,Skin.Text)),"特效中心",delegate{Visit("特效中心");},102,31,Skin.Tile);
            UI.Place(actions,effects,4);
            UI.Place(panel,actions,0,4);
            return panel;
        }
        FrameworkElement BatteryRow(IslandBattery device){
            var row=UI.Columns(24,-1,0,50);
            string name=device.Name;
            string glyph=name.IndexOf("mouse",StringComparison.OrdinalIgnoreCase)>=0||name.Contains("鼠标")?"\uE962":
                name.IndexOf("keyboard",StringComparison.OrdinalIgnoreCase)>=0||name.Contains("键盘")?"\uE765":
                name.IndexOf("head",StringComparison.OrdinalIgnoreCase)>=0||name.Contains("耳机")?"\uE7F6":"\uE702";
            UI.Place(row,Glyph(glyph,15,Skin.Accent));
            var text=Label(name,13,Skin.Text,true);text.ToolTip=name;UI.Place(row,text,1);
            if(device.Percent>=0){
                var color=device.Percent<=20?Skin.Secondary:Skin.Accent;
                var fill=LineBar(56*device.Percent/100d,color,6);
                UI.Place(row,UI.Center(UI.Layers(LineBar(56,Skin.Rail,6),fill)),2);
            }
            var value=UI.End(Label(device.Label,13,device.Percent<0?Skin.Muted:Skin.Text,true));
            if(device.Percent<0)value.ToolTip="设备未提供电量，或暂时无法读取";
            UI.Place(row,value,3);
            return Card(row,Skin.Tile);
        }
        bool Selected(IslandSource source){
            return track!=null&&track.Source!=null&&ReferenceEquals(source.Key,track.Source.Key);
        }
        Button SourceRow(IslandSource source,int index){
            var row=UI.Columns(24,-1,0,26);row.Width=302;
            UI.Place(row,Glyph(source.Playing?"\uE995":"\uE8D6",14,source.Playing?Skin.Accent:Skin.Muted));
            int duplicate=track.Sources.Take(index).Count(s=>s.Name==source.Name);
            string name=source.Name+(duplicate>0?" · "+(duplicate+1):"");
            UI.Place(row,Label(name,13,Skin.Text,true),1);
            UI.Place(row,Label(source.Playing?"播放中":source.CanPlay?"已暂停":"仅状态",11.5,Skin.Muted),2);
            if(Selected(source))UI.Place(row,UI.End(Glyph(UI.Check,14,Skin.Accent)),3);
            var choice=ActionButton(row,"选择 "+name,delegate{ChoosePlayer(source.Key);},326,34,Selected(source)?Skin.CpuTile:Skin.Tile);
            choice.Name="IslandSource"+index;choice.IsEnabled=!choosing;
            return choice;
        }
        void ChoosePlayer(object key){
            if(choosing||disposed||Page!=IslandPage.Players||SourceChosen==null||Seek.Dragging)return;
            if(key!=null&&(!HasPlayers||!track.Sources.Any(s=>ReferenceEquals(s.Key,key))))return;
            inspectStatus=false;
            SourceChosen(key);
        }
        internal void Choosing(bool value){
            if(choosing==value)return;
            choosing=value;
            if(Page==IslandPage.Players)RebuildList();
        }
        void TurnPage(int step){
            if(pageIndex+step<0)return;
            pageIndex+=step;
            RebuildList();
        }
        void RebuildList(){
            listing.Children.Clear();
            if(Page==IslandPage.Summary)return;
            bool power=Page==IslandPage.Devices;
            int count=power?(batteries==null?0:batteries.Length):HasPlayers?track.Sources.Length:0;
            int pages=Math.Max(1,(count+2)/3);pageIndex=Math.Min(pages-1,pageIndex);
            var panel=UI.Rows(33,7,34,6,34,6,34);
            var top=UI.Columns(36,-1,0);
            var back=ActionButton(Glyph("\uE72B",15,Skin.Text),"返回",delegate{ShowPage(IslandPage.Summary);},30,28,Skin.Tile);
            back.Name="IslandBack";
            UI.Place(top,back);
            string title=power?"外设电量":"播放器";
            UI.Place(top,Label(title+(count>0?"  ·  "+count:""),15,Skin.Text,true),1);
            var actions=UI.Row();
            if(power)actions.Children.Add(UI.Margin(Label("每 45 秒更新",11,Skin.Muted),0,0,8));
            else{
                bool auto=track==null||!track.Manual;
                var automatic=ActionButton(Label(auto?"自动 ✓":"自动",12,auto?Skin.Accent:Skin.Text,true),
                    "自动跟随正在播放的音乐",delegate{ChoosePlayer(null);},62,28,auto?Skin.CpuTile:Skin.Tile);
                automatic.Name="IslandAutoPlayer";automatic.IsEnabled=!choosing;
                actions.Children.Add(UI.Margin(automatic,0,0,6));
            }
            if(pages>1){
                var prev=ActionButton(Glyph("\uE76B",12,Skin.Text),"上一页",()=>TurnPage(-1),26,26,Skin.Tile);
                var next=ActionButton(Glyph("\uE76C",12,Skin.Text),"下一页",()=>TurnPage(1),26,26,Skin.Tile);
                prev.Name="IslandListPrevious";next.Name="IslandListNext";
                prev.IsEnabled=pageIndex>0;next.IsEnabled=pageIndex+1<pages;
                actions.Children.Add(prev);actions.Children.Add(UI.Margin(Label((pageIndex+1)+"/"+pages,11,Skin.Muted),6,0,6));
                actions.Children.Add(next);
            }else actions.Children.Add(Settings());
            UI.Place(top,actions,2);UI.Place(panel,top);
            if(count==0){
                string main=!power?(mediaFailure?"系统媒体服务暂不可用":"暂无可用播放器"):deviceFailure?"暂时无法读取外设":batteries==null?"正在读取蓝牙设备…":"没有已连接的蓝牙设备";
                string tip=!power?(mediaFailure?"星屿会自动重试，时钟和外设仍可使用":"在支持 Windows 媒体控制的播放器中开始播放"):deviceFailure?"请检查蓝牙状态和访问权限":"只显示已连接的设备";
                var empty=UI.Center(UI.Col(UI.Center(Glyph(power?"\uE702":"\uE8D6",21,Skin.Accent)),
                    UI.Center(UI.Margin(Label(main,13,Skin.Text,true),0,8)),UI.Center(UI.Margin(Label(tip,11.5,Skin.Muted),0,4))));
                UI.Place(panel,empty,0,2);Grid.SetRowSpan(empty,5);
            }
            for(int n=0;n<3&&pageIndex*3+n<count;n++){
                int at=pageIndex*3+n;
                UI.Place(panel,power?BatteryRow(batteries[at]):SourceRow(track.Sources[at],at),0,2+n*2);
            }
            listing.Children.Add(panel);
        }
        static bool SourcesChanged(IslandTrack a,IslandTrack b){
            if(a==null||b==null)return a!=b;
            if(a.Manual!=b.Manual||a.Sources.Length!=b.Sources.Length||
                (a.Source==null?null:a.Source.Key)!=(b.Source==null?null:b.Source.Key))return true;
            for(int i=0;i<a.Sources.Length;i++){
                var x=a.Sources[i];var y=b.Sources[i];
                if(x.Key!=y.Key||x.Playing!=y.Playing||x.CanPlay!=y.CanPlay||x.Name!=y.Name)return true;
            }
            return false;
        }
    }
}
