using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Xingyu {
    sealed partial class Library {
        int settingsTab;
        void OpenSettings(int index){settingsTab=index;Navigate("设置");}
        readonly Dictionary<string,bool> switchState=new Dictionary<string,bool>();
        Button Switch(bool value,string hint,Action click) {
            var track=UI.Box(null,value?"#6288FF":"#3C4C69",12);
            var circle=UI.Box(null,value?"#FFFFFF":"#D1DEF4",9);
            if(value&&UI.Theme==2)circle.Background=UI.Paint(UI.Parse("#111521"));
            circle.Width=circle.Height=16;circle.VerticalAlignment=VerticalAlignment.Center;
            circle.HorizontalAlignment=value?HorizontalAlignment.Right:HorizontalAlignment.Left;
            circle.Margin=new Thickness(3);track.Child=circle;
            var b=UI.Btn(track,click,hint+(value?"  ·  已开启":"  ·  已关闭"));b.Width=44;b.Height=24;
            bool before;
            if(!hub.Demo&&Motion.Full&&switchState.TryGetValue(hint,out before)&&before!=value){
                var shift=new TranslateTransform(value?-20:20,0);circle.RenderTransform=shift;
                Motion.Move(shift,TranslateTransform.XProperty,0,219,true,Motion.Quality==EffectField.HighRefresh?Motion.RateFor(this):0);
            }
            switchState[hint]=value;
            return b;
        }
        Grid SettingRow(string code,string title,string note,FrameworkElement right,TextBlock liveNote=null){
            var row=UI.Columns(40,-1,0);
            var icon=UI.Size(UI.Box(UI.Center(UI.Glyph(code,16,UI.Blue)),null,10),32,32);
            icon.Background=UI.Paint(UI.Alpha(UI.Parse(UI.AccentHex),UI.IsLightPalette?21:47));
            UI.Place(row,UI.Center(icon));
            var detail=UI.Col(UI.T(title,14,UI.White,true));
            if(liveNote!=null||!String.IsNullOrWhiteSpace(note)){
                var info=liveNote??UI.T(note,12,UI.Soft);info.ToolTip=note;
                detail.Children.Add(UI.Margin(info,0,4));
            }
            detail.VerticalAlignment=VerticalAlignment.Center;UI.Place(row,UI.Margin(detail,9,0,12),1);
            if(right!=null)UI.Place(row,UI.End(right),2);
            row.Height=liveNote==null&&String.IsNullOrWhiteSpace(note)?50:60;row.Margin=new Thickness(12,0,18,0);
            return row;
        }
        Border GroupPanel(params UIElement[] rows) {
            var panel=UI.Col();
            foreach(var r in rows)if(r!=null){
                if(panel.Children.Count>0)panel.Children.Add(UI.Margin(UI.Rule(false,"#293C59"),18,0,18));
                panel.Children.Add(r);
            }
            var surface=UI.Box(panel,"#192A44",16,0,"#304260");
            return surface;
        }
        int pinsTab;
        void Pins(){
            var pins=hub.DockSlots;
            var heading=UI.Columns(0,-1,0);
            UI.Place(heading,UI.T("管理启动栏",24.5,UI.White,true));
            var usage=UI.Row(UI.T("已用 "+pins.Count+" / 12",12.5,UI.Soft));
            if(pinsTab==2){
                var undo=UI.IconBtn(UI.Undo,"撤销整理  Ctrl + Z",()=>hub.RestoreDock(false),30);
                var redo=UI.IconBtn(UI.Redo,"重做整理  Ctrl + Y",()=>hub.RestoreDock(true),30);
                undo.Name="UndoDock";redo.Name="RedoDock";
                undo.IsEnabled=hub.CanRestoreDock(false);redo.IsEnabled=hub.CanRestoreDock(true);
                usage.Children.Add(UI.Margin(undo,12,0,2));usage.Children.Add(redo);
            }
            UI.Place(heading,UI.Margin(usage,13,2),1);
            UI.Place(heading,SmallLink("返回设置",()=>OpenSettings(0),UI.Back),2);
            content.Children.Add(UI.Margin(heading,0,2,0,12));
            var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
            for(int i=0;i<3;i++){
                int choice=i;
                var button=Segment(new[]{"外观与交互","音频律动","分组与排序"}[i],pinsTab==i,delegate{pinsTab=choice;Rebuild(false);},
                    new[]{UI.Desktop,"\uE189",UI.Pin}[i]);
                button.Name="DockTab"+i;tabs.Children.Add(button);
            }
            content.Children.Add(UI.Margin(UI.Box(tabs,"#192A44",15,5,"#304260"),0,0,0,15));
            if(pinsTab==1){AudioSettings();return;}
            if(pinsTab==2){PinOrder();return;}
            var options=UI.Row();
            for(int i=0;i<3;i++){
                int size=i;options.Children.Add(Filter(new[]{"紧凑","标准","大图标"}[i],P.Size==i,()=>{P.Size=size;hub.Changed(null);}));
            }
            var gap=UI.Row();
            foreach(int num in new[]{8,18,36,60}){
                int v=num;gap.Children.Add(Filter(num+"",P.Gap==num,()=>{P.Gap=v;hub.Changed(null);}));
            }
            Button monitor=null;
            var screens=System.Windows.Forms.Screen.AllScreens;
            string current=P.Display>=0&&P.Display<screens.Length?"显示器 "+(P.Display+1):"主屏幕";
            monitor=UI.LabelBtn(UI.Down,current,delegate{
                var menu=new ContextMenu();
                screens=System.Windows.Forms.Screen.AllScreens;
                menu.Items.Add(UI.Item("启动栏在主屏幕，应用库跟随指针",UI.Desktop,delegate{P.Display=-1;hub.Changed(null);Fit(true);}));
                for(int i=0;i<screens.Length;i++){
                    int n=i;
                    string title="显示器 "+(n+1)+"   "+screens[n].Bounds.Width+" × "+screens[n].Bounds.Height+"   "+Displays.RefreshLabel(Displays.RefreshRate(screens[n]));
                    menu.Items.Add(UI.Item(title,n==P.Display?UI.Check:UI.Desktop,delegate{P.Display=n;hub.Changed(null);Fit(true);}));
                }
                UI.Open(menu,monitor);
            });
            var panel=GroupPanel(
                SettingRow(UI.Desktop,"显示底部启动栏","仅放在桌面层，其他窗口可正常覆盖",Switch(P.Dock,"显示或收起启动栏",hub.ToggleDock)),
                SettingRow(UI.Apps,"显示文字标签","控制应用库与游戏的文字，关闭后保留图标与悬停提示",Switch(P.DockLabels,"显示启动栏文字",delegate{P.DockLabels=!P.DockLabels;hub.Changed(null);})),
                SettingRow(UI.Desktop,"显示器","自动避让任务栏，断开外接屏后回到主屏幕",monitor),
                SettingRow(UI.Apps,"图标大小","调整整条启动栏的尺寸",options),
                SettingRow(UI.Sort,"底部间距","设置启动栏与任务栏之间的间距",gap));
            content.Children.Add(panel);
            Button play=null;
            string[] playStyles={"关闭","极光涟漪","星光爆发","樱花飘舞","惊喜轮换"};
            play=UI.LabelBtn(UI.Down,playStyles[Math.Max(0,Math.Min(4,P.DockPlayStyle))],delegate{
                var m=new ContextMenu();
                for(int i=0;i<playStyles.Length;i++){
                    int n=i;m.Items.Add(UI.Item(playStyles[n],P.DockPlayStyle==n?UI.Check:null,delegate{P.DockPlayStyle=n;hub.Changed(null);}));
                }
                UI.Open(m,play);
            });
            content.Children.Add(UI.Margin(GroupPanel(
                SettingRow(UI.Star,"启动栏趣味动效","悬停微光、按下粒子与弹跳，随动效总开关暂停",play),
                SettingRow(UI.Star,"动效强度","只作用于启动栏，不启用全屏特效",RangeControl("启动栏趣味强度",P.DockPlayStrength,0,100,v=>{P.DockPlayStrength=v;QueueLook();}," %")),
                SettingRow(UI.Launch,"动效预览","三处同时播放当前风格",UI.LabelBtn(UI.Launch,"播放预览",delegate{if(hub.Dock!=null)hub.Dock.PreviewPlay();}))),0,12,0,0));
        }
        void AudioSettings(){
            var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,14)};
            var demo=new double[SpectrumAnalyzer.Bands];
            for(int j=0;j<demo.Length;j++)demo[j]=.20+.42*Math.Pow(Math.Sin(j*.226+.48),2)+.27*Math.Pow(Math.Sin(j*.61),2);
            var samples=new List<AudioStrip>();
            Action sync=delegate{
                for(int i=0;i<samples.Count;i++){
                    var spectrum=samples[i];
                    spectrum.Width=238*P.AudioWidth/100d;spectrum.Height=Math.Max(14,P.AudioHeight*.87);
                    spectrum.Configure(i,P.AudioSensitivity,P.AudioCycle);spectrum.ShowLevels(demo,true);
                }
            };
            string[] labels={"晶透","镜像","彩虹"};
            for(int i=0;i<3;i++){
                int n=i;bool on=P.AudioStyle==i;
                var spectrum=new AudioStrip{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                samples.Add(spectrum);
                var stage=UI.Box(spectrum,null,10);stage.Height=82;
                stage.Background=new LinearGradientBrush(UI.Parse("#0D1B36"),UI.Parse("#273157"),24);
                var label=UI.Center(UI.Row(on?UI.Margin(UI.G(UI.Check,13,UI.Blue),0,0,6):null,UI.T(labels[n],13,on?UI.Blue:UI.Ink,true)));
                var b=UI.Btn(UI.Col(stage,UI.Margin(label,0,7,0,2)),delegate{P.AudioStyle=n;hub.Changed(null);},labels[i]+"律动条","#192A44");
                b.Name="AudioStyle"+i;b.Padding=new Thickness(7);
                b.BorderBrush=on?UI.Paint(UI.Parse(UI.AccentHex)):UI.B("#304260");
                row.Children.Add(UI.Margin(b,5,0,5));
            }
            sync();content.Children.Add(row);
            content.Children.Add(GroupPanel(
                SettingRow("\uE189","显示音频律动条","播放时显示 48 段律动，静音自动隐藏",Switch(P.AudioBars,"显示音频律动条",delegate{P.AudioBars=!P.AudioBars;hub.Changed(null);})),
                SettingRow("\uE790","循环变色","播放时在所选配色内流动，静音时停住",Switch(P.AudioCycle,"循环变色",delegate{P.AudioCycle=!P.AudioCycle;hub.Changed(null);})),
                SettingRow("\uE189","真实频谱优先","壁纸运行时仍显示真实频谱；若声音断续，请关闭",Switch(P.AudioTrueSpectrum,"真实频谱优先",delegate{P.AudioTrueSpectrum=!P.AudioTrueSpectrum;hub.Changed(null);})),
                SettingRow(UI.Apps,"律动条高度","自动留出空间，避免遮挡启动栏图标",RangeControl("律动条高度",P.AudioHeight,18,80,v=>{P.AudioHeight=v;sync();QueueLook();}," px")),
                SettingRow(UI.Sort,"律动条宽度","相对于玻璃启动栏的宽度",RangeControl("律动条宽度",P.AudioWidth,35,100,v=>{P.AudioWidth=v;sync();QueueLook();})),
                SettingRow(UI.Refresh,"律动灵敏度","放大或减弱频谱反应",RangeControl("律动灵敏度",P.AudioSensitivity,50,200,v=>{P.AudioSensitivity=v;sync();QueueLook();}))));
            content.Children.Add(UI.Margin(UI.T("预览使用示例数据。默认检测 Wallpaper Engine 时只读输出电平；开启真实频谱优先后读取本机回环频谱。若壁纸声音断续，关闭此选项。不录音、不使用麦克风。",12,UI.Soft),2,12));
        }
        internal static string LoginNote(LoginMode mode){
            if(mode==LoginMode.Priority)return "当前用户登录时触发，无额外延迟，主程序使用高优先级";
            if(mode==LoginMode.Compatible)return "使用启动文件夹，启动后切换高优先级，顺序由 Windows 决定";
            return "普通启动使用启动文件夹，优先启动使用当前用户的登录任务";
        }
        bool ConfirmLoginRegistration(){
            return Prompt.Confirm(this,"允许登记登录任务？",
                "Windows 拒绝了普通注册。继续后将请求一次管理员授权，只为当前账户登记星屿桌面的登录任务。",
                "请使用当前账户确认。登记完成后授权进程立即退出，日常启动仍使用普通权限。取消会保留原设置，也可选择「兼容启动」。",
                "继续授权",false);
        }
        UIElement LoginSetting(){
            LoginMode current=hub.Demo?LoginMode.Normal:Startup.Mode;
            string[] labels={"关闭","普通启动","优先启动","兼容启动"};
            Button pick=null;
            pick=UI.LabelBtn(UI.Down,labels[(int)current],delegate{
                if(hub.Demo||Startup.Changing)return;
                var menu=new ContextMenu();
                foreach(LoginMode choice in Enum.GetValues(typeof(LoginMode))){
                    LoginMode mode=choice;
                    menu.Items.Add(UI.Item(labels[(int)mode],mode==current?UI.Check:null,async delegate{
                        if(Startup.Changing)return;
                        pick.IsEnabled=false;
                        try{
                            bool changed=await Startup.Select(mode,ConfirmLoginRegistration);
                            if(hub.Ending)return;
                            Rebuild(true);
                            if(!changed)Toast("已取消授权，保留原设置。也可选择「兼容启动」");
                            else if(!LoginTask.SetProcessPriority(Startup.High(mode)))
                                Toast("已保存启动方式，当前进程优先级未能切换");
                            else if(mode==LoginMode.Compatible)Toast("已使用启动文件夹，登录顺序由 Windows 决定");
                        }
                        catch(Exception ex){
                            Files.Log("登录时启动",ex);Rebuild(true);
                            Toast(ex is IOException?ex.Message:"启动项未能切换，请检查 Windows 任务计划程序和启动应用");
                        }finally{pick.IsEnabled=true;}
                    }));
                }
                UI.Open(menu,pick);
            });
            pick.Name="LoginModePicker";
            return SettingRow("\uE945","登录时启动",LoginNote(current),pick);
        }
        TextBlock releaseState;
        Button releaseCheck;
        internal void RefreshReleaseStatus(){
            if(page!="设置"||releaseState==null||releaseCheck==null)return;
            bool busy=hub.Updates!=null&&hub.Updates.Busy;
            releaseState.Text=ReleaseChecker.Status(P,busy);
            releaseState.ToolTip=releaseState.Text;
            releaseCheck.IsEnabled=!busy&&!hub.Demo;
        }
        void ReleaseSettings(){
            Section("版本与更新",null,0,6);
            releaseState=UI.T(ReleaseChecker.Status(P,hub.Updates!=null&&hub.Updates.Busy),12,UI.Soft);
            releaseState.TextWrapping=TextWrapping.Wrap;
            releaseCheck=UI.LabelBtn(UI.Refresh,"立即检查",delegate{if(hub.Updates!=null)hub.Updates.Check(true);});
            releaseCheck.IsEnabled=!hub.Demo&&(hub.Updates==null||!hub.Updates.Busy);
            var actions=UI.Row(releaseCheck,UI.Margin(UI.LabelBtn(UI.External,"查看发布",hub.OpenReleasePage),7));
            var row=UI.Rows(52);row.Margin=new Thickness(17,0,17,0);row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            UI.Place(row,releaseState);UI.Place(row,actions,1);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Refresh,"自动检查更新","每天最多自动查询一次 GitHub 正式版",Switch(P.AutoUpdateCheck,"自动检查更新",delegate{
                    P.AutoUpdateCheck=!P.AutoUpdateCheck;hub.Save();Rebuild(true);if(P.AutoUpdateCheck&&hub.Updates!=null)hub.Updates.Check(false);
                })),
                SettingRow(UI.Info,"当前版本","星屿桌面 "+Files.Version+"  ·  仅提示可用更新，手动下载安装",UI.Tag("Windows x64",UI.Blue)),
                row));
        }
        Action refreshIslandScale;
        static void ScaleIslandExamples(Panel examples,int percent){
            foreach(Viewbox box in examples.Children)box.Width=400d*percent/IslandSize.Max;
        }
        Grid IslandScaleSetting(Panel examples){
            var note=UI.T("",12,UI.Soft);note.Name="IslandDimensions";
            var slider=new Slider{Name="IslandScaleSlider",Minimum=IslandSize.Min,Maximum=IslandSize.Max,
                TickFrequency=5,SmallChange=5,LargeChange=10,Width=169,Height=26,
                IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Cursor=Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(slider,"灵动岛大小（百分比）");
            var value=UI.Num("",12.5,UI.Blue,true);value.Width=52;value.TextAlignment=TextAlignment.Right;
            var label=UI.T("",12.5,UI.Blue,true);
            bool syncing=false;
            var save=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
            save.Tick+=delegate{save.Stop();hub.Save();};
            Action<int> apply=delegate(int choice){
                if(syncing||P.IslandScale==choice)return;
                P.IslandScale=choice;
                if(hub.Island!=null)hub.Island.Reposition();
                if(refreshIslandScale!=null)refreshIslandScale();
                save.Stop();save.Start();
            };
            var automatic=UI.Btn(UI.Center(label),()=>apply(0),"根据屏幕分辨率和 Windows 缩放自动调整");
            automatic.Name="IslandScaleAuto";automatic.Width=82;automatic.Height=30;
            refreshIslandScale=delegate{
                var screen=Displays.ScreenFor(P.Display,false);
                double dpi=Displays.Scale(screen);
                int percent=IslandSize.Percent(screen.Bounds,dpi,P.IslandScale);
                var bounds=IslandSize.Bounds(screen.Bounds,screen.WorkingArea,dpi,P.IslandSide,P.IslandScale);
                syncing=true;slider.Value=percent;syncing=false;value.Text=percent+"%";
                bool auto=P.IslandScale==0;
                label.Text=auto?"自动":"恢复自动";
                automatic.BorderBrush=UI.B(auto?UI.Blue:"#304260");
                automatic.Background=UI.Paint(UI.Alpha(UI.Parse(UI.AccentHex),auto?(UI.IsLightPalette?24:56):0));
                note.Text=(auto?"跟随屏幕":"手动大小")+"   ·   展开 "+bounds.Width+" × "+bounds.Height+" 像素";
                // Both examples share one reference scale so their relative sizes match the desktop.
                ScaleIslandExamples(examples,percent);
            };
            slider.ValueChanged+=delegate{apply((int)Math.Round(slider.Value));};
            refreshIslandScale();
            return SettingRow("\uE740","灵动岛大小","拖动可调整整个灵动岛。100% 保留原始大小，自动模式会计入系统缩放。",
                UI.Row(UI.Margin(automatic,0,0,16),slider,value),note);
        }
        bool islandModulesPage;
        Grid IslandOption(string id,string symbol,string title,string tip,bool enabled,Action apply){
            var toggle=Switch(enabled,title,delegate{apply();hub.Changed(null);});
            toggle.Name="IslandModule"+id;
            var row=SettingRow(symbol,title,tip,toggle);row.Height=68;
            return row;
        }
        void IslandOptions(){
            var cpu=IslandOption("Cpu","\uE950","CPU 占用","在时钟和概览中显示处理器负载",P.IslandCpu,()=>P.IslandCpu=!P.IslandCpu);
            var memory=IslandOption("Ram","\uE964","内存占用","显示当前物理内存使用率",P.IslandRam,()=>P.IslandRam=!P.IslandRam);
            var load=IslandOption("Gpu","\uE7F4","GPU 占用","显示显卡最繁忙引擎的使用率",P.IslandGpu,()=>P.IslandGpu=!P.IslandGpu);
            var heat=IslandOption("Temperature","\uE9CA","显卡温度","依赖显卡驱动，无传感器时显示短横线",P.IslandTemperature,()=>P.IslandTemperature=!P.IslandTemperature);
            var net=IslandOption("Network","\uE839","网络上下行","显示每秒下载与上传量，优先合计物理网卡",P.IslandNetwork,()=>P.IslandNetwork=!P.IslandNetwork);
            var battery=IslandOption("Battery","\uE702","外设电量","外设页每 45 秒读取已连接的蓝牙设备",P.IslandBattery,()=>P.IslandBattery=!P.IslandBattery);
            var pair=UI.Columns(-1,12,-1);
            UI.Place(pair,GroupPanel(cpu,load,net));
            UI.Place(pair,GroupPanel(memory,heat,battery),2);
            content.Children.Add(pair);
            content.Children.Add(UI.Margin(UI.T("收起后暂停显卡、网络和外设采样。全屏或锁屏时暂停全部采样。外设无电量数据时显示「未知」。",12,UI.Soft),2,13));
        }
        void IslandSettings(){
            var shade=UI.Parse(UI.Illustrated(P.Theme)?"#16FFFFFF":P.Theme==2?"#160D121D":P.Theme==1?"#4FA34B68":P.Theme==0?"#28C98D82":"#38173250");
            var veil=new Border{CornerRadius=new CornerRadius(16),Background=UI.Paint(shade)};
            var stage=UI.Layers(new Horizon{IslandPreview=true},veil);
            stage.Height=202;stage.ClipToBounds=true;
            var examples=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,IsHitTestVisible=false};
            for(int i=0;i<2;i++){
                var face=new IslandFace(null,null){IsHitTestVisible=false,Focusable=false,
                    RenderTransform=new TranslateTransform(),Name=i==0?"IslandExampleClock":"IslandExamplePlayer"};
                face.ConfigureParts(IslandModules.Parts(P));
                var demoPlayer=new IslandSource(new object(),"星屿电台",true,false,true,true);
                if(i==1)face.UpdateTrack(new IslandTrack{Source=demoPlayer,Sources=new[]{demoPlayer,new IslandSource(new object(),"音乐播放器",false,true)},Title="晚风经过海岸",Artist="星屿电台",Playing=true,
                    CanNext=true,CanPause=true,CanPrevious=true,Duration=240,Position=98,
                    Range=new IslandRange(0,240*TimeSpan.TicksPerSecond,0,240*TimeSpan.TicksPerSecond)});
                KeyboardNavigation.SetTabNavigation(face,KeyboardNavigationMode.None);
                face.Expand(true,false);face.UpdateStatus(new DateTimeOffset(2026,8,12,20,36,0,TimeSpan.FromHours(8)),14,47);
                face.SetStats(new IslandStats{Gpu=26,Temperature=48,Download=2.4*1048576,Upload=63488});
                if(islandModulesPage&&i==1&&P.IslandBattery){
                    face.SetDevices(new[]{new IslandBattery("示例鼠标",82),new IslandBattery("示例键盘",-1),new IslandBattery("示例耳机",36)},false);
                    face.ShowPage(IslandPage.Devices);
                }
                face.Unloaded+=delegate{face.Stop();};
                examples.Children.Add(new Viewbox{Child=face,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false});
            }
            stage.Children.Add(examples);content.Children.Add(stage);
            bool expanded=true;
            var text=UI.T("预览收起",12.5,UI.Blue);
            var preview=UI.Btn(UI.Center(UI.Row(UI.Margin(UI.G(UI.Eye,14,UI.Blue),0,0,6),text)),delegate{
                expanded=!expanded;text.Text=expanded?"预览收起":"预览展开";
                foreach(Viewbox box in examples.Children){
                    var face=(IslandFace)box.Child;
                    face.Expand(expanded);
                    if(expanded&&islandModulesPage&&P.IslandBattery&&face.Name=="IslandExamplePlayer")face.ShowPage(IslandPage.Devices);
                    Motion.Move((TranslateTransform)face.RenderTransform,TranslateTransform.YProperty,
                        expanded?0:67,200,false,Motion.Quality==EffectField.HighRefresh?Motion.RateFor(this):0);
                }
            },"切换灵动岛示例的收起和展开状态");
            preview.Name="IslandExampleToggle";preview.Width=92;preview.Height=28;
            var look=SmallLink("当前主题 · "+UI.Themes[P.Theme],()=>OpenSettings(1));
            look.Name="IslandThemeLink";
            var modules=SmallLink(islandModulesPage?"返回基本设置":"显示模块",delegate{islandModulesPage=!islandModulesPage;Rebuild(false);},islandModulesPage?"\uE72B":UI.Arrow);
            modules.Name="IslandModulePage";
            Section(islandModulesPage?"显示模块":"灵动岛 2.0",
                UI.Row(UI.Margin(UI.T("上方为示例数据",12,UI.Soft),0,0,8),preview,UI.Margin(UI.Size(UI.Rule(true,"#293C59"),1,15),7,0,7),
                    look,UI.Margin(UI.Size(UI.Rule(true,"#293C59"),1,15),7,0,7),modules),8,6);
            if(islandModulesPage){
                refreshIslandScale=delegate{
                    var screen=Displays.ScreenFor(P.Display,false);
                    ScaleIslandExamples(examples,IslandSize.Percent(screen.Bounds,Displays.Scale(screen),P.IslandScale));
                };
                refreshIslandScale();IslandOptions();return;
            }
            var toggle=Switch(P.IslandEnabled,"显示灵动岛",hub.ToggleIsland);
            toggle.Name="IslandSwitch";
            var side=UI.Row();var expand=UI.Row();
            var labels=new[]{"居中","左侧","右侧"};
            var methods=new[]{"悬停","延迟悬停","仅单击"};
            for(int i=0;i<labels.Length;i++){
                int pick=i;
                side.Children.Add(Filter(labels[i],P.IslandSide==i,delegate{P.IslandSide=pick;hub.Changed(null);}));
                var choice=Filter(methods[i],P.IslandExpandMode==i,delegate{P.IslandExpandMode=pick;hub.Changed(null);});
                choice.Name="IslandExpand"+pick;
                expand.Children.Add(choice);
            }
            var rows=new Grid[]{
                SettingRow(UI.Clock,"显示灵动岛","展开查看系统和外设。右键暂隐 10 秒，全屏自动隐藏",toggle),
                IslandScaleSetting(examples),
                SettingRow("\uE8D6","智能切换媒体","点播放器名称可切换音源，点时钟查看概览，拖动进度条可跳转",
                    Switch(P.IslandMedia,"智能切换媒体",delegate{P.IslandMedia=!P.IslandMedia;hub.Changed(null); })),
                SettingRow("\uE7C9","展开方式","延迟悬停需停留 0.65 秒。移出后自动收起",expand),
                SettingRow(UI.Desktop,"顶部位置","跟随启动栏所选的显示器",side)};
            foreach(var row in rows)row.Height=52;
            content.Children.Add(GroupPanel(rows));
        }
        static readonly string[] SettingTitles={"常用设置","主题外观","启动与动效","灵动岛","应用管理","关于与维护"};
        static readonly string[] SettingIcons={UI.Settings,"\uE790",UI.Launch,UI.Clock,UI.Apps,UI.Info};
        void Settings(){
            releaseState=null;releaseCheck=null;
            var header=UI.Columns(0,-1,0);
            UI.Place(header,UI.T("设置",24.5,UI.White,true));
            UI.Place(header,UI.Margin(UI.T("v"+Files.Version,13,UI.Soft),12,6),1);
            UI.Place(header,UI.Row(UI.Glyph(UI.Check,13,UI.Mint),UI.Margin(UI.T("更改自动保存在本机",12,UI.Soft),7)),2);
            content.Children.Add(UI.Margin(header,0,2,0,12));
            var menu=new System.Windows.Controls.Primitives.UniformGrid{Columns=SettingTitles.Length};
            for(int i=0;i<SettingTitles.Length;i++){
                int n=i;
                var tab=Segment(SettingTitles[i],settingsTab==i,delegate{
                    if(settingsTab==n)return;
                    settingsTab=n;Rebuild(false);
                },SettingIcons[i]);
                tab.Name="SettingTab"+n;tab.Padding=new Thickness(4,0,4,0);
                menu.Children.Add(UI.Margin(tab,2,0,2));
            }
            content.Children.Add(UI.Margin(UI.Box(menu,"#192A44",15,5,"#304260"),0,0,0,16));
            if(settingsTab==1)Appearance();
            else if(settingsTab==2)MotionSettings();
            else if(settingsTab==3)IslandSettings();
            else if(settingsTab==4)AppSettings();
            else if(settingsTab==5)Maintenance();
            else CommonSettings();
        }
        Button ShortcutCard(FrameworkElement graphic,string caption,string value,string detail,Action click){
            var row=UI.Columns(116,-1,22);
            UI.Place(row,graphic);
            var info=UI.Col(UI.T(caption,12,UI.Soft,true),UI.Margin(UI.T(value,18,UI.White,true),0,4,0,5),UI.T(detail,12,UI.Soft));
            info.VerticalAlignment=VerticalAlignment.Center;UI.Place(row,UI.Margin(info,16,0,6),1);
            UI.Place(row,UI.Glyph(UI.Arrow,14,UI.Blue),2);
            var b=UI.Btn(row,click,caption+" · "+value,"#192A44");
            b.Height=109;b.Padding=new Thickness(12,0,13,0);b.BorderBrush=UI.B("#304260");
            return b;
        }
        void CommonSettings(){
            var pair=UI.Columns(-1,12,-1);
            var themeArt=new Swatch{Scheme=P.Theme,Height=83};
            UI.Place(pair,ShortcutCard(themeArt,"当前主题",UI.Themes[P.Theme],P.RandomThemeOnLogin?"每次登录随机切换":"自定义配色与玻璃质感",()=>OpenSettings(1)));
            refreshBadge=UI.T("",16,UI.White,true);refreshBadge.Foreground=Brushes.White;
            var overlay=UI.Box(refreshBadge,null,8,5);overlay.Background=UI.Paint(UI.Parse("#A70B1635"));
            UpdateRate();
            var rateCard=UI.Layers(new SceneArt(1,true){Height=83},UI.Center(overlay));
            string mode=P.Quality==0||P.MotionLevel==2?"动画已关闭":P.MotionLevel==1?"轻柔动画":"自动高刷";
            string refresh=P.Quality>0&&P.MotionLevel==0?"跟随屏幕，最高 "+EffectField.MaxFps+" FPS":"已暂停桌面动效";
            UI.Place(pair,ShortcutCard(rateCard,"特效中心",mode,refresh,()=>Navigate("特效中心")),2);
            content.Children.Add(pair);
            Section("系统与启动",null,13,6);
            var hide=Switch(P.HideOnLaunch,"启动应用后自动收起",delegate{P.HideOnLaunch=!P.HideOnLaunch;hub.Save();Rebuild(true);});
            hide.Name="HideOnLaunchSwitch";
            content.Children.Add(GroupPanel(LoginSetting(),
                SettingRow(UI.Launch,"启动应用后收起应用库","成功打开应用后自动收起窗口，保留启动栏和后台服务",hide),
                SettingRow("\uE765","全局快捷键",P.HotKey?hub.Hotkey==""?"快捷键被其他程序占用":hub.Hotkey+"    打开或收起应用库":"已关闭",
                    Switch(P.HotKey,"切换快捷键",delegate{P.HotKey=!P.HotKey;hub.Register();hub.Changed(null);}))));
            Section("桌面布局",WidgetLink(),13,6);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Desktop,"清爽模式","隐藏桌面图标，保留原壁纸、文件和快捷方式",Switch(hub.DesktopHidden,"切换桌面图标显示",delegate{
                    if(!hub.DesktopHidden&&!P.Dock){P.Dock=true;hub.Reload();}
                    hub.ToggleDesktop();
                })),
                SettingRow(UI.Pin,"底部启动栏",(P.Dock?"已开启":"已收起")+"   ·   "+hub.DockSlots.Count+" 个固定入口   ·   图标大小、悬停动画与音频律动",SmallLink("管理启动栏",()=>Navigate("启动栏")))));
            if(!String.IsNullOrWhiteSpace(hub.LastWarning))content.Children.Add(UI.Margin(UI.T(hub.LastWarning,12,UI.Yellow),2,9));
        }
        void AppSettings(){
            var top=UI.Columns(-1,0);
            var count=hub.Visible.Count();
            var status=UI.Col(UI.T("应用与游戏",18,UI.White,true),
                UI.Margin(UI.T("已收录 "+count+" 个可用入口   ·   "+hub.Data.Installed.Count+" 条安装记录",12.5,UI.Soft),0,6));
            UI.Place(top,status);UI.Place(top,UI.End(UI.LabelBtn(UI.Refresh,"立即同步",delegate{if(!hub.Demo)hub.Sync.Run(true);},true)),1);
            content.Children.Add(UI.Box(top,"#192A44",15,19,"#304260"));
            Section("发现与整理",null,14,7);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Refresh,"自动同步","监听目录和安装记录的变化，每 "+Refresh.ReviewMinutes+" 分钟完整校验",Switch(P.AutoSync,"自动同步",delegate{
                    P.AutoSync=!P.AutoSync;
                    hub.Changed(null);if(!hub.Demo){hub.Sync.Configure();if(P.AutoSync)hub.Sync.Run(true);}
                })),
                SettingRow(UI.Folder,"扫描目录","识别开始菜单、桌面、商店、游戏库和自选目录",SmallLink("管理目录",()=>Navigate("扫描目录"))),
                SettingRow(UI.Apps,"自定义分类","手动调整的分类会在后续同步时保留",SmallLink("管理分类",()=>Navigate("分类管理"))),
                SettingRow(UI.Hide,"隐藏的应用","已隐藏 "+hub.Data.Entries.Count(e=>!e.Visible(P))+" 个入口，单击即可恢复",SmallLink("查看",()=>Navigate("已隐藏"))),
                SettingRow(UI.List,"安装清单","按名称、版本或发布者搜索",SmallLink("查看清单",()=>Navigate("安装清单")))));
            if(hub.Data.Issues.Count>0)content.Children.Add(UI.Margin(UI.T("同步遇到 "+hub.Data.Issues.Count+" 个问题，可在扫描目录中查看。",12,UI.Yellow),2,12));
        }
        Button ProfileAction(string name,string label,string glyph,Action callback,bool primary=false){
            var b=UI.LabelBtn(glyph,label,callback,primary);b.Name=name;b.IsEnabled=!hub.Demo;return b;
        }
        void ExportAppearance(){
            if(hub.Demo)return;
            var dialog=new Microsoft.Win32.SaveFileDialog{Title="导出星屿外观配置",Filter="星屿外观配置|*.xingyu.json",
                DefaultExt=PortableSettings.Extension,AddExtension=true,OverwritePrompt=true,
                FileName="星屿外观-"+DateTime.Now.ToString("yyyyMMdd")};
            if(dialog.ShowDialog(this)!=true)return;
            try{PortableSettings.Export(dialog.FileName,P);Toast("外观配置已导出，可在另一台电脑导入");}
            catch(Exception ex){Files.Log("导出外观",ex);Toast("未能导出外观配置："+(ex is IOException?ex.Message:"请确认保存位置可写"));}
        }
        void ImportAppearance(bool undo){
            if(hub.Demo)return;
            string path=undo?PortableSettings.LatestBackup():null;
            if(!undo){
                var dialog=new Microsoft.Win32.OpenFileDialog{Title="导入星屿外观配置",Filter="星屿外观配置|*.xingyu.json",CheckFileExists=true,Multiselect=false};
                if(dialog.ShowDialog(this)!=true)return;
                path=dialog.FileName;
            }
            if(String.IsNullOrEmpty(path)){Toast("暂无可恢复的外观备份");return;}
            bool persisted=false;
            try{
                Prefs incoming=PortableSettings.Load(path);
                string title=undo?"恢复上一次外观":"导入外观配置";
                string detail="主题："+UI.Themes[incoming.Theme]+"   ·   动效："+(incoming.Quality==0||incoming.MotionLevel==2?"关闭":"开启")+
                    "   ·   灵动岛："+(incoming.IslandEnabled?"开启":"关闭")+"\n原外观会自动备份，本机应用、固定入口、扫描路径与系统启动设置不变。";
                if(!Prompt.Confirm(this,title,"将替换当前主题、动效、音频律动和灵动岛等便携外观设置。",detail,undo?"恢复":"应用配置",false))return;
                Prefs next;
                if(!PortableSettings.Apply(P,incoming,BootTheme.CurrentLoginKey(),out next)){Toast("配置未能保存，原外观未更改");return;}
                hub.P=next;persisted=true;
                UI.ApplyLook(P);
                if(hub.Air!=null)hub.Air.Configure();
                hub.Reload();
                Toast(undo?"已恢复外观配置":"外观配置已应用");
            }catch(Exception ex){Files.Log("导入外观",ex);Toast(persisted?"配置已保存，部分窗口刷新失败，重新打开星屿桌面即可应用":ex is InvalidDataException?ex.Message:"无法读取或保存该外观配置，原设置未更改");}
        }
        bool appearanceBackupOpen;
        void AppearanceBackupSettings(){
            var back=SmallLink("返回维护",delegate{appearanceBackupOpen=false;Rebuild(false);},UI.Back);back.Name="CloseAppearanceBackup";
            Section("外观备份与迁移",back,0,8);
            var export=ProfileAction("ExportAppearance","导出配置",UI.External,ExportAppearance,true);
            var import=ProfileAction("ImportAppearance","导入配置",UI.Folder,()=>ImportAppearance(false));
            var undo=ProfileAction("UndoAppearance","恢复上次",UI.Back,()=>ImportAppearance(true));
            undo.IsEnabled=!hub.Demo&&PortableSettings.LatestBackup()!=null;
            content.Children.Add(GroupPanel(
                SettingRow(UI.External,"导出便携配置","保存 .xingyu.json 文件，可在另一台电脑使用",export),
                SettingRow(UI.Folder,"导入便携配置","确认后即时应用新外观，并自动备份原配置",import),
                SettingRow(UI.Back,"恢复导入前外观","导入或恢复时会保留上一个外观检查点",undo)));
            content.Children.Add(UI.Margin(UI.T("包含十套主题的独立材质及配色、动效、粒子、律动条、启动栏布局和灵动岛。",13,UI.Soft),2,12));
            content.Children.Add(UI.Margin(UI.T("本机应用列表、固定入口、收藏、扫描路径、使用历史、显示器和系统设置不会随配置迁移。",12,UI.Soft),2,10));
        }
        void Maintenance(){
            if(appearanceBackupOpen){AppearanceBackupSettings();return;}
            ReleaseSettings();
            Section("本机文件",null,14,6);
            var migration=UI.LabelBtn(UI.External,"外观迁移",delegate{appearanceBackupOpen=true;Rebuild(false);},true);
            migration.Name="OpenAppearanceBackup";
            var dirs=UI.Row(UI.LabelBtn(UI.Folder,"程序目录",()=>hub.OpenFolder(Path.GetDirectoryName(Files.Self))),
                UI.Margin(UI.LabelBtn(UI.Folder,"本机数据",()=>hub.OpenFolder(Files.Data)),8),UI.Margin(migration,8));
            content.Children.Add(GroupPanel(SettingRow(UI.Folder,"存储与备份","在不同电脑之间迁移自己的外观配置",dirs)));
            Section("退出与恢复",null,14,6);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Close,"退出星屿桌面","恢复原图标，保留自启和清爽模式偏好",SmallLink("退出",()=>hub.Quit(false))),
                SettingRow(UI.Back,"恢复原桌面","显示原图标、关闭启动栏并停用登录自启，保留收藏与分类",UI.LabelBtn(null,"恢复并退出",delegate{hub.Quit(true);}))));
        }
        internal static bool ReplaceManual(List<string> paths,string previous,string choice){
            int at=paths.IndexOf(previous);
            if(at<0||!Files.LocalPath(choice)||!File.Exists(choice)||paths.Contains(choice,StringComparer.OrdinalIgnoreCase))return false;
            string target=choice.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)?Startup.Target(choice):choice;
            if(!Files.LocalPath(target)||!File.Exists(target)||!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return false;
            paths[at]=choice;return true;
        }
        void Relink(string previous){
            if(hub.Demo)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="应用或快捷方式|*.exe;*.lnk",DereferenceLinks=false,CheckFileExists=true,Title="重新选择「"+Path.GetFileName(previous)+"」的位置"};
            if(dialog.ShowDialog(this)!=true)return;
            var original=new List<string>(P.Manual);
            try{
                if(!ReplaceManual(P.Manual,previous,dialog.FileName)){Toast("请选择其他可用的本机应用或快捷方式");return;}
                if(!Files.Save(P)){P.Manual=original;Toast("暂时无法保存修改，已保留原入口");return;}
                Rebuild(true);hub.Sync.Run(true);
            }catch(Exception ex){Files.Log("重新选择入口",ex);Toast("未能读取新入口，请确认快捷方式有效");}
        }
        void Directories(){
            TitleLine("扫描目录","自动检测本机常用路径。自选目录会在每次同步时一起检查。",SmallLink("返回设置",()=>Navigate("设置"),UI.Back));
            var actions=UI.Row(UI.LabelBtn(UI.Game,"添加游戏目录",()=>hub.ChooseFolder(true),true),UI.Margin(UI.LabelBtn(UI.Folder,"添加软件目录",()=>hub.ChooseFolder(false)),10),UI.Margin(UI.LabelBtn(UI.Plus,"添加单个应用",hub.ChooseFile),10));
            content.Children.Add(actions);
            if(hub.Data.Issues.Count>0)foreach(var issue in hub.Data.Issues)content.Children.Add(UI.Margin(UI.T(issue,13,UI.Yellow),0,11));
            var rows=new List<UIElement>();
            foreach(var group in new[]{P.ExtraGames,P.ExtraTools,P.Manual})
            foreach(string f in group) {
                var source=group;string path=f;
                var button=UI.IconBtn(UI.Close,"取消收录这个自选来源，保留原文件",delegate{source.Remove(path);hub.Save();Rebuild(true);if(!hub.Demo)hub.Sync.Run(true);});
                FrameworkElement action=button;
                if(group==P.Manual&&(!File.Exists(f)||hub.Data.Issues.Any(i=>i.StartsWith("自选入口")&&i.EndsWith(" · "+Path.GetFileName(f),StringComparison.OrdinalIgnoreCase))))
                    action=UI.Row(SmallLink("重新选择",()=>Relink(path),UI.Folder),UI.Margin(button,6));
                rows.Add(SettingRow(group==P.ExtraGames?UI.Game:UI.Folder,group==P.ExtraGames?"游戏目录":group==P.ExtraTools?"软件目录":"手动入口",f,action));
            }
            if(rows.Count>0){Section("自选来源");content.Children.Add(GroupPanel(rows.ToArray()));}
            Section("自动识别的游戏目录");
            var games=hub.Data.GameRoots.Where(f=>!P.ExtraGames.Contains(f)).ToList();
            var tools=hub.Data.SoftwareRoots.Where(f=>!P.ExtraTools.Contains(f)).ToList();
            if(games.Count==0)content.Children.Add(UI.T("暂未发现游戏目录",13,UI.Mute));
            else content.Children.Add(GroupPanel(games.Select(f=>(UIElement)SettingRow(UI.Game,f,"",UI.IconBtn(UI.External,"打开位置",()=>hub.OpenFolder(f)))).ToArray()));
            Section("软件目录");
            if(tools.Count>0)content.Children.Add(GroupPanel(tools.Select(f=>(UIElement)SettingRow(UI.Folder,f,"",UI.IconBtn(UI.External,"打开位置",()=>hub.OpenFolder(f)))).ToArray()));
            Section("系统来源");
            content.Children.Add(GroupPanel(
                SettingRow(UI.Apps,"Windows","当前用户与所有用户的开始菜单、桌面、应用文件夹和安装记录",SmallLink("应用文件夹",()=>hub.Quick("应用文件夹"))),
                SettingRow(UI.Game,"游戏平台","Steam 与 Epic 安装清单、GOG 安装记录、WeGameApps 和 XboxGames",null)
            ));
        }
        void EditGroups(){
            TitleLine("分类管理","默认分类会随新应用自动出现，自建分类可随时修改。",SmallLink("返回设置",()=>Navigate("设置"),UI.Back));
            content.Children.Add(UI.Row(UI.LabelBtn(UI.Plus,"新建分类",()=>hub.AskGroup(null),true)));
            var rows=new List<UIElement>();
            foreach(string n in P.Categories.ToArray()) {
                string cat=n;
                var rename=UI.IconBtn(UI.Edit,"编辑分类名",delegate{
                    Ask("编辑分类","最多 12 个字符。",cat,delegate(string s){
                        if(s==cat)return;
                        if(s==""||s.Length>12||hub.Cats.Contains(s)||new[]{"首页","全部应用","游戏库","游戏","我的收藏","最近打开","安装清单","设置","特效中心","桌面组件","已隐藏","启动栏","搜索","搜索结果","应用详情","添加应用","扫描目录","分类管理"}.Contains(s)){Toast("名称重复或不可用");return;}
                        int index=P.Categories.IndexOf(cat);if(index<0)return;
                        P.Categories[index]=s;
                        foreach(string id in P.Groups.Where(k=>k.Value==cat).Select(k=>k.Key).ToList())P.Groups[id]=s;
                        hub.Changed(null);
                    });
                });
                var remove=UI.IconBtn(UI.Close,"移除分类，里面的项目恢复自动分类",delegate{
                    foreach(string id in P.Groups.Where(k=>k.Value==cat).Select(k=>k.Key).ToList())P.Groups.Remove(id);
                    P.Categories.Remove(cat);hub.Changed("已移除分类，原项目恢复自动分类");
                });
                rows.Add(SettingRow(UI.Folder,cat,hub.Visible.Count(x=>x.Group(P)==cat)+" 项    ·    移除分类会恢复自动归类",UI.Row(rename,remove)));
            }
            if(rows.Count>0){Section("自建分类");content.Children.Add(GroupPanel(rows.ToArray()));}
            rows.Clear();
            foreach(var g in Groups.All){
                string cat=g;
                rows.Add(SettingRow(UI.Symbol(cat),cat,"",SmallLink(hub.Visible.Count(x=>x.Group(P)==cat)+" 项",()=>Navigate(cat==Groups.Game?"游戏库":cat))));
            }
            Section("自动分类");content.Children.Add(GroupPanel(rows.ToArray()));
        }
    }
}
