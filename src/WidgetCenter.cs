using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;

namespace Xingyu {
    sealed partial class Library {
        DesktopWidget selectedWidget;
        Border widgetPreview;
        static readonly Geometry tileStar=Geometry.Parse("M16.3,0.6 Q17.1,4.8 21.4,5.7 Q17.1,6.5 16.3,10.8 Q15.4,6.5 11.2,5.7 Q15.4,4.8 16.3,0.6 Z");
        Button WidgetNavigation(){
            bool active=page=="桌面组件"&&!Finding;
            var accent=UI.B(UI.Blue).Color;
            var symbol=new Canvas{Width=22,Height=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            for(int i=0;i<3;i++){
                var tile=UI.Size(UI.Box(null,UI.Blue,2.4),8.2,8.2);
                tile.Opacity=i==1?.58:i==2?.82:1;
                Canvas.SetLeft(tile,i==2?12.3:1.5);Canvas.SetTop(tile,i==0?1.5:12.3);
                symbol.Children.Add(tile);
            }
            symbol.Children.Add(new System.Windows.Shapes.Path{Data=tileStar,Fill=UI.B(UI.Purple)});
            var row=UI.Columns(25,-1,14);
            UI.Place(row,symbol);
            var title=UI.T("桌面组件",14.3,active?UI.Blue:UI.White,true);
            title.Name="WidgetNavTitle";
            var subtitle=UI.T("日历 · 待办 · 天气",11.4,UI.Soft);
            subtitle.Name="WidgetNavSubtitle";
            var words=UI.Col(title,UI.Margin(subtitle,0,1));
            words.VerticalAlignment=VerticalAlignment.Center;
            UI.Place(row,UI.Margin(words,7,0,1),1);
            UI.Place(row,UI.G(UI.Arrow,10.5,active?UI.Blue:UI.Soft),2);
            var b=UI.Btn(row,()=>Navigate("桌面组件"),"桌面组件\n日历、待办与天气");
            b.Name="OpenWidgets";b.Height=50;b.Margin=new Thickness(0,1,0,2);b.Padding=new Thickness(7,0,9,0);
            b.Background=UI.Paint(UI.Alpha(accent,active?(UI.IsLightPalette?34:44):(UI.IsLightPalette?12:17)));
            b.BorderBrush=UI.Paint(UI.Alpha(accent,active?126:44));
            if(active){
                var rail=UI.Size(UI.Box(null,UI.Blue,2),3,23);
                rail.VerticalAlignment=VerticalAlignment.Center;rail.HorizontalAlignment=HorizontalAlignment.Left;
                rail.Margin=new Thickness(-5,0,0,0);b.Content=null;b.Content=UI.Layers(row,rail);
            }
            System.Windows.Automation.AutomationProperties.SetItemStatus(b,active?"已选中":"");
            System.Windows.Automation.AutomationProperties.SetHelpText(b,"查看并启用日历、待办和天气");
            return b;
        }
        Button WidgetLink(){
            var link=UI.LabelBtn(UI.GridIcon,"桌面组件",()=>Navigate("桌面组件"));
            link.Height=28;link.Padding=new Thickness(10,0,10,0);
            System.Windows.Automation.AutomationProperties.SetName(link,"桌面组件");
            link.Name="SettingsWidgets";return link;
        }
        internal void OpenWidget(DesktopWidget module){
            if(ask)return;
            selectedWidget=module;
            if(hub.Demo)Navigate("桌面组件");else hub.Show("桌面组件");
        }
        void ClearWidgetPreview(){
            widgetPreview=null;
        }
        internal void RefreshWidgetSettings(){
            if(page=="桌面组件"&&!Finding&&!ask&&(hub.Demo||IsVisible))Rebuild(true);
        }
        internal void RefreshWidgetPreview(DesktopWidget module){
            if(widgetPreview!=null&&module==selectedWidget&&page=="桌面组件"&&!Finding&&(hub.Demo||IsVisible))
                widgetPreview.Child=module.Card(null);
        }
        internal FrameworkElement WidgetRow(string icon,string title,string detail,FrameworkElement control){
            return SettingRow(icon,title,detail,control);
        }
        internal FrameworkElement WidgetGroup(params UIElement[] items){return GroupPanel(items);}
        internal Button WidgetChoice(string key,string label,bool active,Action choose){
            var b=Filter(label,active,choose);b.Name=key;
            b.Padding=new Thickness(11,0,11,0);b.Margin=new Thickness(5,0,0,0);b.Height=30;
            System.Windows.Automation.AutomationProperties.SetName(b,label+(active?"，已选":""));
            return b;
        }
        Button WidgetDisplay(DesktopWidget item){
            var placement=item.Placement;
            var screens=Screen.AllScreens;
            int index=Array.FindIndex(screens,s=>String.Equals(s.DeviceName,placement.Screen,StringComparison.OrdinalIgnoreCase));
            string label=placement.Screen==""?"跟随启动栏":index<0?"暂用主屏幕":"显示器 "+(index+1);
            Button control=null;
            control=DesktopWidget.LabelButton(UI.Down,label,delegate{
                var menu=new ContextMenu();
                menu.Items.Add(UI.Item("跟随启动栏",placement.Screen==""?UI.Check:UI.Desktop,
                    ()=>item.Edit(x=>{x.Screen="";x.Reset();})));
                int number=0;
                foreach(var screen in Screen.AllScreens){
                    string name="显示器 "+(++number)+"     "+screen.Bounds.Width+" × "+screen.Bounds.Height+(screen.Primary?"   主屏幕":"");
                    menu.Items.Add(UI.Item(name,placement.Screen==screen.DeviceName?UI.Check:UI.Desktop,
                        ()=>item.Edit(x=>{x.Screen=screen.DeviceName;x.Reset();})));
                }
                UI.Open(menu,control);
            });
            control.Name="WidgetDisplay";return control;
        }
        void WidgetCenter(){
            var modules=hub.Widgets.Modules;
            var item=selectedWidget=selectedWidget??modules[0];
            var current=item.Placement;
            var top=UI.Columns(0,-1,0);
            UI.Place(top,UI.T("桌面组件",24.5,UI.White,true));
            UI.Place(top,UI.Margin(UI.T("已开启 "+modules.Count(m=>m.Enabled)+" / "+modules.Length,13,UI.Soft),14,5),1);
            if(widgetFromSettings){
                var back=SmallLink("返回设置",()=>OpenSettings(0),UI.Back);
                System.Windows.Automation.AutomationProperties.SetName(back,"返回设置");
                back.Name="BackToWidgetSettings";UI.Place(top,back,2);
            }
            content.Children.Add(UI.Margin(top,0,2,0,13));
            var tabs=new UniformGrid{Rows=1};
            foreach(var option in modules){
                var tab=Segment(option.Name,option==item,delegate{
                    if(item!=option){selectedWidget=option;Rebuild(false);}
                },option.Glyph);
                tab.Name="WidgetTab_"+option.Id;tabs.Children.Add(UI.Margin(tab,2,0,2));
            }
            content.Children.Add(UI.Margin(UI.Box(tabs,"#192A44",15,5,"#304260"),0,0,0,16));

            var columns=UI.Columns(374,18,-1);
            var background=UI.Rows(28,-1,26);
            var label=UI.Columns(-1,0);
            UI.Place(label,UI.T("交互预览",13,UI.Ink,true));
            UI.Place(label,UI.T(UI.Themes[P.Theme],12,UI.Soft),1);
            UI.Place(background,UI.Margin(label,18,0,18));
            widgetPreview=UI.Center(UI.Box(null,null,21));
            widgetPreview.Name="WidgetPreview";
            widgetPreview.Effect=UI.Shadow(19,5,.27);
            UI.Place(background,widgetPreview,0,1);
            UI.Place(background,UI.Center(UI.T("预览使用标准尺寸，实际大小跟随屏幕缩放",12,UI.Soft)),0,2);
            var stage=UI.Box(background,null,18,0,"#304260");
            stage.Height=474;stage.VerticalAlignment=VerticalAlignment.Top;
            stage.Padding=new Thickness(0,12,0,12);
            var shade=UI.Alpha(UI.B("#192A44").Color,238);
            stage.Background=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(UI.Mix(shade,DesktopWidget.Accent,.10),0),
                new GradientStop(UI.Mix(shade,UI.B(UI.Purple).Color,.18),.52),
                new GradientStop(UI.Mix(shade,DesktopWidget.Accent,.08),1)},58);
            UI.Place(columns,stage);
            widgetPreview.Child=item.Card(null);

