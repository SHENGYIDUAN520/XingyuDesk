using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    // A module owns content and data. The board alone owns desktop windows,
    // placement, visibility and persistence. Previews never start a desktop service.
    abstract class DesktopWidget {
        internal readonly Hub Hub;
        internal readonly string Id,Name,Glyph,Subtitle;
        internal readonly int Height;
        internal WidgetWindow Window;
        internal bool Visible {get{return Window!=null&&Window.IsVisible;}}
        internal WidgetPlacement Placement {
            get{WidgetPlacement item;return Hub.P.Widgets.Layout.TryGetValue(Id,out item)?item:new WidgetPlacement();}
        }
        internal bool Enabled {
            get{WidgetPlacement item;return Hub.P.Widgets.Layout.TryGetValue(Id,out item)&&item.Enabled;}
        }
        protected DesktopWidget(Hub hub,string id,string name,string glyph,string subtitle,int height){
            Hub=hub;Id=id;Name=name;Glyph=glyph;Subtitle=subtitle;Height=height;
        }
        internal virtual string Heading {get{return Name;}}
        internal virtual FrameworkElement Tools(){return null;}
        internal abstract FrameworkElement Body();
        internal virtual void Settings(Library library,StackPanel panel){}
        internal virtual void SettingsChanged(){}
        internal virtual void VisibilityChanged(bool active){}
        internal virtual void Tick(DateTime local){}
        internal virtual void Dispose(){}
        internal void Refresh(){
            if(Hub.Ending)return;
            if(Visible)Window.Refresh();
            if(Hub.Window!=null)Hub.Window.RefreshWidgetPreview(this);
        }
        internal bool Edit(Action<WidgetPlacement> change){
            return Hub.Widgets.Change(s=>change(s.Edit(Id)));
        }
        internal void Manage(){
            if(Hub.Window==null)Hub.Window=new Library(Hub);
            Hub.Window.OpenWidget(this);
        }
        internal ContextMenu Menu(){
            var menu=new ContextMenu();
            menu.Items.Add(UI.Item("管理"+Name,UI.Settings,Manage));
            menu.Items.Add(UI.Item(Placement.Locked?"解锁位置":"锁定位置",Placement.Locked?"\uE785":"\uE72E",()=>Edit(x=>x.Locked=!x.Locked)));
            menu.Items.Add(UI.Item("自动排列",UI.Sort,()=>Edit(x=>x.Reset())));
            UI.Split(menu);
            menu.Items.Add(UI.Item("隐藏"+Name,UI.Hide,()=>Edit(x=>x.Enabled=false)));
            return menu;
        }
        internal static Color Accent {get{return UI.B(UI.Blue).Color;}}
        internal static Brush Tint(int alpha){return UI.Paint(UI.Alpha(Accent,alpha));}
        internal static Brush OnColor(Color color){
            return PaletteContrast.Ratio(color,Colors.White)>PaletteContrast.Ratio(color,Colors.Black)?Brushes.White:Brushes.Black;
        }
        internal static Button ActionButton(string text,string name,string help,Action action){
            var b=UI.Btn(UI.Center(UI.T(text,12,UI.Blue,true)),action,help);
            b.Name=name;b.Padding=new Thickness(9,0,9,0);b.Height=27;b.Background=Tint(22);
            return b;
        }
        internal static Button LabelButton(string glyph,string label,Action action,bool primary=false){
            var button=UI.LabelBtn(glyph,label,action,primary);
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            return button;
        }
        internal Border Card(WidgetWindow host){
            var title=UI.Columns(25,-1,0);
            UI.Place(title,UI.Glyph(Glyph,17,UI.Blue));
            UI.Place(title,UI.Margin(UI.T(Heading,16,UI.Ink,true),5,0,4),1);
            var grip=UI.Box(title,null,8);grip.Name="WidgetHandle";grip.Height=32;
            var tools=Tools();
            var line=UI.Columns(-1,0,0);UI.Place(line,grip);
            if(tools!=null)UI.Place(line,tools,1);
            if(host!=null){
                var locked=Placement.Locked;
                var dots=UI.Glyph(locked?"\uE72E":"\uE76F",12,UI.Soft);
                UI.Place(title,UI.Margin(dots,1,0,5),2);
                host.AttachGrip(grip,locked);
                Button more=null;
                more=UI.IconBtn(UI.Menu,"管理"+Name,()=>UI.Open(Menu(),more),27);
                more.Name="WidgetActions";UI.Place(line,UI.Margin(more,3),2);
            }
            var content=UI.Rows(32,9,-1);
            UI.Place(content,line);UI.Place(content,Body(),0,2);
            var card=UI.Box(content,null,21,16);
            card.Width=WidgetLayout.Width;card.Height=Height;card.Name="Card_"+Id;
            var surface=UI.Alpha(UI.B("#192A44").Color,249);
            card.Background=new LinearGradientBrush(UI.Mix(surface,Accent,.068),surface,67);
            card.BorderBrush=UI.Paint(UI.Alpha(UI.Mix(surface,Accent,.48),184));card.BorderThickness=new Thickness(1);
            if(host!=null)UI.Context(card,Menu);
            return card;
        }
    }

    sealed class WidgetBoard:IDisposable {
        readonly Hub hub;
        internal readonly CalendarWidget Calendar;
        internal readonly TodoWidget Todo;
        internal readonly WeatherWidget Weather;
        internal readonly DesktopWidget[] Modules;
        sealed class Position {
            internal Area Monitor,Work;
            internal double Dpi;
            internal WidgetLayout.Item Card;
        }
        readonly Dictionary<DesktopWidget,Position> positions=new Dictionary<DesktopWidget,Position>();
        readonly HashSet<DesktopWidget> failed=new HashSet<DesktopWidget>();
        bool dirty=true,place=true,wasDesktop,disposed;
        string appearance="";
        int screenCount;
        internal bool Enabled {get{return !disposed&&Modules.Any(w=>w.Enabled);}}
        internal bool HasWindows {get{return Modules.Any(w=>w.Window!=null);}}
        internal WidgetBoard(Hub owner){
            hub=owner;Calendar=new CalendarWidget(owner);Todo=new TodoWidget(owner);Weather=new WeatherWidget(owner);
            Modules=new DesktopWidget[]{Calendar,Todo,Weather};
        }
        internal bool Change(Action<WidgetSettings> edit,bool refresh=true){
            if(disposed||hub.Ending)return false;
            var candidate=hub.P.Clone();
            edit(candidate.Widgets);
            candidate.Widgets=WidgetSettings.Validate(candidate.Widgets);
            if(!hub.Demo&&!Files.Save(candidate)){
                hub.Notice("无法保存组件设置，已保留原布局");return false;
            }
            // Preserve references used by the running effects and dock.
            hub.P.Widgets=candidate.Widgets;
            foreach(var module in Modules)module.SettingsChanged();
            InvalidateLayout();
            if(hub.Air!=null)hub.Air.Update();
            if(refresh){
                foreach(var m in Modules)if(m.Visible)m.Window.Refresh();
                if(hub.Window!=null)hub.Window.RefreshWidgetSettings();
            }
            return true;
        }
        internal void InvalidateLayout(){dirty=place=true;failed.Clear();}
        internal void RestoreOrder(){place=true;}
        internal void Configure(){
            if(disposed||(!Enabled&&!HasWindows))return;
            InvalidateLayout();
            string theme=UI.Theme+"/"+UI.AccentHex+"/"+UI.OpacitySetting+"/"+UI.BlurSetting;
            if(theme!=appearance){
                appearance=theme;
                foreach(var m in Modules)if(m.Visible)m.Window.Refresh();
            }
            if(hub.Air!=null)hub.Air.Update();
        }
        internal static Screen SelectScreen(WidgetPlacement item,Screen[] screens,int follow){
            if(item.Screen!=""){
                var selected=screens.FirstOrDefault(s=>String.Equals(s.DeviceName,item.Screen,StringComparison.OrdinalIgnoreCase));
                if(selected!=null)return selected;
            }else if(follow>=0&&follow<screens.Length)return screens[follow];
            return screens.FirstOrDefault(s=>s.Primary)??screens[0];
        }
        void Arrange(Screen[] screens){
            positions.Clear();
            var active=Modules.Where(w=>w.Enabled);
            foreach(var group in active.GroupBy(m=>SelectScreen(m.Placement,screens,hub.P.Display))){
                var screen=group.Key;
                double scale=Displays.Scale(screen);
                var area=WidgetLayout.Available(screen.WorkingArea,scale,hub.P);
                var items=new List<WidgetLayout.Item>();
                foreach(var m in group){
                    var item=new WidgetLayout.Item(m.Placement,m.Height);
                    positions[m]=new Position{Dpi=scale,Monitor=screen.WorkingArea,Work=area,Card=item};
                    items.Add(item);
                }
                WidgetLayout.Arrange(area,scale,items);
            }
            screenCount=screens.Length;dirty=false;place=true;
        }
        internal static bool Allowed(bool blocked,Area screen,Area[] covered){
            return !blocked&&!Displays.CoversWorkArea(screen,covered);
        }
        // Called only by Atmosphere's low-frequency environment check and settings changes.
        internal void Update(bool blocked,bool desktop,Screen[] screens,Area[] covered,DateTime now){
            if(disposed||hub.Ending)return;
            try{
                if(screens.Length==0)blocked=true;
                if(blocked&&hub.Window!=null)hub.Window.CloseCityPicker();
                if(!blocked&&(dirty||screenCount!=screens.Length))Arrange(screens);
                foreach(var m in Modules){
                    try{
                        if(!m.Enabled||failed.Contains(m)){Close(m);continue;}
                        if(blocked||!Allowed(false,positions[m].Monitor,covered)){
                            if(m.Visible){m.Window.Pause();m.VisibilityChanged(false);}
                            continue;
                        }
                        var view=m.Window;
                        if(view==null)view=m.Window=new WidgetWindow(m);
                        bool opening=!view.IsVisible;
                        if(opening||place||desktop&&!wasDesktop){
                            var target=positions[m];
                            view.Present(target.Card.Bounds,target.Work,target.Dpi);
                        }
                        if(opening)m.VisibilityChanged(true);
                        m.Tick(now);
                    }catch(Exception ex){
                        failed.Add(m);Close(m);Files.Log("桌面组件 "+m.Id,ex);
                        hub.Notice(m.Name+"暂时无法显示，请在桌面组件中重新开启");
                    }
                }
                wasDesktop=desktop;
                if(!blocked)place=false;
            }catch(Exception ex){
                // Widget failure must never suspend wallpaper effects or the island.
                Files.Log("桌面组件布局",ex);dirty=true;
                foreach(var m in Modules)Close(m);
            }
        }
        static void Close(DesktopWidget module){
            var window=module.Window;
            if(window==null)return;
            module.Window=null;
            try{module.VisibilityChanged(false);}
            finally{window.Shutdown();}
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            foreach(var m in Modules){Close(m);m.Dispose();}
            positions.Clear();failed.Clear();
        }
    }
}
