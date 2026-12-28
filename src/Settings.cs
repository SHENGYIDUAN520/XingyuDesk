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
        readonly Dictionary<string,bool> switchState=new Dictionary<string,bool>();
        Button Switch(bool value,string hint,Action click) {
            var track=UI.Box(null,value?"#6288FF":"#3C4C69",12);
            var circle=UI.Box(null,value?"#FFFFFF":"#D1DEF4",9);
            circle.Width=circle.Height=16;circle.VerticalAlignment=VerticalAlignment.Center;
            circle.HorizontalAlignment=value?HorizontalAlignment.Right:HorizontalAlignment.Left;
            circle.Margin=new Thickness(3);track.Child=circle;
            var b=UI.Btn(track,click,hint+(value?"  ·  已开启":"  ·  已关闭"));b.Width=44;b.Height=24;
            bool before;
            if(Motion.Full&&switchState.TryGetValue(hint,out before)&&before!=value){
                var shift=new TranslateTransform(value?-20:20,0);circle.RenderTransform=shift;
                Motion.Move(shift,TranslateTransform.XProperty,0,219,true);
            }
            switchState[hint]=value;
            return b;
        }
        Grid SettingRow(string code,string title,string note,FrameworkElement right){
            var row=UI.Columns(38,-1,0);
            var icon=UI.Glyph(code,18,UI.Blue);
            UI.Place(row,icon);
            var detail=UI.Col(UI.T(title,14,UI.White,true));
            if(!String.IsNullOrWhiteSpace(note)){
                var info=UI.T(note,12,UI.Soft);info.ToolTip=note;
                detail.Children.Add(UI.Margin(info,0,4));
            }
            detail.VerticalAlignment=VerticalAlignment.Center;UI.Place(row,UI.Margin(detail,9,0,12),1);
            if(right!=null)UI.Place(row,UI.End(right),2);
            row.Height=String.IsNullOrWhiteSpace(note)?51:65;row.Margin=new Thickness(9,0,18,0);
            return row;
        }
        Border GroupPanel(params UIElement[] rows) {
            var panel=UI.Col();
            foreach(var r in rows)if(r!=null){
                if(panel.Children.Count>0)panel.Children.Add(UI.Margin(UI.Rule(false,"#293C59"),18,0,18));
                panel.Children.Add(r);
            }
            var surface=UI.Box(panel,"#192A44",13,0,"#304260");
            if(P.Theme==5){
                surface.Background=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(UI.Parse("#E9E6F9FF"),0),new GradientStop(UI.Parse("#EAF1FFED"),.40),
                    new GradientStop(UI.Parse("#F0FFF6DB"),.72),new GradientStop(UI.Parse("#EAFDE5DF"),1)},12);
            }
            return surface;
        }
        void Pins(){
            var pins=hub.Pins;
            TitleLine("管理启动栏","已固定 "+pins.Count+" / 12 个入口    ·    在应用或游戏上点右键也可以固定",SmallLink("返回首页",()=>Navigate("首页"),UI.Back));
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
                menu.Items.Add(UI.Item("启动栏在主屏幕，应用库跟随指针",UI.Desktop,delegate{P.Display=-1;hub.Changed(null);Fit(true);}));
                for(int i=0;i<screens.Length;i++){
                    int n=i;
                    string title="显示器 "+(n+1)+"   "+screens[n].Bounds.Width+" × "+screens[n].Bounds.Height;
                    menu.Items.Add(UI.Item(title,n==P.Display?UI.Check:UI.Desktop,delegate{P.Display=n;hub.Changed(null);Fit(true);}));
                }
                UI.Open(menu,monitor);
            });
            var panel=GroupPanel(
                SettingRow(UI.Desktop,"显示底部启动栏","仅放在桌面层，其他窗口可正常覆盖",Switch(P.Dock,"显示或收起启动栏",hub.ToggleDock)),
                SettingRow(UI.Apps,"显示文字标签","控制应用库与游戏的文字，关闭后保留图标与悬停提示",Switch(P.DockLabels,"显示启动栏文字",delegate{P.DockLabels=!P.DockLabels;hub.Changed(null);})),
                SettingRow("\uE189","音频律动条","播放声音时在启动栏上方显示 48 段频谱；静音自动隐藏，仅本地处理",Switch(P.AudioBars,"显示音频律动条",delegate{P.AudioBars=!P.AudioBars;hub.Changed(null);})),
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
            if(P.AudioBars){
                var styles=UI.Row();
                foreach(int i in new[]{0,1,2}){
                    int n=i;styles.Children.Add(Filter(new[]{"晶透","镜像","彩虹"}[n],P.AudioStyle==n,delegate{P.AudioStyle=n;hub.Changed(null);}));
                }
                content.Children.Add(UI.Margin(GroupPanel(
                    SettingRow("\uE189","律动条样式","晶透冰蓝细柱、镜像双向波纹、彩虹高饱和宽柱",styles),
                    SettingRow("\uE790","循环变色","播放时在各自配色内流动，静音自动停住",Switch(P.AudioCycle,"循环变色",delegate{P.AudioCycle=!P.AudioCycle;hub.Changed(null);})),
                    SettingRow(UI.Apps,"律动条高度","自动留出空间，不遮挡启动栏图标",RangeControl("律动条高度",P.AudioHeight,18,80,v=>{P.AudioHeight=v;QueueLook();}," px")),
                    SettingRow(UI.Sort,"律动条宽度","相对于玻璃启动栏的宽度",RangeControl("律动条宽度",P.AudioWidth,35,100,v=>{P.AudioWidth=v;QueueLook();})),
                    SettingRow(UI.Refresh,"律动灵敏度","放大或减弱频谱反应",RangeControl("律动灵敏度",P.AudioSensitivity,50,200,v=>{P.AudioSensitivity=v;QueueLook();}))),0,12,0,0));
            }
            Button pick=null;
            pick=UI.LabelBtn(UI.Plus,"添加到启动栏",delegate{
                var m=new ContextMenu();
                foreach(string cat in new[]{Groups.Game}.Concat(hub.Cats)){
                    var list=hub.Visible.Where(e=>e.Group(P)==cat&&!e.Pinned(P)).ToArray();if(list.Length==0)continue;
                    var sub=UI.Item(cat,UI.Symbol(cat),null,UI.ColorFor(cat));
                    foreach(Entry e in list){
                        var app=e;
                        var item=UI.Item(e.Title(P),null,()=>hub.Pin(app));item.Icon=UI.AppIcon(e,17);
                        ((TextBlock)item.Header).MaxWidth=235;sub.Items.Add(item);
                    }
                    m.Items.Add(sub);
                }
                if(m.Items.Count==0){Toast("所有可用入口都已固定");return;}
                UI.Open(m,pick);
            });
            pick.IsEnabled=pins.Count<12;
            Section("排列顺序",pick,18,10);
            if(pins.Count==0){Empty("尚未固定应用","点「添加到启动栏」选择入口。",UI.Pin);return;}
            var rows=new List<UIElement>();
            foreach(var e in pins){
                Entry app=e;int i=pins.IndexOf(e);
                var left=UI.IconBtn(UI.Back,"向左移",()=>hub.MovePin(app,-1),30);
                var right=UI.IconBtn(UI.Right,"向右移",()=>hub.MovePin(app,1),30);
                var remove=UI.IconBtn(UI.Unpin,"从启动栏移除",()=>hub.Pin(app),30);
                left.IsEnabled=i>0;right.IsEnabled=i<pins.Count-1;
                var row=UI.Columns(37,45,-1,0);
                UI.Place(row,UI.Center(UI.Num((i+1).ToString("00"),12,UI.Mute)));
                UI.Place(row,UI.Center(UI.AppIcon(app,28)),1);UI.Place(row,UI.Margin(UI.T(e.Title(P),13.5,UI.Ink,true),9,0,7),2);
                UI.Place(row,UI.Row(left,UI.Margin(right,7,0,17),remove),3);
                row.Height=51;rows.Add(UI.Margin(row,8,0,16));
            }
            content.Children.Add(GroupPanel(rows.ToArray()));
        }
        UIElement LoginSetting(){
            LoginMode current=hub.Demo?LoginMode.Normal:Startup.Mode;
            string[] labels={"关闭","普通启动","优先启动"};
            Button pick=null;
            pick=UI.LabelBtn(UI.Down,labels[(int)current],delegate{
                if(hub.Demo)return;
                var menu=new ContextMenu();
                foreach(LoginMode choice in Enum.GetValues(typeof(LoginMode))){
                    LoginMode mode=choice;
                    menu.Items.Add(UI.Item(labels[(int)mode],mode==current?UI.Check:null,delegate{
                        try{
                            Startup.SetMode(mode);Rebuild(true);
                            if(!LoginTask.SetProcessPriority(mode==LoginMode.Priority))
                                Toast("已保存启动方式，当前进程优先级未能切换");
                        }
                        catch(Exception ex){
                            Files.Log("登录时启动",ex);Rebuild(true);
                            Toast(ex is IOException?ex.Message:"启动项未能切换，请检查 Windows 任务计划程序和启动应用");
                        }
                    }));
                }
                UI.Open(menu,pick);
            });
            string note=current==LoginMode.Priority?"当前用户登录时立即启动，主程序保持高优先级":
                "普通启动使用启动文件夹，优先启动使用高优先级登录任务";
            return SettingRow("\uE945","登录时启动",note,pick);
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
            Section("版本与更新",null,16,8);
            releaseState=UI.T(ReleaseChecker.Status(P,hub.Updates!=null&&hub.Updates.Busy),12,UI.Soft);
            releaseState.TextWrapping=TextWrapping.Wrap;
            releaseCheck=UI.LabelBtn(UI.Refresh,"立即检查",delegate{if(hub.Updates!=null)hub.Updates.Check(true);});
            releaseCheck.IsEnabled=!hub.Demo&&(hub.Updates==null||!hub.Updates.Busy);
            var actions=UI.Row(releaseCheck,UI.Margin(UI.LabelBtn(UI.External,"查看发布",hub.OpenReleasePage),7));
            var row=UI.Rows(35);row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            UI.Place(row,releaseState);UI.Place(row,actions,1);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Refresh,"自动检查更新","启动后后台查询；每24小时最多自动查询一次",Switch(P.AutoUpdateCheck,"自动检查更新",delegate{
                    P.AutoUpdateCheck=!P.AutoUpdateCheck;hub.Save();Rebuild(true);if(P.AutoUpdateCheck&&hub.Updates!=null)hub.Updates.Check(false);
                })),
                SettingRow(UI.Info,"当前版本","v"+Files.Version+" · 不自动下载或安装",UI.Tag("GitHub 正式发布",UI.Blue)),
                row));
        }
        void IslandSettings(){
            Section("灵动岛",null,15,8);
            var toggle=Switch(P.IslandEnabled,"显示灵动岛",hub.ToggleIsland);
            toggle.Name="IslandSwitch";
            var side=UI.Row();
            var labels=new[]{"居中","左侧","右侧"};
            for(int i=0;i<labels.Length;i++){
                int pick=i;
                side.Children.Add(Filter(labels[i],P.IslandSide==i,delegate{P.IslandSide=pick;hub.Changed(null);}));
            }
            content.Children.Add(GroupPanel(
                SettingRow(UI.Clock,"显示灵动岛","时间、CPU 与内存 · 悬停展开，右键暂隐 10 秒，全屏自动隐藏",toggle),
                P.IslandEnabled?SettingRow("\uE8D6","智能切换媒体","播放时显示曲名、封面和控制键，暂停时回到时钟",
                    Switch(P.IslandMedia,"智能切换媒体",delegate{P.IslandMedia=!P.IslandMedia;hub.Changed(null); })):null,
                P.IslandEnabled?SettingRow(UI.Desktop,"顶部位置","跟随启动栏所选显示器",side):null));
        }
        void Settings(){
            TitleLine("设置",Files.Brand+"   "+Files.Version+"    ·    仅在本机保存应用列表与偏好");
            var hide=Switch(P.HideOnLaunch,"启动应用后自动收起",delegate{P.HideOnLaunch=!P.HideOnLaunch;hub.Save();Rebuild(true);});
            hide.Name="HideOnLaunchSwitch";
            content.Children.Add(UI.Margin(GroupPanel(SettingRow(UI.Launch,"启动应用后自动收起",
                P.HideOnLaunch?"已开启 · 启动成功后收起应用库，启动栏与后台继续运行":"已关闭 · 启动应用后保留应用库窗口",hide)),0,0,0,12));
            Appearance();
            IslandSettings();
            ReleaseSettings();
            if(hub.LastWarning!="")content.Children.Add(UI.Margin(UI.T(hub.LastWarning,12,UI.Yellow),2,9));
            Section("桌面与启动",null,15,8);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Desktop,"清爽模式","隐藏桌面图标，保留原壁纸、文件和快捷方式",Switch(hub.DesktopHidden,"切换桌面图标显示",delegate{
                    if(!hub.DesktopHidden&&!P.Dock){P.Dock=true;hub.Reload();}
                    hub.ToggleDesktop();
                })),
                SettingRow(UI.Pin,"底部启动栏",(P.Dock?"已开启":"已收起")+"    ·    固定、排序、调节大小与间距",SmallLink("管理启动栏",()=>Navigate("启动栏"))),
                LoginSetting(),
                SettingRow("\uE765","全局快捷键",P.HotKey?hub.Hotkey==""?"快捷键被其他程序占用":hub.Hotkey+"    打开或收起应用库":"已关闭",Switch(P.HotKey,"切换快捷键",delegate{
                    P.HotKey=!P.HotKey;hub.Register();hub.Changed(null);
                }))
            ));
            Section("应用与游戏",null,20,8);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Refresh,"自动同步","按变化来源同步，每 "+Refresh.ReviewMinutes+" 分钟完整校验",Switch(P.AutoSync,"自动同步",delegate{
                    P.AutoSync=!P.AutoSync;
                    hub.Changed(null);if(!hub.Demo){hub.Sync.Configure();if(P.AutoSync)hub.Sync.Run(true);}
                })),
                SettingRow(UI.Folder,"扫描目录","自动识别游戏库、开始菜单、桌面、商店和常用安装目录",SmallLink("管理目录",()=>Navigate("扫描目录"))),
                SettingRow(UI.Apps,"自定义分类","可在应用上右键修改分类，后续同步会保留你的调整",SmallLink("管理分类",()=>Navigate("分类管理"))),
                SettingRow(UI.Hide,"隐藏的应用","已隐藏 "+hub.Data.Entries.Count(e=>!e.Visible(P))+" 个入口，单击即可恢复",SmallLink("查看",()=>Navigate("已隐藏")))
            ));
            Section("恢复与退出",null,20,8);
            content.Children.Add(GroupPanel(
                SettingRow(UI.Back,"恢复原桌面","显示原图标、关闭启动栏并停用登录自启，保留收藏与分类",UI.LabelBtn(null,"恢复并退出",delegate{hub.Quit(true);})),
                SettingRow(UI.Close,"退出星屿桌面","恢复原图标，保留自启和清爽模式偏好",SmallLink("退出",()=>hub.Quit(false)))
            ));
            content.Children.Add(UI.Margin(UI.T("程序目录与本机设置可随时打开，使用「恢复并退出」后可移除程序。",12,UI.Mute),2,14,0,9));
            content.Children.Add(UI.Row(UI.LabelBtn(UI.Folder,"程序目录",()=>hub.OpenFolder(Path.GetDirectoryName(Files.Self))),
                UI.Margin(UI.LabelBtn(UI.Folder,"本机数据",()=>hub.OpenFolder(Files.Data)),10)));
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
                        if(s==""||s.Length>12||hub.Cats.Contains(s)||new[]{"首页","全部应用","游戏库","游戏","我的收藏","最近打开","安装清单","设置","特效中心","已隐藏","启动栏","搜索","搜索结果","应用详情","添加应用","扫描目录","分类管理"}.Contains(s)){Toast("名称重复或不可用");return;}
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