            var panel=UI.Col();
            var enable=Switch(current.Enabled,"显示"+item.Name+"组件",()=>item.Edit(x=>x.Enabled=!x.Enabled));
            enable.Name="ShowWidget_"+item.Id;
            var pin=Switch(current.Locked,"锁定"+item.Name+"位置",()=>item.Edit(x=>x.Locked=!x.Locked));
            pin.Name="LockWidget";
            var sizes=UI.Row();
            foreach(int scale in new[]{85,100,115}){
                sizes.Children.Add(WidgetChoice("WidgetScale"+scale,scale==85?"紧凑":scale==100?"标准":"大号",
                    current.Scale==scale,()=>item.Edit(x=>x.Scale=scale)));
            }
            var reset=SmallLink("自动排列",()=>item.Edit(x=>x.Reset()),UI.Undo);
            System.Windows.Automation.AutomationProperties.SetName(reset,"自动排列"+item.Name);
            reset.Name="ResetWidgetPosition";reset.IsEnabled=current.X>=0;
            var placement=UI.Row(reset,UI.Margin(WidgetDisplay(item),8));
            panel.Children.Add(GroupPanel(
                SettingRow(item.Glyph,"在桌面显示"+item.Name,item.Subtitle,enable),
                SettingRow(UI.Desktop,"显示器",current.X<0?"自动排列":"已记住位置",placement),
                SettingRow("\uE740","组件大小",current.Scale+"%  ·  按可用空间适配",sizes),
                SettingRow(current.Locked?"\uE72E":"\uE785","锁定位置",current.Locked?"可使用组件，不能拖动":"拖动组件标题可调整位置",pin)));
            item.Settings(this,panel);
            UI.Place(columns,panel,2);
            content.Children.Add(columns);
            content.Children.Add(UI.Margin(UI.T("组件位于桌面层。全屏、锁屏、节电或窗口最大化遮住桌面时，组件自动暂停。",12,UI.Soft),2,13));
        }
    }
}
